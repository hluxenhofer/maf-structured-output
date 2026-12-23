using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace MAF.StructuredOutput.AGUIServer;

/// <summary>
/// One agent run per turn with native structured output: the model reads the inbox with tools (list_documents, read_document)
/// and its final reply is a typed <see cref="AuditAnswer"/> (chat text + period + deals). Code checks every deal and compares the
/// signed ones with the CRM. The checked <see cref="AuditView"/> goes to the UI as AG-UI state, and only the answer text becomes
/// the chat message, streamed while the model writes it.
/// <para>
/// Order of the stream per turn: answer text deltas and tool calls/results as they happen, then an optional note
/// (failed checks or failed analysis), then the <see cref="AuditView"/> as <c>application/json</c> content, which
/// <c>Program.cs</c> maps to an AG-UI state snapshot. The model never sees the CRM and never computes a sum.
/// </para>
/// </summary>
/// <param name="analyst">The inner agent that holds the instructions and the document tools.</param>
/// <param name="documents">The inbox text the evidence quotes are searched in.</param>
/// <param name="crm">The structured source the signed deals are compared with.</param>
/// <param name="logger">Logs structured output that could not be parsed.</param>
public sealed class AuditAgent(AIAgent analyst, DocumentStore documents, CrmStore crm, ILogger<AuditAgent> logger)
    : DelegatingAIAgent(analyst)
{
    // strict makes the provider enforce the schema. Parallel tool calls stay on: the Azure docs say strict
    // structured outputs aren't supported with them, but tools + response format + parallel calls worked on this deployment,
    // and parallel reads save one model round trip per document.
    /// <summary>Run options that force the <see cref="AuditAnswer"/> schema on the final model reply.</summary>
    private static readonly AgentRunOptions Strict = new ChatClientAgentRunOptions(new ChatOptions
    {
        AllowMultipleToolCalls = true,
        AdditionalProperties = new() { ["strict"] = true },
        ResponseFormat = ChatResponseFormat.ForJsonSchema<AuditAnswer>(Json.Options)
    });

    /// <summary>Non-streaming run: drains the streaming run, so both paths behave the same.</summary>
    protected override async Task<AgentResponse> RunCoreAsync(
        IEnumerable<ChatMessage> messages, AgentSession? session, AgentRunOptions? options, CancellationToken cancellationToken = default) =>
        await RunCoreStreamingAsync(messages, session, options, cancellationToken).ToAgentResponseAsync(cancellationToken);

    /// <summary>
    /// Streams one audit turn: the answer text and the tool activity while the model works, then the checked board state.
    /// </summary>
    protected override async IAsyncEnumerable<AgentResponseUpdate> RunCoreStreamingAsync(
        IEnumerable<ChatMessage> messages, AgentSession? session, AgentRunOptions? options,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // One chat message for the whole turn: the answer streams into it as the model writes it.
        var messageId = Guid.NewGuid().ToString("N");
        // The tool calls get a message of their own. Without an id AG-UI names their message after the tool call, and the
        // result message is named the same way: the client keeps only one of two messages with one id, so the call vanished.
        var toolMessageId = Guid.NewGuid().ToString("N");

        AgentResponseUpdate Text(string text) => new(ChatRole.Assistant, text) { MessageId = messageId };
        AgentResponseUpdate Tool(ChatRole? role, AIContent[] toolContent) => new(role ?? ChatRole.Assistant, toolContent) { MessageId = toolMessageId };
        // "Last quarter" or "since June" can only be resolved against today's date.
        var today = new ChatMessage(ChatRole.System, $"Today is {DateTime.UtcNow:yyyy-MM-dd}.");
        var extractor = new AnswerExtractor();
        var streamedAnswer = false;
        await foreach (var update in InnerAgent.RunStreamingAsync([today, .. messages], options: Strict, cancellationToken: cancellationToken))
        {
            foreach (var content in update.Contents.OfType<TextContent>())
            {
                var delta = extractor.Append(content.Text);
                if (delta.Length == 0) continue;
                streamedAnswer = true;
                yield return Text(delta);
            }

            // The inner agent runs the tools itself. Pass the calls and their results on as they happen, so the chat can
            // show the work (AG-UI TOOL_CALL_* events). Only these contents: the JSON text stays out of the chat message.
            AIContent[] toolContent = [.. update.Contents.Where(c => c is FunctionCallContent or FunctionResultContent)];
            if (toolContent.Length > 0)
                yield return Tool(update.Role, toolContent);
        }
        var (view, note) = Check(extractor.Json);
        if (note.Length > 0) yield return Text(streamedAnswer ? note : note.TrimStart());
        // Last: the board changes only when the answer is complete and the checks are done.
        if (view is not null)
            yield return new AgentResponseUpdate(ChatRole.Assistant,
                [new DataContent(JsonSerializer.SerializeToUtf8Bytes(view, Json.Options), "application/json")]);
    }

    /// <summary>
    /// Parses the finished structured output and checks the deals.
    /// </summary>
    /// <param name="jsonResponse">The complete JSON reply of the model.</param>
    /// <returns>
    /// The view for the board, or <c>null</c> when the board must stay as it is (unusable output, or an answer without deals),
    /// and extra chat text for the user (empty if there is nothing to add).
    /// </returns>
    private (AuditView? View, string Note) Check(string jsonResponse)
    {
        AuditAnswer? answer;
        try
        {
            answer = JsonSerializer.Deserialize<AuditAnswer>(jsonResponse, Json.Options);
        }
        catch (JsonException e)
        {
            // Non-JSON or cut-off reply: no snapshot, the board keeps its previous state.
            logger.LogWarning(e, "Structured output failed");
            answer = null;
        }
        if (answer?.Deals is null || answer.Period is null)
            return (null, "\n\nThe analysis failed (invalid, empty or cut-off model output), so the board was not changed.");

        if (answer.Deals.Length == 0) return (null, "");

        var view = Checks.Validate(answer, documents.All, crm);
        var flagged = view.Deals.Count(d => d.Status == AuditStatus.Unverified);
        return (view, flagged > 0 ? $"\n\n{flagged} deal(s) failed a check and are not counted." : "");
    }
}

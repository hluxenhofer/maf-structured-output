using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MAF.StructuredOutput.AGUIServer;

/// <summary>
/// Streams the <c>answer</c> property out of a structured-output JSON reply while the model is still writing it.
/// The reply arrives in arbitrary chunks and is only valid JSON once complete, so a regex finds the (possibly unfinished)
/// string value of <c>answer</c> in the text collected so far. Each <see cref="Append"/> returns only the characters
/// that were not returned before, so the chat can show the answer growing. One instance serves one model reply.
/// </summary>
public sealed class AnswerExtractor
{
    /// <summary>
    /// Matches <c>"answer": "…</c> up to the end of the text so far, without requiring the closing quote.
    /// The body accepts plain characters, simple escapes and <c>\uXXXX</c>; a high surrogate is accepted only together
    /// with its low surrogate, so a half-received pair is never decoded (it would yield invalid text).
    /// </summary>
    private static readonly Regex Rx = new(
        @"""answer""\s*:\s*""((?:[^""\\]|\\[""\\/bfnrt]|\\u(?![dD][89abAB])[0-9a-fA-F]{4}|\\u[dD][89abAB][0-9a-fA-F]{2}\\u[0-9a-fA-F]{4})*)",
        RegexOptions.Compiled);

    private readonly StringBuilder _json = new();

    /// <summary>Number of characters of the decoded answer already returned.</summary>
    private int _sent;

    /// <summary>All JSON received so far. After the last chunk this is the complete structured output.</summary>
    public string Json => _json.ToString();

    /// <summary>Adds a JSON chunk and returns the new part of "answer" ("" if none).</summary>
    public string Append(string chunk)
    {
        _json.Append(chunk);

        var m = Rx.Match(_json.ToString());
        if (!m.Success) return "";

        var answer = JsonSerializer.Deserialize<string>("\"" + m.Groups[1].Value + "\"")!;
        var delta = answer[_sent..];
        _sent = answer.Length;
        return delta;
    }
}
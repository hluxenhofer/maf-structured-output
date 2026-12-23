using AGUI.Abstractions;
using AGUI.Server;
using MAF.StructuredOutput.AGUIServer;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.Extensions.AI;
using System.Text.Json;

// Hosts the audit agent as an AG-UI endpoint. Azure access goes through the Aspire connection "gpt-5-5" (Azure identity, no API key).

const string AgentName = "AuditorAgent";

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.AddAzureOpenAIClient("gpt-5-5").AddChatClient();
builder.Services.AddSingleton<DocumentStore>();
builder.Services.AddSingleton<CrmStore>();

builder.Services.AddAIAgent(AgentName, (sp, key) =>
{
    var documents = sp.GetRequiredService<DocumentStore>();
    // The agent reads the unstructured inbox with tools; its final reply is the typed AuditAnswer.
    // It has no tool for the CRM: code compares the deals with it afterwards.
    var analyst = new ChatClientAgent(
        sp.GetRequiredService<IChatClient>(),
        name: key,
        instructions: """
            You audit a sales inbox of emails, call notes and reports. Use list_documents and read_document to read the documents you need.
            Resolve the period the user asks for ("Q3 2026", "since June") into `period`, and list every deal in it in `deals`, each deal once.
            Stage: signed only if the document says the contract is signed; verbal if the customer agreed but nothing is signed; forecast if it is only hoped for.
            Copy every amount exactly as the document states it and add the verbatim quote that states it. Never compute, sum, convert or estimate.
            """,
        tools:
        [
            AIFunctionFactory.Create(documents.ListDocuments, name: "list_documents"),
            AIFunctionFactory.Create(documents.ReadDocument, name: "read_document"),
        ]);
    return new AuditAgent(analyst, documents, sp.GetRequiredService<CrmStore>(), sp.GetRequiredService<ILogger<AuditAgent>>());
});

builder.Services.AddAGUIServer();

var app = builder.Build();

app.UseHttpsRedirection();

app.MapDefaultEndpoints();

// The wrapper agent emits the checked audit view as application/json content; publish it as AG-UI shared state.
var streamOptions = new AGUIStreamOptions().MapContent(content =>
    content is DataContent { MediaType: "application/json" } data
        ? [new StateSnapshotEvent { Snapshot = JsonSerializer.Deserialize<JsonElement>(data.Data.Span) }]
        : null);
app.MapAGUIServer(AgentName, "/").WithMetadata(streamOptions);

await app.RunAsync();

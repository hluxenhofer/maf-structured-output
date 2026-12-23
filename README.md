# Structured output you can verify: a sales-inbox auditor

An agent reads a messy sales inbox (emails, call notes, a PDF report) and answers with **typed, schema-enforced structured output**. Plain code then checks every value the model returned, compares the result with a CRM export, and publishes it to a UI as AG-UI shared state. The board shows each claim next to its proof: the source document, with the quote highlighted.

> The schema guarantees the **shape** of the model output, not its **values**. This repo shows what you still have to check yourself, and how little code that takes when the output is typed.

<p align="center">
  <img src="docs/maf-structured-output-flow.gif" width="720" alt="Screen recording of the sales inbox auditor: the user asks for an audit of Q3 2026 in the CopilotKit chat, tool-call rows appear, the answer streams in and the board fills with totals, a gap bar and the deal list">
</p>

Companion code for the blog post [*From Structured Output to Agentic UI via Shared State: Microsoft Agent Framework, AG-UI and CopilotKit*](https://heikoluxenhofer.dev/blog/structured-output-maf-ag-ui/).

**Stack:** [Microsoft Agent Framework](https://learn.microsoft.com/agent-framework/) · [AG-UI](https://docs.ag-ui.com) · [CopilotKit](https://www.copilotkit.ai) · [Aspire](https://aspire.dev) · Microsoft Foundry · Next.js · Zod · [PdfPig](https://github.com/UglyToad/PdfPig)

## Quickstart

**You need**

- [.NET SDK 10](https://dotnet.microsoft.com/download) and the [Aspire CLI](https://aspire.dev) (the repo pins Aspire SDK 17.0.2 in `aspire.config.json`)
- [Node.js](https://nodejs.org) 20.9 or newer, for the Next.js app
- An **existing Microsoft Foundry resource** with a model deployment named `gpt-5-5`, and permission to call it with your Azure identity (for example after `az login`). No API key is used or stored.

Every audit calls the model and costs tokens.

**Configure** the AppHost with user secrets, so nothing reaches git:

```bash
cd src/MAF.StructuredOutput.AppHost
dotnet user-secrets set "Azure:SubscriptionId"     "<subscription guid>"
dotnet user-secrets set "Azure:ResourceGroup"      "<resource group of the Foundry resource>"
dotnet user-secrets set "Azure:Location"           "<region, e.g. westeurope>"
dotnet user-secrets set "Parameters:AIFoundryName" "<name of the Foundry resource>"
dotnet user-secrets set "Parameters:ResourceGroup" "<resource group of the Foundry resource>"
```

**Run** from the repo root:

```bash
aspire run
```

Open the dashboard link from the console, then the `copilotkit` resource, and ask in the chat: **"Audit Q3 2026"**.

### Things to ask

| Prompt | What you should see |
|---|---|
| `Audit Q3 2026` | Seven deals, **€210,500** signed, **€142,500** in the CRM, a **€68,000** gap, **€30,000** open pipeline |
| `Audit since May` | The same deals plus Proseware (May), which Q3 leaves out |
| `Which deals are only verbal?` | Northwind Traders, shown as open pipeline, not booked |
| A period with no deals | The chat says so and the board keeps its previous state |

Results depend on the model: treat this as the expected outcome, not a guarantee.

### What the audit finds (sample data, "Audit Q3 2026")

| Customer | Source | Documents | CRM | Result |
|---|---|---|---|---|
| Contoso Ltd | call notes | signed, €24,800 | €24,800 | matches |
| Fabrikam GmbH | email | signed, €48,500 | €48,500 | matches |
| Tailspin Toys | finance report (PDF) | signed, €18,200 | €18,200 | matches |
| Wingtip Toys | finance report (PDF) | signed, €21,000 | €21,000 | matches |
| Litware Inc | email | signed, €36,000 (upsell) | €30,000 | **differs**: the CRM is stale |
| Adventure Works | email | signed, €62,000 | none | **missing in CRM** |
| Northwind Traders | call notes | verbal, €30,000 | none | open pipeline, not booked |

The gap is the €62,000 that is missing plus the €6,000 difference on Litware. A deal whose check fails is flagged and left out of every total, never silently dropped.

## How it works

```mermaid
flowchart LR
    U["Browser<br/>CopilotKit chat + board"] <-->|AG-UI| N["Next.js<br/>CopilotKit runtime"]
    N <-->|AG-UI over HTTP| A
    subgraph S["AGUIServer (Microsoft Agent Framework)"]
        A["Analyst agent<br/>reads the inbox with tools"] -->|"AuditAnswer (strict schema)"| C["Checks.Validate<br/>quote, amount, currency, date"]
        C --> R["Compare with crm-export.csv"]
        R --> V["AuditView"]
    end
    A <--> M[("Azure OpenAI<br/>gpt-5-5")]
```

One agent run per turn:

1. The analyst agent reads `Data/inbox` with two tools, `list_documents` and `read_document`. It has no tool for the CRM.
2. Its final reply is an `AuditAnswer`: a chat sentence, the period it understood, and a list of deals, each with a **verbatim evidence quote**.
3. `Checks.Validate` looks every quote up in the real files, checks that the amount is in it, that the currency is EUR and the date is inside the period, then compares signed deals with the CRM.
4. The checked `AuditView` goes to the browser as an AG-UI state snapshot. Only the answer sentence becomes a chat message, streamed while the model writes it.
5. The board validates the state with Zod and renders it. The server sends each quote's position, so the UI does no searching.

The board changes **once** per turn, after the answer is complete and the checks are done, so it always shows one complete, checked audit.

### What to look at

| Idea | Where |
|---|---|
| Native structured output: the schema is generated from C# records and sent with `strict: true` | [`Contract.cs`](src/MAF.StructuredOutput.AGUIServer/Contract.cs), [`AuditAgent.cs`](src/MAF.StructuredOutput.AGUIServer/AuditAgent.cs) |
| Tools that read unstructured input, with a closed set of file names instead of paths | [`DocumentStore.cs`](src/MAF.StructuredOutput.AGUIServer/DocumentStore.cs) |
| Value checks in code, and sums computed from verified deals only | [`Checks.cs`](src/MAF.StructuredOutput.AGUIServer/Checks.cs) |
| The CRM stays on the code side, so the model cannot bend its answer toward it | [`CrmStore.cs`](src/MAF.StructuredOutput.AGUIServer/CrmStore.cs) |
| Streaming the `answer` text out of partial JSON | [`AnswerExtractor.cs`](src/MAF.StructuredOutput.AGUIServer/AnswerExtractor.cs) |
| Publishing the result as AG-UI shared state | [`Program.cs`](src/MAF.StructuredOutput.AGUIServer/Program.cs) |
| A UI that renders and validates that state | [`CopilotKit/`](src/MAF.StructuredOutput.CopilotKit) |

## Try your own data

Drop `.txt` or `.pdf` files into `src/MAF.StructuredOutput.AGUIServer/Data/inbox/` and edit `Data/crm-export.csv`. Restart the server: documents are read once, at first use.

- Change a CRM amount and watch `matches` turn into `differs`.
- Add a document with a deal in another currency. The deal is marked **Check failed** and left out of the totals.

## Troubleshooting

- **Schema errors from the model API.** The agent runs `strict` structured output together with parallel tool calls. Azure documents that combination as unsupported, but it worked on the deployment used for the post. If you see schema errors, set `AllowMultipleToolCalls = false` in [`AuditAgent.cs`](src/MAF.StructuredOutput.AGUIServer/AuditAgent.cs).
- **The front end does not start because packages are missing.** Run `npm install` once in `src/MAF.StructuredOutput.CopilotKit`.
- **The board stays empty or stale.** The server sends no snapshot when the reply is cut off, refused or empty, and says so in the chat. Check the AGUIServer logs in the Aspire dashboard.

## Limitations

This is demo code: no authentication on the agent endpoint, no persistence, no tests. Do not expose it to a network.

- **The checks cover the numbers, not the story.** A verbal deal that the model labels "signed" and quotes truthfully passes. Neither the customer nor the date is tied to the quote.
- **The period is chosen by the model.** The date check tests consistency with the period the model reports, not with what the user meant.
- **Inbox documents are untrusted input to the model.** Text inside an email can try to steer it, and the checks would not notice a well-quoted fake deal.
- **Customer matching is simple:** lower case, no punctuation, no legal form (`Litware Inc.` equals `Litware`, `Fabrikam GmbH` equals `Fabrikam AG`, but `Litware Systems` does not equal `Litware`). The same deal in two files is counted twice. A real system needs entity resolution and deduplication.
- **EUR only.** The model must not invent exchange rates, so any other currency fails the check.
- **The agent reads whole documents with tools.** That suits a small inbox, not thousands of files.
- **The C# contract and `lib/audit.ts` are mirrored by hand.** In a real project, generate one from the other.
- **Preview software.** The AG-UI hosting package (`Microsoft.Agents.AI.Hosting.AGUI.AspNetCore` 1.29.0-preview) is a preview and may change.

## Repository layout

```
src/
  MAF.StructuredOutput.AGUIServer/       ASP.NET agent host: agent, schema, checks, data
    Data/inbox/                          the unstructured input (.txt, .pdf)
    Data/crm-export.csv                  the structured second source
  MAF.StructuredOutput.CopilotKit/       Next.js UI (CopilotKit, Tailwind, Zod)
  MAF.StructuredOutput.AppHost/          Aspire orchestration
  MAF.StructuredOutput.ServiceDefaults/  shared Aspire defaults (telemetry, health, resilience)
```

## License

[MIT](LICENSE)

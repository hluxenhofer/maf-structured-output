using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MAF.StructuredOutput.AGUIServer;

// ---- What the model returns (native structured output). The JSON schema is generated from these types. ----

/// <summary>The complete structured output of one turn. <see cref="Answer"/> comes first so it can be streamed into the chat.</summary>
public sealed record AuditAnswer(
    [property: Description("Reply for the chat: one or two sentences that say what you found. Use only figures the documents state.")]
    string Answer,
    Period Period,
    [property: Description("Every deal in the period, each deal once, even if several documents mention it. Empty if the question needs no deal list.")]
    Deal[] Deals);

/// <summary>The date range the model resolved from the user's wording ("Q3 2026"). Deals outside it fail a check.</summary>
public sealed record Period(
    [property: Description("First day of the period the user asked for, as YYYY-MM-DD.")]
    string From,
    [property: Description("Last day of the period the user asked for, as YYYY-MM-DD.")]
    string To);

/// <summary>One deal as the model extracted it. Values are claims until <see cref="Checks"/> has verified them.</summary>
public sealed record Deal(
    [property: Description("Customer name as the document writes it, e.g. 'Fabrikam GmbH'.")]
    string Customer,
    [property: Description("EMEA, AMER or APAC; null if the document does not say.")]
    string? Region,
    [property: Description("signed = contract signed. verbal = customer agreed but nothing is signed. forecast = only hoped for or estimated.")]
    Stage Stage,
    [property: Description("The amount exactly as the document states it, as a plain number (1.234,56 -> 1234.56). Never compute, sum or convert.")]
    decimal Amount,
    [property: Description("ISO currency code as stated in the document, e.g. 'EUR'.")]
    string Currency,
    [property: Description("Date of the signature (signed), or the date the document records the customer's statement (verbal, forecast), as YYYY-MM-DD. Never a future date.")]
    string Date,
    [property: Description("Verbatim text copied from the document that states the amount. Never paraphrase.")]
    string Evidence);

/// <summary>How firm a deal is. Only <see cref="Signed"/> deals are booked and compared with the CRM.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Stage>))]
public enum Stage
{
    [JsonStringEnumMemberName("signed")] Signed,
    [JsonStringEnumMemberName("verbal")] Verbal,
    [JsonStringEnumMemberName("forecast")] Forecast,
}

// ---- What the UI gets as AG-UI state: the deals plus the result of the code checks. Mirrors MAF.StructuredOutput.CopilotKit/lib/audit.ts ----

/// <summary>What code concluded about one deal. The model never sees the CRM, so it cannot bend toward it.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<AuditStatus>))]
public enum AuditStatus
{
    /// <summary>Signed, and the CRM holds the same amount.</summary>
    [JsonStringEnumMemberName("match")] Match,
    /// <summary>Signed, but the CRM holds a different amount.</summary>
    [JsonStringEnumMemberName("conflict")] Conflict,
    /// <summary>Signed, but the CRM does not know the customer.</summary>
    [JsonStringEnumMemberName("missing")] MissingInCrm,
    /// <summary>Verbal or forecast: nothing to book yet.</summary>
    [JsonStringEnumMemberName("unsigned")] NotSigned,
    /// <summary>A check failed, so the deal is neither booked nor compared.</summary>
    [JsonStringEnumMemberName("unverified")] Unverified,
}

/// <param name="Source">File the evidence quote was found in.</param>
/// <param name="Start">Where the quote starts in that file's text, and how long it is: the UI highlights it.</param>
public sealed record DealView(
    Deal Deal, string? Source, int? Start, int? Length, decimal? CrmAmount, AuditStatus Status, string[] Problems);

/// <summary>Full text of a document that holds a quote, so the UI can show it with the quote highlighted.</summary>
public sealed record SourceDocument(string Name, string Text);

/// <summary>All sums are computed by code from verified deals, never taken from the model.</summary>
/// <param name="Signed">Sum of verified signed deals.</param>
/// <param name="InCrm">Sum of the CRM amounts for those deals (0 where the CRM has no record).</param>
/// <param name="Gap"><c>Signed</c> minus <c>InCrm</c>.</param>
/// <param name="Pipeline">Sum of verified verbal and forecast deals.</param>
public sealed record Totals(decimal Signed, decimal InCrm, decimal Gap, decimal Pipeline);

/// <summary>The AG-UI shared state the board renders: period, totals, every deal with its check result, and the proof documents.</summary>
public sealed record AuditView(Period Period, Totals Totals, DealView[] Deals, SourceDocument[] Documents);

/// <summary>Shared serializer settings (web defaults, camelCase). Used for the schema, the model output and the UI state, so all three agree.</summary>
public static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}

using System.Globalization;
using System.Text.RegularExpressions;

namespace MAF.StructuredOutput.AGUIServer;

/// <summary>
/// The schema guarantees the SHAPE of the model output (types, enum values), not its VALUES. Because the output is typed,
/// the value checks are a few lines: every deal needs a verbatim quote that exists in a document and contains its amount,
/// and signed deals are then compared with the CRM.
/// </summary>
public static partial class Checks
{
    // Hand-built formats: named cultures like de-DE throw under invariant globalization.
    private static readonly NumberFormatInfo English = new() { NumberDecimalSeparator = ".", NumberGroupSeparator = "," };
    private static readonly NumberFormatInfo German = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };

    /// <summary>
    /// Checks every deal of the model answer and builds the view for the board. A deal with any problem is
    /// <see cref="AuditStatus.Unverified"/>: it is excluded from all totals and not compared with the CRM.
    /// </summary>
    /// <param name="answer">The typed model output.</param>
    /// <param name="documents">File name to document text.</param>
    /// <param name="crm">The CRM export that signed deals are compared with.</param>
    /// <returns>Deals with status and problems, totals computed by code, and the source documents the UI needs for highlighting.</returns>
    public static AuditView Validate(AuditAnswer answer, IReadOnlyDictionary<string, string> documents, CrmStore crm)
    {
        var fromOk = TryParseDay(answer.Period.From, out var from);
        var toOk = TryParseDay(answer.Period.To, out var to);
        var periodOk = fromOk && toOk && from <= to;

        var deals = answer.Deals.Select(deal =>
        {
            List<string> problems = [];
            var found = FindQuote(documents, deal.Evidence);

            if (found is null) problems.Add("evidence not found in any document");
            else if (!AmountAppearsIn(deal.Amount, deal.Evidence)) problems.Add($"amount {deal.Amount:0.##} is not in its evidence quote");
            if (deal.Currency != "EUR") problems.Add("currency is not EUR"); // a model must not invent an exchange rate
            if (!periodOk) problems.Add("interpreted period is invalid");
            if (!TryParseDay(deal.Date, out var day)) problems.Add("date is not yyyy-MM-dd");
            else if (periodOk && (day < from || day > to)) problems.Add("date is outside the interpreted period");

            var crmAmount = crm.Find(deal.Customer)?.Amount;
            var status = problems.Count > 0 ? AuditStatus.Unverified
                : deal.Stage != Stage.Signed ? AuditStatus.NotSigned
                : crmAmount is null ? AuditStatus.MissingInCrm
                : crmAmount == deal.Amount ? AuditStatus.Match
                : AuditStatus.Conflict;

            return new DealView(deal, found?.Name, found?.Start, found?.Length, crmAmount, status, [.. problems]);
        }).ToArray();

        // Sums come from verified deals only. The model's own arithmetic is never used.
        var verified = deals.Where(d => d.Problems.Length == 0).ToArray();
        var signed = verified.Where(d => d.Deal.Stage == Stage.Signed).Sum(d => d.Deal.Amount);
        var inCrm = verified.Where(d => d.Deal.Stage == Stage.Signed).Sum(d => d.CrmAmount ?? 0);
        var pipeline = verified.Where(d => d.Deal.Stage != Stage.Signed).Sum(d => d.Deal.Amount);

        // The UI shows the source text of every file that holds a quote, so the user can see the proof.
        var sources = deals.Select(d => d.Source).OfType<string>().Distinct()
            .Select(name => new SourceDocument(name, documents[name])).ToArray();

        return new AuditView(answer.Period, new Totals(signed, inCrm, signed - inCrm, pipeline), deals, sources);
    }

    /// <summary>
    /// Finds the quote in the ORIGINAL text, ignoring differences in white space (a line break inside the quote is fine),
    /// and returns where it is, so the UI can highlight it.
    /// </summary>
    private static (string Name, int Start, int Length)? FindQuote(IReadOnlyDictionary<string, string> documents, string quote)
    {
        var words = quote.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return null;

        var pattern = new Regex(string.Join(@"\s+", words.Select(Regex.Escape)), RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        foreach (var (name, text) in documents)
        {
            var match = pattern.Match(text);
            if (match.Success) return (name, match.Index, match.Length);
        }
        return null;
    }

    /// <summary>Strict <c>yyyy-MM-dd</c>: the format the schema asks for, nothing else is accepted.</summary>
    private static bool TryParseDay(string text, out DateOnly day) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day);

    /// <summary>
    /// True if the number is written in the quote in an English or German spelling (grouped or not).
    /// It must stand alone: 12 does not match inside 2026-08-12 or 1,412,350.
    /// </summary>
    private static bool AmountAppearsIn(decimal amount, string quote)
    {
        HashSet<string> spellings = [];
        foreach (var format in new[] { English, German })
            foreach (var pattern in new[] { "0.##", "0.00", "#,0.##", "#,0.00" })
                spellings.Add(amount.ToString(pattern, format));

        return spellings.Any(s => Regex.IsMatch(quote, $@"(?<![\d.,\-/]){Regex.Escape(s)}(?![\d\-/]|[.,]\d)"));
    }
}

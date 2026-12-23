using System.Globalization;
using System.Text.RegularExpressions;

namespace MAF.StructuredOutput.AGUIServer;

/// <summary>One row of the CRM export: the amount booked for a customer.</summary>
public sealed record CrmRecord(string Customer, decimal Amount);

/// <summary>
/// The structured second source: Data/crm-export.csv. Only code reads it. The model gets no tool for it,
/// so the thing the extraction is checked against cannot influence the extraction.
/// </summary>
public sealed partial class CrmStore(IHostEnvironment env)
{
    /// <summary>Loaded on first use. Expects a header line and rows <c>customer,amount</c> with an invariant-culture amount; one row per normalized customer name.</summary>
    private readonly Lazy<IReadOnlyDictionary<string, CrmRecord>> records = new(() =>
        File.ReadLines(Path.Combine(env.ContentRootPath, "Data", "crm-export.csv")).Skip(1)
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => line.Split(','))
            .Select(c => new CrmRecord(c[0], decimal.Parse(c[1], CultureInfo.InvariantCulture)))
            .ToDictionary(r => Key(r.Customer)));

    /// <summary>Looks a customer up by normalized name (see <see cref="Key"/>); <c>null</c> if the CRM does not know it.</summary>
    public CrmRecord? Find(string customer) => records.Value.GetValueOrDefault(Key(customer));

    [GeneratedRegex(@"[^a-z0-9 ]")]
    private static partial Regex Punctuation();

    [GeneratedRegex(@"\s+(gmbh|inc|ltd|llc|ag|corp|plc|co|sa)$")]
    private static partial Regex LegalForm();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    /// <summary>Matching by name is deliberately simple: lower case, no punctuation, no legal form ("Litware Inc." = "Litware").</summary>
    public static string Key(string customer)
    {
        var name = Punctuation().Replace(customer.ToLowerInvariant(), " ").Trim();
        name = Whitespace().Replace(name, " ");
        return LegalForm().Replace(name, "");
    }
}

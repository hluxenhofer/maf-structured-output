using System.ComponentModel;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace MAF.StructuredOutput.AGUIServer;

/// <summary>The unstructured input: emails and call notes (.txt) and a report (.pdf) in Data/inbox. Also the source of the agent's read tools.</summary>
public sealed class DocumentStore(IHostEnvironment env)
{
    /// <summary>Loaded on first use. File name to extracted text, sorted by name.</summary>
    private readonly Lazy<IReadOnlyDictionary<string, string>> documents = new(() =>
        Directory.EnumerateFiles(Path.Combine(env.ContentRootPath, "Data", "inbox"))
            .Where(f => Path.GetExtension(f) is ".txt" or ".pdf").Order()
            .ToDictionary(f => Path.GetFileName(f), ReadText));

    /// <summary>File name to document text, used to find the evidence quotes.</summary>
    public IReadOnlyDictionary<string, string> All => documents.Value;

    [Description("Lists the documents in the sales inbox: emails and call notes (.txt) and reports (.pdf).")]
    public string[] ListDocuments() => [.. All.Keys];

    [Description("Returns the text of one document.")]
    public string ReadDocument([Description("File name exactly as returned by list_documents.")] string fileName) =>
        // The model controls this argument: only known document names are accepted, never a path.
        All.TryGetValue(fileName, out var text) ? text : throw new ArgumentException($"Unknown document '{fileName}'. Call list_documents first.");

    /// <summary>Plain text for .txt (line endings normalized to <c>\n</c>); extracted page text for .pdf. Quote matching runs on exactly this text.</summary>
    private static string ReadText(string path)
    {
        if (Path.GetExtension(path) == ".txt") return File.ReadAllText(path).ReplaceLineEndings("\n").Trim();

        using var document = PdfDocument.Open(path);
        // ContentOrderTextExtractor keeps lines apart; page.Text can glue them together and break verbatim quotes.
        return string.Join("\n", document.GetPages().Select(page => ContentOrderTextExtractor.GetText(page))).Trim();
    }
}

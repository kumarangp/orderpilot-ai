using OrderPilot.Core.Rag;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace OrderPilot.Api.Rag;

// Reads text from PDF (via PdfPig, open source) and plain .txt / .md files.
// TRANSIENT: stateless, created per use.
// Note: scanned PDFs are images with no text layer; they would need OCR, which is out of scope.
public sealed class FileTextExtractor : ITextExtractor
{
    private static readonly string[] Supported = [".pdf", ".txt", ".md"];

    public bool CanRead(string fileName) =>
        Supported.Contains(Path.GetExtension(fileName).ToLowerInvariant());

    public IReadOnlyList<string> ExtractPages(Stream file, string fileName)
    {
        if (Path.GetExtension(fileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            using var pdf = PdfDocument.Open(file);
            // ContentOrderTextExtractor keeps reading order and line breaks better than page.Text
            return pdf.GetPages().Select(page => ContentOrderTextExtractor.GetText(page)).ToList();
        }

        using var reader = new StreamReader(file);
        var text = reader.ReadToEnd();
        // A form-feed character marks a page break in plain text; otherwise it is one page.
        return text.Split('\f');
    }
}

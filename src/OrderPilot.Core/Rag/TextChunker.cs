using System.Text;
using System.Text.RegularExpressions;
using OrderPilot.Core.Models;

namespace OrderPilot.Core.Rag;

// Splits each page into chunks of about MaxChars, on paragraph boundaries where possible.
// - Chunks never cross a page, so every chunk can be cited with an exact page number.
// - Consecutive chunks overlap by about OverlapChars, so a sentence cut at a boundary
//   still appears whole in one of them.
// TRANSIENT: stateless and cheap.
public sealed partial class TextChunker(int maxChars = 800, int overlapChars = 150) : ITextChunker
{
    public IReadOnlyList<TextChunk> Chunk(IReadOnlyList<string> pages)
    {
        var chunks = new List<TextChunk>();
        var index = 0;

        for (var p = 0; p < pages.Count; p++)
        {
            var current = new StringBuilder();
            foreach (var paragraph in Paragraphs(pages[p]).SelectMany(SplitLong))
            {
                if (current.Length > 0 && current.Length + 2 + paragraph.Length > maxChars)
                {
                    var text = current.ToString().Trim();
                    chunks.Add(new TextChunk(p + 1, index++, text));
                    current.Clear().Append(Tail(text));
                }
                if (current.Length > 0) current.Append("\n\n");
                current.Append(paragraph);
            }

            var last = current.ToString().Trim();
            if (last.Length > 0) chunks.Add(new TextChunk(p + 1, index++, last));
        }
        return chunks;
    }

    // Blank lines separate paragraphs; inside a paragraph, collapse runs of whitespace.
    private static IEnumerable<string> Paragraphs(string page) =>
        BlankLine().Split(page.Replace("\r\n", "\n"))
            .Select(p => Whitespace().Replace(p, " ").Trim())
            .Where(p => p.Length > 0);

    // A single paragraph longer than MaxChars is cut on word boundaries.
    private IEnumerable<string> SplitLong(string paragraph)
    {
        if (paragraph.Length <= maxChars)
        {
            yield return paragraph;
            yield break;
        }
        var piece = new StringBuilder();
        foreach (var word in paragraph.Split(' '))
        {
            if (piece.Length > 0 && piece.Length + 1 + word.Length > maxChars)
            {
                yield return piece.ToString();
                piece.Clear();
            }
            if (piece.Length > 0) piece.Append(' ');
            piece.Append(word);
        }
        if (piece.Length > 0) yield return piece.ToString();
    }

    // The last ~OverlapChars of a chunk, starting at a word boundary.
    private string Tail(string text)
    {
        if (text.Length <= overlapChars) return "";
        var space = text.IndexOf(' ', text.Length - overlapChars);
        return space < 0 ? "" : text[(space + 1)..];
    }

    [GeneratedRegex(@"\n\s*\n")] private static partial Regex BlankLine();
    [GeneratedRegex(@"\s+")] private static partial Regex Whitespace();
}

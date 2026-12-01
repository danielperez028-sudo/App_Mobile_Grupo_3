using System.Globalization;
using System.Text;
using ReadBuddy.Models;

namespace ReadBuddy.Services;

// Finds dictionary entries for the words of a story:
// ignores capitals, accents and punctuation, and understands simple plurals.
public static class VocabularyIndex
{
    private static readonly char[] Punctuation =
        { '.', ',', ';', ':', '!', '?', '¡', '¿', '"', '“', '”', '«', '»', '(', ')', '…', '\'', '’', '-', '—' };

    // "¡Volcán!," -> "Volcán"  (for showing the word to the student)
    public static string Clean(string word) => word.Trim().Trim(Punctuation);

    // "¡Volcán!," -> "volcan"  (for comparing)
    public static string Normalize(string word)
    {
        var decomposed = Clean(word).ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();

        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                // Drop accents (á -> a) but keep the tilde of ñ
                if (c == '\u0303' && sb.Length > 0 && sb[^1] == 'n') sb.Append(c);
                continue;
            }
            sb.Append(c);
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    // Single-word terms only
    public static Dictionary<string, VocabularyWord> Build(IEnumerable<VocabularyWord> words)
    {
        var index = new Dictionary<string, VocabularyWord>();

        foreach (var word in words)
        {
            var key = Normalize(word.Term);
            if (key.Length > 0 && !key.Contains(' '))
                index.TryAdd(key, word);
        }

        return index;
    }

    public static VocabularyWord? Find(Dictionary<string, VocabularyWord> index, string rawWord)
    {
        var key = Normalize(rawWord);
        if (key.Length == 0) return null;

        if (index.TryGetValue(key, out var found)) return found;

        // Simple plurals: "volcanes" -> "volcan", "gatos" -> "gato"
        if (key.Length > 3 && key.EndsWith("es") && index.TryGetValue(key[..^2], out found)) return found;
        if (key.Length > 2 && key.EndsWith('s') && index.TryGetValue(key[..^1], out found)) return found;

        return null;
    }
}
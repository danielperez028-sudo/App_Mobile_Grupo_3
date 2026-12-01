using System.Text.RegularExpressions;

namespace ReadBuddy.Services;

// Turns the text a photo gives back into text the reader can split into sentences
public static class OcrTextCleaner
{
    public static string Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;

        // Rejoin words split with a hyphen at the end of a line: "pala-\nbra" -> "palabra"
        var result = Regex.Replace(text, @"(\p{L})-\r?\n\s*(\p{Ll})", "$1$2");

        // Text with real sentences: the line breaks are only the photo's line wraps, so join them
        if (Regex.IsMatch(result, @"[.!?…]"))
            return Regex.Replace(result, @"\s+", " ").Trim();

        // Titles, lists or poems without punctuation: keep one line per paragraph
        var lines = result.Split(new[] { '\r', '\n' },
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return string.Join("\n", lines);
    }
}
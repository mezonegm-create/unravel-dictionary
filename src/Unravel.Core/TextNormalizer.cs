using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Unravel.Core;

/// <summary>
/// Normalisation rules shared with tools/dbbuild/textnorm.py. A key produced here matches
/// the <c>norm</c> / <c>form_norm</c> columns written by the database builder.
/// </summary>
public static partial class TextNormalizer
{
    private static readonly Dictionary<char, char> Map = new()
    {
        ['’'] = '\'', ['‘'] = '\'', ['ʼ'] = '\'', ['`'] = '\'', ['´'] = '\'',
        ['‐'] = '-', ['‑'] = '-', ['‒'] = '-', ['–'] = '-', ['—'] = '-', ['−'] = '-',
    };

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"[A-Za-zÀ-ɏ][A-Za-zÀ-ɏ'\-]*")]
    private static partial Regex WordToken();

    public static string Clean(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var t = text.Normalize(NormalizationForm.FormC);
        var sb = new StringBuilder(t.Length);
        foreach (var c in t) sb.Append(Map.TryGetValue(c, out var r) ? r : c);
        return Whitespace().Replace(sb.ToString(), " ").Trim();
    }

    public static string Key(string? text)
    {
        var t = Clean(text).ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(t.Length);
        foreach (var c in t)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Splits text into word tokens with their character offsets.</summary>
    public static IEnumerable<(int Start, int Length, string Word)> Tokens(string text)
    {
        foreach (Match m in WordToken().Matches(text))
        {
            var w = m.Value.TrimEnd('\'', '-');
            if (w.Length > 0) yield return (m.Index, w.Length, w);
        }
    }

    /// <summary>Trims punctuation around a phrase selected in another program.</summary>
    public static string TidySelection(string? text, int maxLength = 80)
    {
        var t = Clean(text);
        t = t.Trim(' ', '.', ',', ';', ':', '!', '?', '"', '\'', '(', ')', '[', ']', '{', '}', '<', '>', '*', '“', '”');
        if (t.Length > maxLength) t = t[..maxLength];
        return t;
    }
}

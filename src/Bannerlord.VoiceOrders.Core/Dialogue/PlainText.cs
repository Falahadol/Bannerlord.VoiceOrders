using System.Text.RegularExpressions;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

internal static class PlainText
{
    private const string Ellipsis = "…";

    private static readonly char[] SentenceEnds = { '.', '!', '?', '…' };
    private static readonly Regex Markup = new("<[^>]*>", RegexOptions.CultureInvariant);
    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.CultureInvariant);

    public static string From(string text) => Whitespace.Replace(Markup.Replace(text, ""), " ").Trim();

    public static string Shorten(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        var start = text.Substring(0, maxLength);
        var sentenceEnd = start.LastIndexOfAny(SentenceEnds);
        if (sentenceEnd >= maxLength / 2)
        {
            return start.Substring(0, sentenceEnd + 1);
        }

        var wordEnd = start.LastIndexOf(' ');
        return start.Substring(0, wordEnd > 0 ? wordEnd : maxLength - Ellipsis.Length) + Ellipsis;
    }
}

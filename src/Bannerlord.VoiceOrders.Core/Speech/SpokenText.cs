using System.Text.RegularExpressions;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class SpokenText
{
    private static readonly Regex Separator = new(@"[^\p{L}\p{Nd}]+", RegexOptions.CultureInvariant);

    public static bool IsQuestion(string text) => text.Contains("?");

    public static string Normalize(string text) =>
        Separator
            .Replace(NumberWords.DropEndings(text.ToLowerInvariant().Replace('ё', 'е')), gap => string.IsNullOrWhiteSpace(gap.Value) ? " " : ", ")
            .Trim(' ', ',');
}

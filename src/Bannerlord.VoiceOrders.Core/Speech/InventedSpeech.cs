using System.Text.RegularExpressions;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class InventedSpeech
{
    private static readonly string[] Credits =
    {
        @"продолжение следует",
        @"субтитры \w+ \w+",
        @"добавил субтитры \w+",
        @"редактор субтитров( \w+){1,2}",
        @"корректор( \w+){1,2}",
        @"звучит музыка"
    };

    private static readonly string[] Captions =
    {
        @"\*[^*]*\*",
        @"\p{Lu}+ МУЗЫКА",
        @"КОНЕЦ",
        @"\p{L}*(?<letter>\p{L})\k<letter>{9,}\p{L}*"
    };

    private static readonly Regex OnlyCredits = new($@"^(( |^)({string.Join("|", Credits)}))+$", RegexOptions.CultureInvariant);
    private static readonly Regex OnlyCaption = new($@"^({string.Join("|", Captions)})\W*$", RegexOptions.CultureInvariant);
    private static readonly Regex Separators = new(@"\W+", RegexOptions.CultureInvariant);

    public static string Remove(string text) => IsInvented(text) ? "" : text;

    private static bool IsInvented(string text) =>
        OnlyCaption.IsMatch(text) || OnlyCredits.IsMatch(Separators.Replace(text, " ").Trim().ToLowerInvariant());
}

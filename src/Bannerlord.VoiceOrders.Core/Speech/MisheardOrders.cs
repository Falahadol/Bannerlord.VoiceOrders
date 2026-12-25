using System.Text.RegularExpressions;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class MisheardOrders
{
    private static readonly Regex WallOfAccounts = new(@"\b(стен\w*) сч[её]т\w*", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex Aim = new(@"\b[зс]елься\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex Bristle = new(@"\bощетиниц\w*", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    public static string Restore(string phrase) =>
        Aim.Replace(Bristle.Replace(WallOfAccounts.Replace(phrase, "$1 щитов"), "ощетиниться"), "целься");
}

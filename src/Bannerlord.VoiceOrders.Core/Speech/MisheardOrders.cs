using System.Text.RegularExpressions;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class MisheardOrders
{
    private static readonly Regex WallOfAccounts = new(@"\b(стен\w*) сч[её]т\w*", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex Bristle = new(@"\bощетиниц\w*", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    public static string Restore(string phrase) => Bristle.Replace(WallOfAccounts.Replace(phrase, "$1 щитов"), "ощетиниться");
}

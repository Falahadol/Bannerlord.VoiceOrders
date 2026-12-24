using System.Text.RegularExpressions;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class NumberWords
{
    private static readonly string[] Cardinals = ["один", "два", "три", "четыре", "пять", "шесть", "семь", "восемь", "девять", "десять"];
    private static readonly string[] OrdinalStems = ["перв", "втор", "трет", "четверт", "пят", "шест", "седьм", "восьм", "девят", "десят"];
    private const int Third = 3;

    private static readonly Regex DigitsWithEnding = new(@"(\d)-?(?:я|й|ая|ый|ой|ий|ей|ое|е|ые|му)\b", RegexOptions.CultureInvariant);

    public static int Greatest => Cardinals.Length;

    public static string Ordinal(int number) =>
        number == Third
            ? "(?:третий|треть(?:я|е|ей|ему))"
            : $"{OrdinalStems[number - 1]}(?:ый|ой|ая|ое|ому)";

    public static string Feminine(int number) => number == Third ? "третья" : OrdinalStems[number - 1] + "ая";

    public static string FeminineDative(int number) => number == Third ? "третьей" : OrdinalStems[number - 1] + "ой";

    public static string Plural(int number) => number == Third ? "третьи" : OrdinalStems[number - 1] + "ые";

    public static string PluralDative(int number) => number == Third ? "третьим" : OrdinalStems[number - 1] + "ым";

    public static string Cardinal(int number) => Cardinals[number - 1];

    public static string DropEndings(string text) => DigitsWithEnding.Replace(text, "$1");
}

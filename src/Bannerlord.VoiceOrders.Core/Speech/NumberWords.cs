using System.Linq;
using System.Text.RegularExpressions;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class NumberWords
{
    public const string Tens = "(?:двадцать|тридцать|сорок|пятьдесят)";

    private static readonly string[] TeenStems =
    [
        "одиннадцат", "двенадцат", "тринадцат", "четырнадцат", "пятнадцат", "шестнадцат", "семнадцат", "восемнадцат", "девятнадцат", "двадцат"
    ];

    private static readonly string[] Cardinals = ["один", "два", "три", "четыре", "пять", "шесть", "семь", "восемь", "девять", "десять", .. TeenStems.Select(stem => stem + "ь")];
    private static readonly string[] OrdinalStems = ["перв", "втор", "трет", "четверт", "пят", "шест", "седьм", "восьм", "девят", "десят", .. TeenStems];
    private const int Third = 3;

    private static readonly Regex DigitsWithEnding = new(@"(\d)-?(?:я|й|ая|ый|ой|ий|ей|ое|е|ые|му|го|ого|х|ых)\b", RegexOptions.CultureInvariant);

    public static int Greatest => Cardinals.Length;

    public static string Ordinal(int number) =>
        number == Third
            ? "(?:третий|треть(?:я|е|ей|ему))"
            : $"{OrdinalStems[number - 1]}(?:ый|ой|ая|ое|ому)";

    public static string Nominative(int number) => $"(?:{Masculine(number)}|{Feminine(number)})";

    public static string Masculine(int number) =>
        number == Third ? "третий" : OrdinalStems[number - 1] + (OrdinalStems[number - 1] is "втор" or "шест" or "седьм" or "восьм" ? "ой" : "ый");

    public static string MasculineDative(int number) => number == Third ? "третьему" : OrdinalStems[number - 1] + "ому";

    public static string MasculineGenitive(int number) => number == Third ? "третьего" : OrdinalStems[number - 1] + "ого";

    public static string Feminine(int number) => number == Third ? "третья" : OrdinalStems[number - 1] + "ая";

    public static string FeminineDative(int number) => number == Third ? "третьей" : OrdinalStems[number - 1] + "ой";

    public static string FeminineGenitive(int number) => FeminineDative(number);

    public static string Plural(int number) => number == Third ? "третьи" : OrdinalStems[number - 1] + "ые";

    public static string PluralDative(int number) => number == Third ? "третьим" : OrdinalStems[number - 1] + "ым";

    public static string PluralGenitive(int number) => number == Third ? "третьих" : OrdinalStems[number - 1] + "ых";

    public static string OrdinalInAnyForm(int number) =>
        number == Third
            ? "трет(?:ий|ь(?:я|е|ю|и|ей|его|ему|ем|их|им|ими))"
            : $"{OrdinalStems[number - 1]}(?:ый|ой|ая|ое|ую|ые|ого|ому|ом|ых|ым|ыми)";

    public static string Cardinal(int number) => Cardinals[number - 1];

    public static string DropEndings(string text) => DigitsWithEnding.Replace(text, "$1");
}

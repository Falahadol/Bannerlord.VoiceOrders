using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class SpokenNumbers
{
    private const int Ten = 10;
    private const int Hundred = 100;
    private const int Thousand = 1000;

    private static readonly Regex Digits = new(@"^\d+", RegexOptions.CultureInvariant);

    private static readonly IReadOnlyDictionary<string, float> Values = ByWord(
    [
        (1, "один одна одно одного одной одному одну одним одном"),
        (1.5f, "полтора полторы полутора"),
        (2, "два две двух двум двумя пара пару пары паре"),
        (3, "три трех трем тремя"),
        (4, "четыре четырех четырем четырьмя"),
        .. Enumerable.Range(5, NumberWords.Greatest - 4).Select(number => ((float)number, WithEndings(NumberWords.Cardinal(number)))),
        (8, "восьми восьмью"),
        (30, WithEndings("тридцать")),
        (40, "сорок сорока"),
        (50, "пятьдесят пятидесяти пятьюдесятью полсотни полусотни полусотне полусотню"),
        (60, "шестьдесят шестидесяти шестьюдесятью"),
        (70, "семьдесят семидесяти семьюдесятью"),
        (80, "восемьдесят восьмидесяти восемьюдесятью"),
        (90, "девяносто девяноста"),
        (100, "сто ста"),
        (150, "полтораста полутораста"),
        (200, "двести двухсот двумстам двухстах"),
        (300, "триста трехсот тремстам трехстах"),
        (400, "четыреста четырехсот четыремстам четырехстах"),
        (500, "пятьсот пятисот пятистам пятистах полкилометра полукилометре"),
        (600, "шестьсот шестисот шестистам шестистах"),
        (700, "семьсот семисот семистам семистах"),
        (800, "восемьсот восьмисот восьмистам восьмистах"),
        (900, "девятьсот девятисот девятистам девятистах")
    ]);

    private static readonly IReadOnlyDictionary<string, float> Scales = ByWord(
    [
        (Ten, "десяток десятка десятке десятку десятки десятков десятках"),
        (Hundred, "сотня сотни сотне сотню сотен сотнях"),
        (Thousand, "тысяча тысячи тысяче тысячу тысяч тысячах километр километра километре километров километрах км")
    ]);

    public static IReadOnlyCollection<float> In(string phrase) =>
        new HashSet<float>(SpokenText.Normalize(phrase).Split(',').SelectMany(part => InPart(part.Split(' '))));

    private static IEnumerable<float> InPart(IEnumerable<string> words)
    {
        float? number = null;
        var place = 0f;
        foreach (var word in words)
        {
            if (Scales.TryGetValue(word, out var scale))
            {
                number = (number ?? 1) * scale;
                place = scale;
            }
            else if (ValueOf(word) is not { } value)
            {
                if (number is { } said)
                {
                    yield return said;
                }

                number = null;
            }
            else if (number is { } beginning && value < place)
            {
                number = beginning + value;
                place = PlaceOf(value);
            }
            else
            {
                if (number is { } said)
                {
                    yield return said;
                }

                number = value;
                place = PlaceOf(value);
            }
        }

        if (number is { } last)
        {
            yield return last;
        }
    }

    private static float? ValueOf(string word) =>
        Values.TryGetValue(word, out var value) ? value
        : Digits.Match(word) is { Success: true } digits ? float.Parse(digits.Value, CultureInfo.InvariantCulture)
        : null;

    private static float PlaceOf(float value) =>
        value % Hundred == 0 ? Hundred
        : value > Ten && value % Ten == 0 ? Ten
        : 1;

    private static string WithEndings(string cardinal) => $"{cardinal} {cardinal.TrimEnd('ь')}и {cardinal}ю";

    private static Dictionary<string, float> ByWord(IEnumerable<(float Value, string Words)> numbers) =>
        numbers
            .SelectMany(number => number.Words.Split(' ').Select(word => (Word: word, number.Value)))
            .ToDictionary(number => number.Word, number => number.Value);
}

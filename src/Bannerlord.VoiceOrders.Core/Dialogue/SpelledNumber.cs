using System;
using System.Collections.Generic;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public static class SpelledNumber
{
    private const int Thousand = 1000;
    private const int Largest = Thousand * Thousand - 1;

    private static readonly string[] Units =
    {
        "", "один", "два", "три", "четыре", "пять", "шесть", "семь", "восемь", "девять",
        "десять", "одиннадцать", "двенадцать", "тринадцать", "четырнадцать", "пятнадцать", "шестнадцать", "семнадцать", "восемнадцать", "девятнадцать"
    };

    private static readonly string[] Tens = { "", "", "двадцать", "тридцать", "сорок", "пятьдесят", "шестьдесят", "семьдесят", "восемьдесят", "девяносто" };

    private static readonly string[] Hundreds = { "", "сто", "двести", "триста", "четыреста", "пятьсот", "шестьсот", "семьсот", "восемьсот", "девятьсот" };

    public static string Of(int number)
    {
        if (number is < 0 or > Largest)
        {
            throw new ArgumentOutOfRangeException(nameof(number), number, $"only numbers from 0 to {Largest} are spelled");
        }

        if (number == 0)
        {
            return "ноль";
        }

        var words = new List<string>();
        var thousands = number / Thousand;
        if (thousands > 0)
        {
            AddBelowThousand(words, thousands, isFeminine: true);
            words.Add(NameThousands(thousands));
        }

        AddBelowThousand(words, number % Thousand, isFeminine: false);
        return string.Join(" ", words);
    }

    private static void AddBelowThousand(ICollection<string> words, int number, bool isFeminine)
    {
        var rest = number % 100;
        var unit = rest < Units.Length ? rest : rest % 10;
        Add(words, Hundreds[number / 100]);
        Add(words, rest < Units.Length ? "" : Tens[rest / 10]);
        Add(words, (unit, isFeminine) switch
        {
            (1, true) => "одна",
            (2, true) => "две",
            _ => Units[unit]
        });
    }

    private static void Add(ICollection<string> words, string word)
    {
        if (word.Length > 0)
        {
            words.Add(word);
        }
    }

    private static string NameThousands(int count) => (count % 100, count % 10) switch
    {
        (>= 11 and <= 14, _) => "тысяч",
        (_, 1) => "тысяча",
        (_, >= 2 and <= 4) => "тысячи",
        _ => "тысяч"
    };
}

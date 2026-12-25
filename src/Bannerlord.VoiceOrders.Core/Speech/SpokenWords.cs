using System;
using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class SpokenWords
{
    private const int ShortestWord = 3;
    private const int ShortestMeaningfulWord = 4;
    private const int ShortestWordWithSlips = 5;
    private const int LongestEnding = 3;
    private const double SameBeginning = 0.6;

    private static readonly char[] Separators = { ' ', ',' };

    public static IReadOnlyCollection<string> In(string text) => new HashSet<string>(
        SpokenText.Normalize(text).Split(Separators, StringSplitOptions.RemoveEmptyEntries).Where(word => word.Length >= ShortestWord));

    public static bool AreSame(string one, string other)
    {
        var longest = Math.Max(one.Length, other.Length);
        if (longest < ShortestMeaningfulWord)
        {
            return false;
        }

        var sameLetters = one.Zip(other, (left, right) => left == right).TakeWhile(isSame => isSame).Count();
        return sameLetters >= Math.Max(ShortestWord, longest * SameBeginning) || AreSameWithSlip(one, other);
    }

    public static bool DifferByOneLetter(string one, string other)
    {
        var shorter = one.Length < other.Length ? one : other;
        var longer = one.Length < other.Length ? other : one;
        if (longer.Length - shorter.Length > 1)
        {
            return false;
        }

        var same = shorter.TakeWhile((letter, index) => letter == longer[index]).Count();
        var skipped = shorter.Length == longer.Length ? 1 : 0;
        return string.CompareOrdinal(shorter, same + skipped, longer, same + 1, longer.Length) == 0;
    }

    private static bool AreSameWithSlip(string one, string other)
    {
        var shortest = Math.Min(one.Length, other.Length);
        return shortest >= ShortestWordWithSlips
               && Math.Abs(one.Length - other.Length) <= LongestEnding
               && (DifferByOneLetter(one, other) || DifferByOneLetter(one.Substring(0, shortest), other.Substring(0, shortest)));
    }
}

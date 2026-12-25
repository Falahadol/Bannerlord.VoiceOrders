using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public static class SpokenName
{
    private const string ChangingLetters = "аяоеиыуюйь";
    private const int LongestEnding = 3;

    private static readonly Regex Word = new(@"\p{L}+", RegexOptions.CultureInvariant);

    public static bool IsIn(string text, string name)
    {
        var stem = LettersOf(Word.Match(name).Value).TrimEnd(ChangingLetters.ToCharArray());
        return stem.Length > 1 && Word.Matches(text).Cast<Match>().Select(word => LettersOf(word.Value)).Any(word => word.StartsWith(stem, StringComparison.Ordinal) && word.Length <= stem.Length + LongestEnding);
    }

    private static string LettersOf(string word) => word.ToLowerInvariant().Replace('ё', 'е');
}

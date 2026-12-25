using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Speech;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public static class SaidBefore
{
    private const int RepeatedRun = 4;

    private static readonly Regex SentenceGap = new(@"(?<=[.!?…])\s+", RegexOptions.CultureInvariant);

    public static string Remove(string reply, IReadOnlyList<string> said)
    {
        var known = said.Select(line => $" {string.Join(" ", WordsOf(line))} ").ToList();
        return string.Join(" ", SentenceGap.Split(reply).Where(sentence => !IsKnown(WordsOf(sentence), known)));
    }

    private static bool IsKnown(string[] words, IReadOnlyList<string> known)
    {
        var length = Math.Min(words.Length, RepeatedRun);
        return length > 1 && Enumerable
            .Range(0, words.Length - length + 1)
            .Select(start => $" {string.Join(" ", words, start, length)} ")
            .Any(run => known.Any(line => line.Contains(run)));
    }

    private static string[] WordsOf(string text) =>
        SpokenText.Normalize(text).Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
}

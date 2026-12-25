using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Speech;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public static class ReadAloud
{
    private const int LeastWords = 3;
    private const double Similar = 0.82;
    private const double NearlyTheSame = 0.9;
    private const double LeastLead = 0.1;

    private static readonly char[] SentenceEnds = { '.', '!', '?', '…' };
    private static readonly HashSet<string> Negations = new() { "не", "нет", "ни" };

    public static TalkOption? Find(IReadOnlyList<TalkOption> visible, string phrase)
    {
        var said = WordsOf(phrase);
        if (said.Length < LeastWords)
        {
            return null;
        }

        var ranked = visible
            .Select(option => (Option: option, Score: PartsOf(option.Answer.Text).Select(part => Compare(said, part)).DefaultIfEmpty(0).Max()))
            .OrderByDescending(candidate => candidate.Score)
            .ToList();
        if (ranked.Count == 0)
        {
            return null;
        }

        var best = ranked[0];
        var isAlone = ranked.Count == 1 || best.Score - ranked[1].Score >= LeastLead;
        var isEnough = best.Score >= (Confirmation.QuestionFor(best.Option) is null ? Similar : NearlyTheSame);
        return isAlone && isEnough ? best.Option : null;
    }

    private static IEnumerable<string[]> PartsOf(string text)
    {
        var plain = PlainText.From(text);
        return plain
            .Split(SentenceEnds, StringSplitOptions.RemoveEmptyEntries)
            .Append(plain)
            .Select(WordsOf)
            .Where(words => words.Length >= LeastWords);
    }

    private static string[] WordsOf(string text) =>
        SpokenText.Normalize(text).Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);

    private static double Compare(string[] said, string[] written)
    {
        if (said.Count(Negations.Contains) != written.Count(Negations.Contains))
        {
            return 0;
        }

        var (left, right) = (string.Join(" ", said), string.Join(" ", written));
        return 1 - (double)CountEdits(left, right) / Math.Max(left.Length, right.Length);
    }

    private static int CountEdits(string left, string right)
    {
        var previous = Enumerable.Range(0, right.Length + 1).ToArray();
        for (var row = 1; row <= left.Length; row++)
        {
            var current = new int[right.Length + 1];
            current[0] = row;
            for (var column = 1; column <= right.Length; column++)
            {
                var replaced = previous[column - 1] + (left[row - 1] == right[column - 1] ? 0 : 1);
                current[column] = Math.Min(replaced, Math.Min(previous[column], current[column - 1]) + 1);
            }

            previous = current;
        }

        return previous[right.Length];
    }
}

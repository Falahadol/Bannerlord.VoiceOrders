using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public static class TalkExamples
{
    public static IReadOnlyList<string> For(IReadOnlyList<TalkOption> menu)
    {
        var known = menu.Select((option, index) => (Number: index + 1, Option: KnownOptions.Find(option.Id))).ToList();
        return known.SelectMany(line => line.Option.Fitting.Select(phrase => (Phrase: phrase, line.Number)))
            .Concat(known.SelectMany(line => line.Option.Misleading).Concat(KnownOptions.UnrelatedPhrases).Select(phrase => (Phrase: phrase, Number: 0)))
            .GroupBy(example => example.Phrase)
            .Select(same => $"«{same.Key}» — {same.First().Number}")
            .ToList();
    }
}

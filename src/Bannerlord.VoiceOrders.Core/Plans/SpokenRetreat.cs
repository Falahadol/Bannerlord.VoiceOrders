using System;
using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Plans;

internal static class SpokenRetreat
{
    private const string FallBackStem = "отступ";

    private static readonly string[] FleeWords = ["бег", "беж", "спас", "поля боя", "из боя"];

    public static void ReadAsFallBack(IReadOnlyList<GroupPlan> groups, string phrase)
    {
        var from = 0;
        for (var index = 0; index < groups.Count; index++)
        {
            from = Find(groups[index], phrase, from) ?? from;
            var to = groups.Skip(index + 1).Select(group => Find(group, phrase, from + 1)).FirstOrDefault(found => found is not null) ?? phrase.Length;
            ReadAsFallBack(groups[index].Steps, phrase.Substring(from, to - from));
        }
    }

    private static int? Find(GroupPlan group, string phrase, int from) =>
        group.To is { Length: > 0 } name && from < phrase.Length && phrase.IndexOf(name, from, StringComparison.OrdinalIgnoreCase) is >= 0 and var found ? found : null;

    private static void ReadAsFallBack(IReadOnlyList<PlanStep> steps, string heard)
    {
        if (!steps.Any(step => Mentions(step, FallBackStem)))
        {
            return;
        }

        foreach (var step in steps.Where(step => step.Order == OrderKind.Retreat && !FleeWords.Any(word => Mentions(step, word))))
        {
            step.FallBackInstead();
        }

        bool Mentions(PlanStep step, string word) =>
            (step.Said.Length > 0 ? step.Said : heard).IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
    }

}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Bannerlord.VoiceOrders.Core.Plans;

internal static class SpokenRetreat
{
    private static readonly Regex FallBackWords = new("отступ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex FleeWords = new(@"бег(?!ом\b)|беж|спас|поля боя|из боя", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static void ReadAsFallBack(IReadOnlyList<GroupPlan> groups, string phrase)
    {
        var from = 0;
        for (var index = 0; index < groups.Count; index++)
        {
            from = Find(groups[index], phrase, from) ?? from;
            var to = groups.Skip(index + 1).Select(group => Find(group, phrase, from + 1)).FirstOrDefault(found => found is not null) ?? phrase.Length;
            var start = index == 0 ? 0 : from;
            ReadAsFallBack(groups[index].Steps, phrase.Substring(start, to - start));
        }
    }

    private static int? Find(GroupPlan group, string phrase, int from) =>
        group.To is { Length: > 0 } name && from < phrase.Length && phrase.IndexOf(name, from, StringComparison.OrdinalIgnoreCase) is >= 0 and var found ? found : null;

    private static void ReadAsFallBack(IReadOnlyList<PlanStep> steps, string heard)
    {
        if (!steps.Any(step => Mentions(step, FallBackWords)))
        {
            return;
        }

        foreach (var step in steps.Where(step => step.Order == OrderKind.Retreat && !Mentions(step, FleeWords)))
        {
            step.FallBackInstead();
        }

        bool Mentions(PlanStep step, Regex words) => words.IsMatch(step.Said.Length > 0 ? step.Said : heard);
    }

}

using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class InventedMachines
{
    public static IReadOnlyList<string> Remove(VoicePlan plan, string phrase)
    {
        var removed = new List<string>();
        if (SiegeObjectWords.IsAnyNamed(SpokenText.Normalize(phrase)))
        {
            return removed;
        }

        foreach (var group in plan.Groups.Where(group => group is { Formations.Count: > 0, CrewOf: null } && group.Steps.Any(IsInvented)))
        {
            removed.AddRange(group.Steps.Where(IsInvented).Select(step => $"{group.To}: {step.Order}{(step.Object is { } machine ? $" {machine.Kind}" : "")} -> {OrderKind.FireAtWill}"));
            group.Follow(WithoutMachines(group.Steps));
        }

        return removed;
    }

    private static IReadOnlyList<PlanStep> WithoutMachines(IEnumerable<PlanStep> steps)
    {
        var kept = new List<PlanStep>();
        foreach (var step in steps)
        {
            if (!IsInvented(step))
            {
                kept.Add(step);
            }
            else if (step.WaitFor is not null || kept.LastOrDefault()?.Order != OrderKind.FireAtWill)
            {
                step.FireAtWillInstead();
                kept.Add(step);
            }
        }

        return kept;
    }

    private static bool IsInvented(PlanStep step) => step.Order == OrderKind.ShootAt && step.Object?.Kind != SiegeObjectKind.SiegeEngine;
}

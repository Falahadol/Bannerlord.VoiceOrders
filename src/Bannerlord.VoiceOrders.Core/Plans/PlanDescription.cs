using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Plans;

public static class PlanDescription
{
    public static string Describe(this VoicePlan plan) => string.Join("; ", plan.Groups.Select(Describe));

    public static string Addressee(this GroupPlan group) =>
        group.Except.Count == 0 ? Named(group) : $"{Named(group)} except {string.Join(", ", group.Except)}";

    private static string Named(GroupPlan group) =>
        group.Formations.Count == 0 ? nameof(FormationKind.All) : string.Join(", ", group.Formations);

    private static string Describe(GroupPlan group) => $"{group.Addressee()}: {string.Join(" > ", group.Steps.Select(Describe))}";

    private static string Describe(PlanStep step)
    {
        var details = string.Join(", ", Details(step));
        return details.Length == 0 ? step.Order.ToString() : $"{step.Order} ({details})";
    }

    private static IEnumerable<string> Details(PlanStep step)
    {
        if (step.Target is { } target)
        {
            yield return $"{target.Side} {target.Formation}";
        }

        if (step.Approach is { } approach)
        {
            yield return approach.ToString();
        }

        if (step.Distance is { } distance)
        {
            yield return distance.ToString();
        }

        if (step.WaitFor is { } wait)
        {
            yield return Describe(wait);
        }
    }

    private static string Describe(WaitCondition wait) =>
        wait.Event switch
        {
            WaitEvent.EnemyWithin => $"when {wait.Formation ?? FormationKind.All} enemy is within {wait.Meters} m",
            WaitEvent.Engaged => $"when {wait.Formation} is in melee",
            WaitEvent.Elapsed => $"after {wait.Seconds} s",
            _ => wait.Formation is { } formation ? $"when {formation} arrives" : "on arrival"
        };
}

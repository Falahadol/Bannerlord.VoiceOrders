using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Plans;

public static class PlanDescription
{
    public static string Describe(this VoicePlan plan) => string.Join("; ", plan.Groups.Select(Describe));

    public static string Addressee(this GroupPlan group)
    {
        var named = group.Part is { } part ? $"{part} half of {Named(group)}" : Named(group);
        return group.Except.Count == 0 ? named : $"{named} except {string.Join(", ", group.Except)}";
    }

    private static string Named(GroupPlan group) =>
        group switch
        {
            { NamesNobody: true } => $"\"{group.To}\"",
            { CrewOf: { } siegeObject } when group.Formations.Contains(FormationKind.All) => $"crew of {Describe(siegeObject)}",
            { CrewOf: { } siegeObject } => $"{string.Join(", ", group.Formations)} from the crew of {Describe(siegeObject)}",
            { Formations.Count: 0 } => nameof(FormationKind.All),
            { IsKindImplied: true } => string.Join(", ", group.Formations.Select(WithReplacement)),
            _ => string.Join(", ", group.Formations)
        };

    private static string WithReplacement(FormationKind formation) =>
        formation.AsGroup() is { } replacement && replacement != formation ? $"{formation} or {replacement}" : formation.ToString();

    private static string Describe(GroupPlan group) => $"{group.Addressee()}: {string.Join(" > ", group.Steps.Select(Describe))}";

    private static string Describe(PlanStep step)
    {
        var details = string.Join(", ", Details(step));
        return details.Length == 0 ? step.Order.ToString() : $"{step.Order} ({details})";
    }

    private static string Describe(PlanObject siegeObject)
    {
        var every = siegeObject.Every ? "every " : "";
        return siegeObject.Side is { } side ? $"{every}{side} {siegeObject.Kind}" : $"{every}{siegeObject.Kind}";
    }

    private static IEnumerable<string> Details(PlanStep step)
    {
        if (step.Target is { } target)
        {
            yield return target.Side == TargetSide.Player ? nameof(TargetSide.Player) : $"{target.Side} {target.Formation}";
        }

        if (step.Against is { } against)
        {
            yield return $"from {against}";
        }

        if (step.Object is { } siegeObject)
        {
            yield return Describe(siegeObject);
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
            WaitEvent.Attacked when wait.By is { } attacker => $"when {attacker} attacks {wait.Formation}",
            WaitEvent.Attacked => $"when {wait.Formation} is attacked",
            WaitEvent.NoArrows => $"when {wait.Formation} is out of arrows",
            WaitEvent.PlayerStopped => "when the player stops",
            WaitEvent.Elapsed => $"after {wait.Seconds} s",
            _ => wait.Formation is { } formation ? $"when {formation} arrives" : "on arrival"
        };
}

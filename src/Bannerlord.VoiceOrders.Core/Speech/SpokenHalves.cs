using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class SpokenHalves
{
    private static readonly Regex Division = new(@"\b(?:половин|одн[иа]\b|друг(?:ие|ая)\b|остальн|втор(?:ая|ую) (?:часть|половин)|раздел|подел|разбей|разбить)", RegexOptions.CultureInvariant);
    private static readonly Regex HalfWord = new(@"\bполовин", RegexOptions.CultureInvariant);
    private static readonly Regex RightWord = new(@"\bправ", RegexOptions.CultureInvariant);
    private static readonly Regex LeftWord = new(@"\bлев", RegexOptions.CultureInvariant);

    public static VoicePlan Read(VoicePlan plan, string said)
    {
        if (!Division.IsMatch(said))
        {
            return plan;
        }

        var ordered = plan.Groups.Where(CanBeHalf).ToList();
        foreach (var sameTroop in ordered.GroupBy(group => string.Join(",", group.Formations)).Select(groups => groups.ToList()))
        {
            NameHalves(sameTroop);
        }

        return plan.Groups.Any(group => group.Part is not null) ? WithoutSeparateSplit(plan) : plan;
    }

    private static bool CanBeHalf(GroupPlan group) =>
        group is { Part: null, CrewOf: null, Except.Count: 0, IsForEveryone: false } && group.Steps.Any(step => step.Order != OrderKind.Split);

    private static void NameHalves(IReadOnlyList<GroupPlan> groups)
    {
        if (groups.Count == 2)
        {
            var first = SideOf(groups[0]) ?? Opposite(SideOf(groups[1])) ?? Half.Left;
            groups[0].NameHalf(first);
            groups[1].NameHalf(first == Half.Left ? Half.Right : Half.Left);
        }
        else if (groups.Count == 1 && HalfWord.IsMatch(Name(groups[0])))
        {
            groups[0].NameHalf(SideOf(groups[0]) ?? Half.Left);
        }
    }

    private static Half? SideOf(GroupPlan group) =>
        Name(group) switch
        {
            var name when RightWord.IsMatch(name) => Half.Right,
            var name when LeftWord.IsMatch(name) => Half.Left,
            _ => group.Steps.Select(step => step is { Order: OrderKind.MoveTo, Target.Side: TargetSide.Enemy } ? step.Approach : null).FirstOrDefault(side => side is Approach.Left or Approach.Right) switch
            {
                Approach.Left => Half.Left,
                Approach.Right => Half.Right,
                _ => null
            }
        };

    private static Half? Opposite(Half? half) =>
        half switch
        {
            Half.Left => Half.Right,
            Half.Right => Half.Left,
            _ => null
        };

    private static string Name(GroupPlan group) => SpokenText.Normalize(group.To ?? "");

    private static VoicePlan WithoutSeparateSplit(VoicePlan plan)
    {
        foreach (var group in plan.Groups)
        {
            group.Follow(group.Steps.Where(step => step.Order != OrderKind.Split).ToList());
        }

        return VoicePlan.Of(plan.Groups.Where(group => group.Steps.Count > 0).ToList());
    }
}

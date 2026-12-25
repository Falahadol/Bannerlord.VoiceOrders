using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class SpokenTactics
{
    private static readonly Regex Pincers = new(@"\bкле(?:щ|шн)|\b(?:с|со) (?:двух|обеих|обоих) (?:сторон|боков|флангов)", RegexOptions.CultureInvariant);
    private static readonly Regex OnCommand = new(@"\bпо мо(?:ей|ему) (?:команде|знаку|сигналу|приказу)", RegexOptions.CultureInvariant);
    private static readonly Regex VolleyOnCommand = new(@"\b(?:залп\w*|пли),? по мо(?:ей|ему) (?:команде|знаку|сигналу|приказу)|\b(?:при)?готов\w* (?:дать |к )?залп", RegexOptions.CultureInvariant);
    private static readonly Regex OneVolley = new(@"\bзалп(?:ом)?\b", RegexOptions.CultureInvariant);
    private static readonly Regex ManyVolleys = new(@"\bзалпами\b", RegexOptions.CultureInvariant);
    private static readonly Regex FireBeforeVolley = new(@"\bогонь\b|\bстреля", RegexOptions.CultureInvariant);
    private static readonly Regex ToMe = new(@"\bко мне\b", RegexOptions.CultureInvariant);
    private static readonly Regex Story = new(@"^(?:а |но |ну )?(?:в прошлый раз|в прошлом бою|в тот раз|вчера|помнишь|помню)\b", RegexOptions.CultureInvariant);
    private static readonly Regex WithoutStopping = new(@"\bне (?:останавлива|задержива|ввязыва|вступа)\w*|\b(?:скач|скак|беж|бег|нес|мч|идит|ид)\w* дальше", RegexOptions.CultureInvariant);
    private static readonly Regex AttackAfterwards = new(@"\b(?:насквозь|сквозь|через|пробе|проби|прорв|прорыв|пройд|проход)\w*.*\b(?:атак|ата[кч]|бей|бить|руб|добей|добив|удар|напад|напас|вруб|снова|еще раз)\w*", RegexOptions.CultureInvariant | RegexOptions.Singleline);
    private static readonly Regex UpToTheEnemy = new(@"\b(?:пробе|проби|прорв|пройд)\w* к(?:о)?\b", RegexOptions.CultureInvariant);
    private static readonly Regex TheSameWayBack = new(@"\bобратно\b|\bтем же путем\b", RegexOptions.CultureInvariant);
    private static readonly Regex FromTheRight = new("справа.*слева", RegexOptions.CultureInvariant | RegexOptions.Singleline);

    private static readonly Regex RetreatBehindOwnTroopOnApproach = new(@"\b(?:отойд|отход|отступ)\w* (?:за|к) \w+,? (?:если|когда|как только) .*(?:метр|шаг)\w*$", RegexOptions.CultureInvariant);

    public static VoicePlan Read(VoicePlan plan, string phrase)
    {
        var said = SpokenText.Normalize(phrase);
        if (Story.IsMatch(said))
        {
            return VoicePlan.Of(Array.Empty<GroupPlan>());
        }

        if (plan.Groups.Any(IsToldToProtectItself))
        {
            plan = VoicePlan.Of(plan.Groups.Select(group => IsToldToProtectItself(group) ? GroupPlan.Of([FormationKind.All], group.Steps[0]) : group).ToList());
        }

        if (VolleyOnCommand.IsMatch(said))
        {
            foreach (var group in plan.Groups)
            {
                group.Follow(AimingInsteadOfFire(group.Steps));
            }
        }
        else if (OnCommand.IsMatch(said))
        {
            foreach (var group in plan.Groups)
            {
                group.Follow(WithoutUnaskedFire(group.Steps));
            }
        }

        ShootInVolleys(plan.Groups.SelectMany(group => group.Steps).ToList(), said);
        if (RetreatBehindOwnTroopOnApproach.IsMatch(said) && plan.Groups.LastOrDefault() is { } retreating)
        {
            retreating.Follow(WithOneRetreat(retreating.Steps));
        }

        foreach (var group in plan.Groups)
        {
            group.Follow(AfterBreakingThrough(group.Steps, said));
            AttackWhomTheyGoRound(group.Steps);
        }

        ReturnToThePlayer(plan.Groups.SelectMany(group => group.Steps).ToList(), said);
        RescueInsteadOfAttackingTheSameKind(plan.Groups);
        CoverTheRetreat(plan.Groups);
        AttackWhereThePlayerStops(plan.Groups);
        plan = SpokenHalves.Read(plan, said);
        return Pincers.IsMatch(said) && plan.Groups.All(group => group.Part is null) ? InPincers(plan, FromTheRight.IsMatch(said)) : plan;
    }

    private static bool IsToldToProtectItself(GroupPlan group) =>
        group is { Formations.Count: 1, Steps.Count: 1 } && group.Steps[0] is { Order: OrderKind.Protect, Target: { Side: TargetSide.Own } ward } && ward.Formation == group.Formations[0];

    private static IReadOnlyList<PlanStep> WithOneRetreat(IReadOnlyList<PlanStep> steps)
    {
        if (steps.Count < 2
            || steps[steps.Count - 1] is not { Order: OrderKind.FallBack, WaitFor: { Event: WaitEvent.EnemyWithin } wait }
            || steps[steps.Count - 2] is not { Order: OrderKind.MoveTo, WaitFor: null } behind)
        {
            return steps;
        }

        behind.WaitForThe(wait);
        return steps.Take(steps.Count - 1).ToList();
    }

    private static void ShootInVolleys(IReadOnlyList<PlanStep> steps, string said)
    {
        if (ManyVolleys.IsMatch(said))
        {
            foreach (var step in steps.Where(step => step.Order == OrderKind.Volley))
            {
                step.ShootInstead(OrderKind.FireInVolleys);
            }
        }
        else if (OneVolley.IsMatch(said) && !steps.Any(step => step.Order.IsAboutVolleys()) && steps.LastOrDefault(step => step.Order == OrderKind.FireAtWill) is { } shot)
        {
            shot.ShootInstead(OrderKind.Volley);
        }

        foreach (var (early, volley) in steps.Zip(steps.Skip(1), (early, volley) => (early, volley)))
        {
            if (early is { Order: OrderKind.FireAtWill, WaitFor: null } && volley is { Order: OrderKind.Volley, WaitFor: not null } && !FireBeforeVolley.IsMatch(said))
            {
                early.ShootInstead(OrderKind.HoldFire);
            }
        }
    }

    private static void ReturnToThePlayer(IReadOnlyList<PlanStep> steps, string said)
    {
        if (ToMe.IsMatch(said) && steps.All(step => step.Order != OrderKind.FollowMe))
        {
            steps.LastOrDefault(step => step is { Order: OrderKind.MoveTo, Target: { Side: TargetSide.Player } or { Side: TargetSide.Own, Formation: FormationKind.All } })?.FollowMeInstead();
        }
    }

    private static void AttackWhomTheyGoRound(IReadOnlyList<PlanStep> steps)
    {
        foreach (var (way, attack) in steps.Zip(steps.Skip(1), (way, attack) => (way, attack)))
        {
            if (way is { Order: OrderKind.MoveTo, Approach: Approach.Left or Approach.Right or Approach.Rear, Target: { Side: TargetSide.Enemy, Formation: not FormationKind.All } enemy } && attack is { Order: OrderKind.Charge or OrderKind.Melee, Target: null })
            {
                attack.GoAgainst(enemy.Formation);
            }
        }
    }

    private static IReadOnlyList<PlanStep> AfterBreakingThrough(IReadOnlyList<PlanStep> steps, string said)
    {
        if (steps.Count < 2 || steps[steps.Count - 2] is not { Approach: Approach.Through, Target: { Side: TargetSide.Enemy } enemy } || steps[steps.Count - 1] is not { WaitFor: null } last)
        {
            return steps;
        }

        return last.Order switch
        {
            OrderKind.Charge when UpToTheEnemy.IsMatch(said) => steps.Take(steps.Count - 2).Append(PlanStep.ChargeAt(enemy.Formation)).ToList(),
            OrderKind.Charge when WithoutStopping.IsMatch(said) || !AttackAfterwards.IsMatch(said) => steps.Take(steps.Count - 1).ToList(),
            OrderKind.LookAtDirection when AttackAfterwards.IsMatch(said) => steps.Take(steps.Count - 1).Append(PlanStep.ChargeAt(FormationKind.All)).ToList(),
            OrderKind.FallBack when TheSameWayBack.IsMatch(said) => steps.Take(steps.Count - 1).Append(PlanStep.Around(enemy.Formation, Approach.Through)).ToList(),
            _ => steps
        };
    }

    private static void RescueInsteadOfAttackingTheSameKind(IReadOnlyList<GroupPlan> groups)
    {
        foreach (var step in groups.SelectMany(group => group.Steps))
        {
            if (step is { Order: OrderKind.Charge, Target: { Side: TargetSide.Enemy } target, WaitFor: { Event: WaitEvent.Attacked, By: null } wait } && target.Formation == wait.Formation)
            {
                step.ForgetTarget();
            }
        }
    }

    private static VoicePlan InPincers(VoicePlan plan, bool startsFromTheRight)
    {
        var attacking = plan.Groups.Where(IsPlainAttack).ToList();
        var together = attacking.Where(group => group.Formations.Count > 1).ToList();
        var pincers = together.Count == 1 ? together : attacking;
        var attackers = Attackers(pincers);
        var closing = attackers.Count == 1 ? HalvesFromBothFlanks(attackers[0]) : FromBothFlanks(attackers, startsFromTheRight);
        return attackers.Count > 0 ? VoicePlan.Of(plan.Groups.Except(pincers).Concat(closing).ToList()) : plan;
    }

    private static IReadOnlyList<GroupPlan> HalvesFromBothFlanks((FormationKind Formation, FormationKind Enemy) attacker) =>
    [
        GroupPlan.OfHalf([attacker.Formation], Half.Left, PlanStep.Around(attacker.Enemy, Approach.Left), PlanStep.ChargeAt(attacker.Enemy)),
        GroupPlan.OfHalf([attacker.Formation], Half.Right, PlanStep.Around(attacker.Enemy, Approach.Right), PlanStep.ChargeAt(attacker.Enemy))
    ];

    private static void AttackWhereThePlayerStops(IReadOnlyList<GroupPlan> groups)
    {
        foreach (var steps in groups.Select(group => group.Steps))
        {
            foreach (var (followed, next) in steps.Zip(steps.Skip(1), (followed, next) => (followed, next)))
            {
                if (followed.Order == OrderKind.FollowMe && next.WaitFor is { Event: WaitEvent.Arrived })
                {
                    next.WaitForPlayerToStop();
                }
            }
        }
    }

    private static void CoverTheRetreat(IReadOnlyList<GroupPlan> groups)
    {
        foreach (var (first, second) in groups.Zip(groups.Skip(1), (first, second) => (first, second)))
        {
            if (first is { Formations.Count: 1, Steps.Count: 1 } && first.Steps[0] is { Order: OrderKind.FallBack, WaitFor: null }
                && second.Steps.Count == 2 && second.Steps[0] is { Order: OrderKind.StandYourGround } or { Order: OrderKind.Protect, Target: { Side: TargetSide.Own, Formation: FormationKind.All } } && second.Steps[1] is { Order: OrderKind.FallBack, WaitFor: null } retreat)
            {
                second.Steps[0].StandInstead();
                retreat.WaitForArrivalOf(first.Formations[0]);
            }
        }
    }

    private static IReadOnlyList<PlanStep> AimingInsteadOfFire(IReadOnlyList<PlanStep> steps)
    {
        var fire = steps.Where(step => step is { WaitFor: null, Order: OrderKind.HoldFire or OrderKind.FireAtWill or OrderKind.TakeAim or OrderKind.Volley or OrderKind.FireInVolleys }).ToList();
        if (fire.Count == 0)
        {
            return steps;
        }

        fire[0].TakeAimInstead(fire.Select(step => step.Target).LastOrDefault(target => target is not null));
        return steps.Except(fire.Skip(1)).ToList();
    }

    private static IReadOnlyList<PlanStep> WithoutUnaskedFire(IReadOnlyList<PlanStep> steps) =>
        steps.Where((step, index) => index == 0 || step is not { Order: OrderKind.FireAtWill, WaitFor: null } || steps[index - 1].Order != OrderKind.HoldFire).ToList();

    private static IReadOnlyList<(FormationKind Formation, FormationKind Enemy)> Attackers(IEnumerable<GroupPlan> groups) =>
        groups.SelectMany(group => group.Formations.Select(formation => (formation, group.Steps.Select(step => step.Target?.Formation).LastOrDefault(kind => kind is not null) ?? FormationKind.All))).ToList();

    private static bool IsPlainAttack(GroupPlan group) =>
        group is { CrewOf: null, Except.Count: 0, IsForEveryone: false, Steps.Count: > 0 } && group.Steps.All(IsPlainAttack);

    private static bool IsPlainAttack(PlanStep step) =>
        step is { WaitFor: null, Target: null or { Side: TargetSide.Enemy }, Order: OrderKind.Charge or OrderKind.Surround or OrderKind.MoveTo };

    private static IReadOnlyList<GroupPlan> FromBothFlanks(IReadOnlyList<(FormationKind Formation, FormationKind Enemy)> attackers, bool startsFromTheRight) =>
        attackers.Select((attacker, index) =>
        {
            var side = index % 2 == 0 != startsFromTheRight ? Approach.Left : Approach.Right;
            return GroupPlan.Of([attacker.Formation], PlanStep.Around(attacker.Enemy, side), PlanStep.ChargeAt(attacker.Enemy));
        }).ToList();
}

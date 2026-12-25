using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class SiegeOrder
{
    private SiegeOrder(OrderKind order, IEnumerable<(ISiegeObject Object, ITroop Troop)> assignments)
    {
        Order = order;
        Assignments = Group(assignments);
    }

    public string? Refusal { get; private set; }

    public bool IsAlreadyDone { get; private set; }

    public OrderKind Order { get; }

    public IReadOnlyList<(ISiegeObject Object, IReadOnlyList<ITroop> Troops)> Assignments { get; }

    public IReadOnlyList<(ISiegeObject Object, IReadOnlyList<ITroop> Troops)> Additional { get; private set; } = [];

    public IReadOnlyList<ISiegeObject> Targets { get; private set; } = [];

    public IReadOnlyList<ISiegeObject> Rest { get; private set; } = [];

    public static bool IsGuard(ISiege? siege, PlanStep step) =>
        step.Order == OrderKind.Guard
        || (step.Order == OrderKind.Man && (step.Object?.Kind == SiegeObjectKind.Gate || (step.Object?.Kind == SiegeObjectKind.Ladder && siege is { IsDefense: true })));

    public static SiegeOrder For(ISiege? siege, PlanStep step, IReadOnlyList<ITroop> troops, ISiegeObject? pointedAt)
    {
        if (siege is null)
        {
            return Refused("this is not a siege");
        }

        var order = IsGuard(siege, step) ? OrderKind.Guard : step.Order;
        if (KindOf(order, step) is not { } kind)
        {
            return Refused("it is not clear which object is meant");
        }

        if (order == OrderKind.ShootAt && kind is SiegeObjectKind.Ladder or SiegeObjectKind.Gate or SiegeObjectKind.Stones)
        {
            return Refused($"{kind} is not a target for siege engines");
        }

        if (order == OrderKind.Destroy && kind is SiegeObjectKind.Ladder or SiegeObjectKind.Stones)
        {
            return Refused($"{kind} cannot be destroyed");
        }

        var isAnythingLeft = order == OrderKind.Leave && kind == SiegeObjectKind.SiegeEngine;
        var ofKind = isAnythingLeft ? siege.Objects : siege.Objects.OfKind(kind);
        if (ofKind.Count == 0)
        {
            return Refused($"there is no {kind}");
        }

        var isForTheEnemy = order is OrderKind.Destroy or OrderKind.ShootAt;
        var suitable = order == OrderKind.Guard ? ofKind : ofKind.Where(siegeObject => siegeObject.IsOurs != isForTheEnemy).ToList();
        if (suitable.Count == 0)
        {
            return Refused(isForTheEnemy ? $"only we have {kind}" : $"only the enemy has {kind}");
        }

        var isEvery = step.Object is { Every: true };
        var name = kind.ToString();
        if (step.Object?.Side is { } side)
        {
            if (siege.EnemyDirection is not { } enemyDirection)
            {
                return Refused("it is not clear where the left and the right are");
            }

            name = $"{side} {kind}";
            suitable = suitable.OnSide(side, enemyDirection);
            if (suitable.Count == 0)
            {
                return Refused($"there is no {name}");
            }
        }

        return order == OrderKind.Leave
            ? CallOff(suitable, troops, name)
            : Assign(order, isEvery ? suitable : Narrow(order, suitable, pointedAt, siege.ClosedInnerGate), troops, name, isEvery);
    }

    public static SiegeOrder ForGuns(ISiege? siege, PlanStep step, GroupPlan group, IReadOnlyList<ITroop> troops, ISiegeObject? pointedAt)
    {
        if (siege is null)
        {
            return Refused("this is not a siege");
        }

        if (step.Object is null)
        {
            return new SiegeOrder(OrderKind.ShootAt, []);
        }

        return Gunnery.IsGunManned(siege, group.IsForEveryone ? [.. troops, .. siege.Helpers] : troops)
            ? For(siege, step, troops, pointedAt)
            : Refused("nobody is at a siege engine");
    }

    public static IReadOnlyList<ITroop> CrewOf(ISiege? siege, PlanObject siegeObject, IReadOnlyList<ITroop> troops)
    {
        var ours = siege is null ? [] : siege.Objects.OfKind(siegeObject.Kind).Where(machine => machine.IsOurs).ToList();
        if (siegeObject.Side is { } side)
        {
            ours = siege?.EnemyDirection is { } enemyDirection && ours.Count > 0 ? ours.OnSide(side, enemyDirection).ToList() : [];
        }

        return troops.Where(troop => ours.Any(machine => machine.IsMannedBy(troop))).ToList();
    }

    private static IReadOnlyList<ISiegeObject> Narrow(OrderKind order, IReadOnlyList<ISiegeObject> suitable, ISiegeObject? pointedAt, ISiegeObject? closedInnerGate)
    {
        var pointed = suitable.Where(siegeObject => siegeObject == pointedAt).ToList();
        return order == OrderKind.Destroy && suitable.Contains(closedInnerGate!) && !pointed.Any(gate => IsReadyFor(order, gate))
            ? [closedInnerGate!]
            : pointed.Count > 0 ? pointed : suitable;
    }

    private static SiegeObjectKind? KindOf(OrderKind order, PlanStep step) =>
        order switch
        {
            OrderKind.CloseGate or OrderKind.OpenGate => SiegeObjectKind.Gate,
            OrderKind.Leave => step.Object?.Kind ?? SiegeObjectKind.SiegeEngine,
            _ => step.Object?.Kind
        };

    private static SiegeOrder Assign(OrderKind order, IReadOnlyList<ISiegeObject> suitable, IReadOnlyList<ITroop> troops, string name, bool isEvery)
    {
        var ready = suitable.Where(siegeObject => IsReadyFor(order, siegeObject)).ToList();
        if (ready.Count == 0)
        {
            var isGateBeingSwitched = order is OrderKind.CloseGate or OrderKind.OpenGate && suitable.Any(gate => troops.Any(gate.IsMannedBy));
            return isGateBeingSwitched
                ? CallOff(suitable, troops, name)
                : Refused($"{name} is {Describe(suitable.NearestTo(troops.Center()).State)}", suitable.All(siegeObject => SiegeWork.IsDoneAt(order, siegeObject)));
        }

        switch (order)
        {
            case OrderKind.ShootAt:
                return new SiegeOrder(order, []) { Targets = isEvery ? ready : [ready.NearestTo(troops.Center())] };
            case OrderKind.Guard:
                var guarded = ready.NearestTo(troops.Center());
                return new SiegeOrder(order, troops.Select(troop => (guarded, troop)));
            case OrderKind.Man or OrderKind.Destroy when isEvery:
                var distribution = new Distribution(ready, troops);
                return order == OrderKind.Man
                    ? new SiegeOrder(order, distribution.First) { Additional = Group(distribution.Additional) }
                    : new SiegeOrder(order, distribution.First) { Rest = distribution.Rest };
            case OrderKind.Destroy:
                return new SiegeOrder(order, troops.Select(troop => (ready.NearestTo(troop.Position), troop)));
            case OrderKind.Man:
                return new SiegeOrder(order, troops.Select(troop => (WorkplaceOf(troop, ready), troop)));
            default:
                var gate = ready.NearestTo(troops.Center());
                return new SiegeOrder(order, troops.Select(troop => (gate, troop)));
        }
    }

    private static SiegeOrder CallOff(IReadOnlyList<ISiegeObject> objects, IReadOnlyList<ITroop> troops, string name)
    {
        var manned =
            (from siegeObject in objects
             from troop in troops
             where siegeObject.IsMannedBy(troop)
             select (siegeObject, troop)).ToList();
        return manned.Count == 0 ? Refused($"nobody is at {name}") : new SiegeOrder(OrderKind.Leave, manned);
    }

    private static ISiegeObject WorkplaceOf(ITroop troop, IReadOnlyList<ISiegeObject> ready)
    {
        var current = ready.Where(siegeObject => siegeObject.IsAssignedTo(troop)).ToList();
        return (current.Count > 0 ? current : ready).NearestTo(troop.Position);
    }

    private static bool IsReadyFor(OrderKind order, ISiegeObject siegeObject) =>
        order switch
        {
            OrderKind.CloseGate => siegeObject.State == SiegeObjectState.Open,
            OrderKind.OpenGate => siegeObject.State == SiegeObjectState.Closed,
            OrderKind.Destroy => siegeObject.State is SiegeObjectState.Ready or SiegeObjectState.Closed or SiegeObjectState.Climbable or SiegeObjectState.Finished,
            OrderKind.Guard => siegeObject.Kind == SiegeObjectKind.Gate || siegeObject.State != SiegeObjectState.Destroyed,
            OrderKind.ShootAt => siegeObject.State == SiegeObjectState.Ready,
            _ => siegeObject.State is SiegeObjectState.Ready or SiegeObjectState.Climbable
        };

    private static string Describe(SiegeObjectState state) =>
        state switch
        {
            SiegeObjectState.Empty => "used up",
            SiegeObjectState.Finished => "no longer needed",
            _ => state.ToString().ToLowerInvariant()
        };

    private static SiegeOrder Refused(string reason, bool isAlreadyDone = false) => new(default, []) { Refusal = reason, IsAlreadyDone = isAlreadyDone };

    private static IReadOnlyList<(ISiegeObject Object, IReadOnlyList<ITroop> Troops)> Group(IEnumerable<(ISiegeObject Object, ITroop Troop)> assignments) =>
        assignments
            .GroupBy(assignment => assignment.Object, assignment => assignment.Troop)
            .Select(group => (group.Key, (IReadOnlyList<ITroop>)group.ToList()))
            .ToList();
}

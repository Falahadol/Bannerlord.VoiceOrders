using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class SiegeWork
{
    private const float PatienceWithoutStrikes = 10;
    private const float NoticeableMove = 2;
    private const float FarBehindTheNearest = 10;

    private readonly Dictionary<ITroop, Quiet> _quiet = new();

    public SiegeWork(OrderKind order, ISiegeObject siegeObject, IReadOnlyList<ITroop> troops, bool endsWithCharge = false, IReadOnlyList<ITroop>? shooters = null)
    {
        Order = order;
        Object = siegeObject;
        Troops = troops;
        EndsWithCharge = endsWithCharge;
        Shooters = shooters ?? Array.Empty<ITroop>();
    }

    public OrderKind Order { get; }

    public ISiegeObject Object { get; }

    public IReadOnlyList<ITroop> Troops { get; }

    public bool EndsWithCharge { get; }

    public IReadOnlyList<ITroop> Shooters { get; }

    public bool IsDone => IsDoneAt(Order, Object);

    public bool IsBreakingTheGate => Order == OrderKind.Destroy && Object.Kind == SiegeObjectKind.Gate;

    public string? Failure
    {
        get
        {
            if (IsDone)
            {
                return null;
            }

            if (Object.State == SiegeObjectState.Destroyed)
            {
                return $"{Object.Kind} is destroyed";
            }

            return Order == OrderKind.Destroy || Troops.Any(Object.IsMannedBy) ? null : $"nobody is at {Object.Kind} any more";
        }
    }

    public IReadOnlyList<ITroop> FindIdle(IReadOnlyList<ITroop> troops, float now)
    {
        var reach = troops.Min(DistanceToTheObject) + FarBehindTheNearest;
        var idle = troops.Where(troop => IsIdle(troop, DistanceToTheObject(troop) <= reach, now)).ToList();
        idle.ForEach(troop => _quiet.Remove(troop));
        return idle;
    }

    public static bool HasAnEnd(OrderKind order, SiegeObjectKind kind) =>
        order is OrderKind.Destroy or OrderKind.CloseGate or OrderKind.OpenGate
        || (order == OrderKind.Man && kind is SiegeObjectKind.Ram or SiegeObjectKind.SiegeTower or SiegeObjectKind.Ladder);

    public static bool IsDoneAt(OrderKind order, ISiegeObject siegeObject) =>
        (order, siegeObject.State) switch
        {
            (OrderKind.Man, SiegeObjectState.Climbable or SiegeObjectState.Finished) => true,
            (OrderKind.Destroy, SiegeObjectState.Destroyed or SiegeObjectState.Open) => true,
            (OrderKind.CloseGate, SiegeObjectState.Closed) => true,
            (OrderKind.OpenGate, SiegeObjectState.Open) => true,
            _ => false
        };

    private float DistanceToTheObject(ITroop troop) => troop.Position.DistanceTo(Object.Position);

    private bool IsIdle(ITroop troop, bool mayBeStriking, float now)
    {
        if (_quiet.TryGetValue(troop, out var quiet)
            && troop.Position.DistanceTo(quiet.Place) < NoticeableMove
            && !(mayBeStriking && Object.Strength < quiet.Strength))
        {
            return now - quiet.Since >= PatienceWithoutStrikes;
        }

        _quiet[troop] = new Quiet(now, Object.Strength, troop.Position);
        return false;
    }

    private sealed class Quiet
    {
        public Quiet(float since, float strength, FieldVector place)
        {
            Since = since;
            Strength = strength;
            Place = place;
        }

        public float Since { get; }

        public float Strength { get; }

        public FieldVector Place { get; }
    }
}

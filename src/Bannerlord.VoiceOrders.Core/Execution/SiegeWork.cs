using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class SiegeWork
{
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
}

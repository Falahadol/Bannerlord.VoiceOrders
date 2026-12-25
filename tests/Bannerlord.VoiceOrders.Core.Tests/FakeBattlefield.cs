using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Tests;

internal sealed class FakeBattlefield : IBattlefield
{
    public List<FakeTroop> Own { get; } = new();

    public List<FakeTroop> Enemies { get; } = new();

    public List<IssuedOrder> Orders { get; } = new();

    public float HalfSize { get; set; } = 1000;

    public List<FakeTroop> OutOfCommand { get; } = new();

    public ISiege? Siege { get; set; }

    public FieldVector? PlayerPosition { get; set; }

    public FieldVector PlayerLooks { get; set; } = new(0, 1);

    public Viewpoint? PlayerViewpoint => PlayerPosition is { } position ? new Viewpoint(position, PlayerLooks) : null;

    public IReadOnlyList<ITroop> CommandedTroops => Own.Except(OutOfCommand).ToList();

    public IReadOnlyList<ITroop> FriendlyTroops => Own;

    public IReadOnlyList<ITroop> EnemyTroops => Enemies;

    public FieldVector KeepInside(FieldVector position) =>
        new(System.Math.Max(-HalfSize, System.Math.Min(HalfSize, position.X)), System.Math.Max(-HalfSize, System.Math.Min(HalfSize, position.Y)));

    public void Move(IReadOnlyList<ITroop> troops, GroundPoint destination)
    {
        SetOut(troops, destination.Position);
        Record(new IssuedOrder(OrderKind.Move, troops) { Call = nameof(Move), Point = destination.Position });
    }

    public void FormUp(IReadOnlyList<ITroop> troopsFromLeftToRight, FieldVector frontCenter, FieldVector facing, bool isCorrection)
    {
        SetOut(troopsFromLeftToRight, frontCenter);
        Record(new IssuedOrder(OrderKind.MoveTo, troopsFromLeftToRight) { Call = nameof(FormUp), Point = frontCenter, Facing = facing, IsCorrection = isCorrection });
    }

    public void RideThrough(IReadOnlyList<ITroop> troopsFromLeftToRight, FieldVector frontCenter, FieldVector facing)
    {
        SetOut(troopsFromLeftToRight, frontCenter);
        Record(new IssuedOrder(OrderKind.MoveTo, troopsFromLeftToRight) { Call = nameof(RideThrough), Point = frontCenter, Facing = facing, IsCorrection = true });
    }

    public void LookAt(IReadOnlyList<ITroop> troops, GroundPoint point) =>
        Record(new IssuedOrder(OrderKind.LookAtDirection, troops) { Call = nameof(LookAt), Point = point.Position });

    public void Engage(IReadOnlyList<ITroop> troops, OrderKind order, ITroop target) =>
        Record(new IssuedOrder(order, troops) { Call = nameof(Engage), Target = target });

    public void Issue(IReadOnlyList<ITroop> troops, OrderKind order) => Record(new IssuedOrder(order, troops) { Call = nameof(Issue) });

    public bool HasFreeGroups { get; set; } = true;

    public ITroop? SeparateRightHalf(ITroop troop)
    {
        var whole = (FakeTroop)troop;
        if (!HasFreeGroups || whole.UnitCount < 2)
        {
            return null;
        }

        var half = new FakeTroop(whole.Kind, whole.Position.X, whole.Position.Y)
        {
            Number = Own.Max(other => other.Number) + 1,
            UnitCount = whole.UnitCount / 2,
            Width = whole.Width / 2,
            Facing = whole.Facing,
            MissileRange = whole.MissileRange
        };
        var toTheRight = whole.Facing.Right * (whole.Width / 4);
        half.Position += toTheRight;
        whole.Position -= toTheRight;
        whole.UnitCount -= half.UnitCount;
        whole.Width /= 2;
        Own.Add(half);
        return half;
    }

    public void Unite(ITroop troop, IReadOnlyList<ITroop> others)
    {
        foreach (var other in others.Cast<FakeTroop>())
        {
            ((FakeTroop)troop).UnitCount += other.UnitCount;
            other.UnitCount = 0;
        }
    }

    private static void SetOut(IEnumerable<ITroop> troops, FieldVector goal)
    {
        foreach (var troop in troops.Cast<FakeTroop>())
        {
            troop.SetOut(goal);
        }
    }

    private void Record(IssuedOrder order) => Orders.Add(order);
}

internal sealed class IssuedOrder
{
    public IssuedOrder(OrderKind order, IEnumerable<ITroop> troops)
    {
        Order = order;
        Troops = troops.ToList();
    }

    public OrderKind Order { get; }

    public IReadOnlyList<ITroop> Troops { get; }

    public string Call { get; set; } = "";

    public FieldVector Point { get; set; }

    public FieldVector Facing { get; set; }

    public bool IsCorrection { get; set; }

    public ITroop? Target { get; set; }

    public ISiegeObject? Object { get; set; }
}

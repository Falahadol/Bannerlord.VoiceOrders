using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Tests;

internal sealed class FakeSiege : ISiege
{
    private ISiegeObject? _innerGate;
    private readonly FakeBattlefield _field;

    public FakeSiege(FakeBattlefield field) => _field = field;

    public bool IsDefense { get; set; }

    public FieldVector? EnemyDirection { get; set; } = FakeTroop.North;

    public List<FakeSiegeObject> All { get; } = new();

    public IReadOnlyList<ISiegeObject> Objects => All;

    public FakeSiegeObject Add(SiegeObjectKind kind, float x = 0, float y = 100, bool isOurs = true)
    {
        var added = new FakeSiegeObject(kind, x, y) { IsOurs = isOurs };
        All.Add(added);
        return added;
    }

    public IReadOnlyList<ITroop> Helpers => _field.Own.Where(troop => troop.UnitCount > 0).ToList();

    public ISiegeObject? ClosedInnerGate
    {
        get => _innerGate is { State: SiegeObjectState.Closed } ? _innerGate : null;
        set => _innerGate = value;
    }

    public List<ITroop> Inside { get; } = new();

    public bool IsInside(ITroop troop) => Inside.Contains(troop);

    public void Reserve(ISiegeObject siegeObject) => ((FakeSiegeObject)siegeObject).IsReserved = true;

    public void Release(ISiegeObject siegeObject) => ((FakeSiegeObject)siegeObject).IsReserved = false;

    public void Reinforce(ITroop troop, ISiegeObject siegeObject)
    {
        Record(OrderKind.Man, nameof(Reinforce), new[] { troop }, siegeObject);
        ((FakeSiegeObject)siegeObject).SentByTheGame.Add(troop);
    }

    public void Relieve(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject)
    {
        Record(OrderKind.Leave, nameof(Relieve), troops, siegeObject);
        ((FakeSiegeObject)siegeObject).Users.RemoveAll(troops.Contains);
        ((FakeSiegeObject)siegeObject).SentByTheGame.RemoveAll(troops.Contains);
    }

    public void Man(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject)
    {
        Record(OrderKind.Man, nameof(Man), troops, siegeObject);
        ((FakeSiegeObject)siegeObject).Users.AddRange(troops);
    }

    public void Leave(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject)
    {
        Record(OrderKind.Leave, nameof(Leave), troops, siegeObject);
        ((FakeSiegeObject)siegeObject).Users.RemoveAll(troops.Contains);
        ((FakeSiegeObject)siegeObject).SentByTheGame.RemoveAll(troops.Contains);
    }

    public void Destroy(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject) => Record(OrderKind.Destroy, nameof(Destroy), troops, siegeObject);

    public void DestroyAnew(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject) => Record(OrderKind.Destroy, nameof(DestroyAnew), troops, siegeObject);

    public void SwitchGate(IReadOnlyList<ITroop> troops, ISiegeObject gate)
    {
        Record(gate.State == SiegeObjectState.Open ? OrderKind.CloseGate : OrderKind.OpenGate, nameof(SwitchGate), troops, gate);
        ((FakeSiegeObject)gate).Users.AddRange(troops);
    }

    public Dictionary<ISiegeObject, IReadOnlyCollection<ISiegeObject>> Reaching { get; } = new();

    public HashSet<ISiegeObject> Marked { get; } = new();

    public int Checks { get; private set; }

    public IReadOnlyCollection<ISiegeObject> GunsReaching(ISiegeObject target)
    {
        Checks++;
        return Reaching.TryGetValue(target, out var guns) ? guns : new List<ISiegeObject>();
    }

    public void Mark(ISiegeObject target) => Marked.Add(target);

    public void Unmark(ISiegeObject target) => Marked.Remove(target);

    private void Record(OrderKind order, string call, IReadOnlyList<ITroop> troops, ISiegeObject siegeObject) =>
        _field.Orders.Add(new IssuedOrder(order, troops) { Call = call, Object = siegeObject });
}

internal sealed class FakeSiegeObject : ISiegeObject
{
    public FakeSiegeObject(SiegeObjectKind kind, float x, float y)
    {
        Kind = kind;
        Position = new FieldVector(x, y);
        GuardPoint = new GroundPoint(Position + new FieldVector(0, -5), 7);
    }

    public SiegeObjectKind Kind { get; }

    public bool IsOurs { get; set; }

    public FieldVector Position { get; }

    public GroundPoint GuardPoint { get; }

    public SiegeObjectState State { get; set; }

    public float Strength { get; set; } = 1000;

    public int CrewSize { get; set; }

    public int Places { get; set; }

    public bool IsReserved { get; set; }

    public List<ITroop> Users { get; } = new();

    public List<ITroop> SentByTheGame { get; } = new();

    public bool IsAssignedTo(ITroop troop) => Users.Contains(troop);

    public bool IsMannedBy(ITroop troop) => Users.Contains(troop) || SentByTheGame.Contains(troop);

    public override string ToString() => $"{Kind} at {Position}";
}

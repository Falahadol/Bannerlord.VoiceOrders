using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class Halves
{
    private readonly IBattlefield _field;
    private readonly Action<string> _report;
    private readonly Dictionary<string, (IReadOnlyList<ITroop> Left, IReadOnlyList<ITroop> Right)> _divided = new();

    public Halves(IBattlefield field, Action<string> report)
    {
        _field = field;
        _report = report;
    }

    public IReadOnlyList<ITroop> Of(IReadOnlyList<ITroop> troops, Half half)
    {
        if (troops.Count == 0)
        {
            return troops;
        }

        var key = string.Join(",", troops.Select(troop => troop.Number).OrderBy(number => number));
        if (!_divided.TryGetValue(key, out var halves))
        {
            halves = Divide(troops);
            _divided.Add(key, halves);
        }

        return half == Half.Left ? halves.Left : halves.Right;
    }

    private (IReadOnlyList<ITroop> Left, IReadOnlyList<ITroop> Right) Divide(IReadOnlyList<ITroop> troops)
    {
        if (troops.Count > 1)
        {
            return Distribute(troops);
        }

        if (_field.SeparateRightHalf(troops[0]) is { } separated)
        {
            return (troops, [separated]);
        }

        _report($"group {troops[0].Number} cannot be divided");
        return (troops, []);
    }

    private static (IReadOnlyList<ITroop> Left, IReadOnlyList<ITroop> Right) Distribute(IReadOnlyList<ITroop> troops)
    {
        var toTheRight = troops.Facing().Right;
        var fromLeftToRight = troops.OrderBy(troop => troop.Position.Dot(toTheRight)).ToList();
        var total = troops.Sum(troop => troop.UnitCount);
        var evenest = Enumerable.Range(1, troops.Count - 1).OrderBy(count => Math.Abs(total - 2 * fromLeftToRight.Take(count).Sum(troop => troop.UnitCount))).First();
        return (fromLeftToRight.Take(evenest).ToList(), fromLeftToRight.Skip(evenest).ToList());
    }
}

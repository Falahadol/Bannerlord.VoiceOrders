using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class Distribution
{
    private readonly List<(ISiegeObject Object, ITroop Troop)> _first = new();
    private readonly List<(ISiegeObject Object, ITroop Troop)> _additional = new();

    public Distribution(IReadOnlyList<ISiegeObject> objects, IReadOnlyList<ITroop> troops)
    {
        var pairs = objects
            .SelectMany(_ => troops, (siegeObject, troop) => (Object: siegeObject, Troop: troop))
            .OrderByDescending(pair => pair.Object.IsMannedBy(pair.Troop))
            .ThenBy(pair => pair.Object.Position.DistanceTo(pair.Troop.Position))
            .ToList();
        foreach (var pair in pairs.Where(pair => !IsTaken(pair.Object) && _first.All(taken => taken.Troop != pair.Troop)))
        {
            _first.Add(pair);
        }

        foreach (var pair in pairs.Where(pair => !IsTaken(pair.Object) && FreeMen(pair.Troop) >= pair.Object.Places))
        {
            _additional.Add(pair);
        }

        Rest = objects.Except(_first.Select(taken => taken.Object)).ToList();
    }

    public IReadOnlyList<(ISiegeObject Object, ITroop Troop)> First => _first;

    public IReadOnlyList<(ISiegeObject Object, ITroop Troop)> Additional => _additional;

    public IReadOnlyList<ISiegeObject> Rest { get; }

    private bool IsTaken(ISiegeObject siegeObject) => _first.Concat(_additional).Any(taken => taken.Object == siegeObject);

    private int FreeMen(ITroop troop) =>
        troop.UnitCount - _first.Concat(_additional).Where(taken => taken.Troop == troop).Sum(taken => taken.Object.Places);
}

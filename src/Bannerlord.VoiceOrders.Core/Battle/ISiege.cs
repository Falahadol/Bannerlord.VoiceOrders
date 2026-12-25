using System.Collections.Generic;

namespace Bannerlord.VoiceOrders.Core.Battle;

public interface ISiege
{
    bool IsDefense { get; }

    FieldVector? EnemyDirection { get; }

    IReadOnlyList<ISiegeObject> Objects { get; }

    IReadOnlyList<ITroop> Helpers { get; }

    ISiegeObject? ClosedInnerGate { get; }

    bool IsInside(ITroop troop);

    void Reserve(ISiegeObject siegeObject);

    void Release(ISiegeObject siegeObject);

    void Man(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject);

    void Reinforce(ITroop troop, ISiegeObject siegeObject);

    void Relieve(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject);

    void Leave(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject);

    void Destroy(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject);

    void DestroyAnew(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject);

    void SwitchGate(IReadOnlyList<ITroop> troops, ISiegeObject gate);

    IReadOnlyCollection<ISiegeObject> GunsReaching(ISiegeObject target);

    void Mark(ISiegeObject target);

    void Unmark(ISiegeObject target);
}

using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class Strike
{
    private const float SecondsOnFoot = 15;
    private const float SecondsOnHorse = 6;

    private readonly IBattlefield _field;
    private readonly IReadOnlyList<ITroop> _troops;
    private readonly FormationKind _enemy;
    private float? _struckAt;

    public Strike(IBattlefield field, IReadOnlyList<ITroop> troops, FormationKind enemy)
    {
        _field = field;
        _troops = troops;
        _enemy = enemy;
    }

    public bool IsAtAnyone => _enemy == FormationKind.All;

    public bool HasNobodyToStrike => _field.EnemyTroops.OfKind(_enemy).Count == 0;

    public bool IsOver(float now)
    {
        if (_troops.Any(troop => troop.IsInMelee))
        {
            _struckAt ??= now;
        }

        var seconds = _troops.All(troop => troop.Kind.IsMounted()) ? SecondsOnHorse : SecondsOnFoot;
        return HasNobodyToStrike || now - _struckAt >= seconds;
    }
}

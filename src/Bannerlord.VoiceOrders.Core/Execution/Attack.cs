using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class Attack
{
    private readonly GroupOrder _order;
    private readonly Marching _marching;
    private readonly SiegeAssault _siege;
    private Strike? _strike;

    public Attack(GroupOrder order, Marching marching, SiegeAssault siege)
    {
        _order = order;
        _marching = marching;
        _siege = siege;
    }

    public void Forget() => _strike = null;

    public bool IsDoneBefore(PlanStep next, float now) =>
        _strike is null || (IsAtOneKind(next) ? _strike.IsAtAnyone || _strike.HasNobodyToStrike : _strike.IsOver(now));

    public void Charge(OrderKind order)
    {
        _marching.Stop();
        _strike = new Strike(_order.Field, _order.Troops, FormationKind.All);
        var free = _siege.SendToTheInnerGate();
        if (free.Count > 0)
        {
            _order.Field.Issue(free, order);
        }
    }

    public void Engage(OrderKind order, FormationKind kind)
    {
        var enemies = _order.Field.EnemyTroops.OfKind(kind);
        if (enemies.Count == 0)
        {
            _order.Abandon(GroupOrder.NoEnemy(kind));
            return;
        }

        _marching.Stop();
        _strike = order.IsCharge() ? new Strike(_order.Field, _order.Troops, kind) : null;
        _order.Field.Engage(_order.Troops, order, enemies.NearestTo(_order.Troops.Center()));
    }

    public void ShootAt(OrderKind order, FormationKind kind)
    {
        var enemies = _order.Field.EnemyTroops.OfKind(kind);
        if (enemies.Count == 0)
        {
            _order.Report(GroupOrder.NoEnemy(kind));
            _order.Field.Issue(_order.Troops, order);
            return;
        }

        _order.Field.Engage(_order.Troops, order, enemies.NearestTo(_order.Troops.Center()));
    }

    private static bool IsAtOneKind(PlanStep step) =>
        step.Order.IsCharge() && step.Target is { Side: TargetSide.Enemy, Formation: not FormationKind.All };
}

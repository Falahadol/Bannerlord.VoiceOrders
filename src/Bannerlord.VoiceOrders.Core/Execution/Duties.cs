using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class Duties
{
    private readonly GroupOrder _order;
    private readonly Marching _marching;
    private readonly Attack _attack;
    private readonly List<(IDuty Duty, List<ITroop> Troops)> _duties = new();

    public Duties(GroupOrder order, Marching marching, Attack attack)
    {
        _order = order;
        _marching = marching;
        _attack = attack;
    }

    public bool AreOver => _duties.Count == 0;

    public bool AreBegun => _duties.All(duty => duty.Duty.IsBegun);

    public void Forget() => _duties.Clear();

    public void Release(Predicate<ITroop> isReleased)
    {
        foreach (var (_, troops) in _duties)
        {
            troops.RemoveAll(isReleased);
        }

        _duties.RemoveAll(duty => duty.Troops.Count == 0);
    }

    public void Tick(float now)
    {
        foreach (var (duty, _) in _duties)
        {
            duty.Tick(now);
        }

        if (_duties.Count > 0 && _duties.All(duty => duty.Duty.HasLostTarget))
        {
            _duties.Clear();
            _order.Abandon("the target is gone");
        }
    }

    public void Circle(PlanStep step, float now)
    {
        var target = step.Target ?? PlanTarget.OfEnemy(FormationKind.All);
        if (_order.FindTargets(target).Count == 0)
        {
            _order.Abandon(target.Side == TargetSide.Enemy ? GroupOrder.NoEnemy(target.Formation) : GroupOrder.NoOwnTroop(target.Formation));
            return;
        }

        if (target.Side == TargetSide.Enemy && IsCirclingLeftToTheRiders(step))
        {
            _order.Field.Issue(_order.Troops, OrderKind.FireAtWill);
            if (target.Formation == FormationKind.All)
            {
                _attack.Charge(OrderKind.Charge);
            }
            else
            {
                _attack.Engage(OrderKind.Charge, target.Formation);
            }

            return;
        }

        _marching.Stop();
        if (target.Side == TargetSide.Enemy && _order.Troops.MissileRange() > 0 && _order.Plan.Steps.All(other => other.Order != OrderKind.HoldFire))
        {
            _order.Field.Issue(_order.Troops, OrderKind.FireAtWill);
        }

        foreach (var troop in _order.Troops)
        {
            var circling = new List<ITroop> { troop };
            _duties.Add((new Circling(_order.Field, circling, () => _order.FindTargets(target), step.Distance, now), circling));
        }

        Tick(now);
    }

    public void Surround(PlanStep step, float now)
    {
        var enemy = step.Target is { Side: TargetSide.Enemy } target ? target.Formation : FormationKind.All;
        if (_order.Field.EnemyTroops.OfKind(enemy).Count == 0)
        {
            _order.Abandon(GroupOrder.NoEnemy(enemy));
            return;
        }

        _marching.Stop();
        _duties.AddRange(Surrounding.Of(_order.Field, _order.Troops, enemy, step.Distance, now));
    }

    public void Skirmish(PlanStep step, float now)
    {
        var enemy = step.Target is { Side: TargetSide.Enemy } target ? target.Formation : FormationKind.All;
        if (_order.Field.EnemyTroops.OfKind(enemy).Count == 0)
        {
            _order.Abandon(GroupOrder.NoEnemy(enemy));
            return;
        }

        if (_order.Troops.MissileRange() <= 0)
        {
            _order.Abandon("nothing to shoot with");
            return;
        }

        _marching.Stop();
        if (_order.Plan.Steps.All(other => !other.Order.IsAboutVolleys()))
        {
            _order.Field.Issue(_order.Troops, OrderKind.FireAtWill);
        }

        _duties.AddRange(_order.Troops.Select(troop => ((IDuty)new Skirmishing(_order.Field, troop, enemy, step.Distance), new List<ITroop> { troop })));
        Tick(now);
    }

    public void Protect(PlanStep step, float now)
    {
        if (step.Target is not { Side: TargetSide.Own } target)
        {
            _order.Abandon("it is not clear whom to protect");
            return;
        }

        var wards = _order.FindTargets(target);
        if (target.Formation != FormationKind.All)
        {
            wards = _order.Friends.Called(target.Formation);
        }

        var guards = _order.Troops.Except(wards).ToList();
        if (wards.Count == 0 || guards.Count == 0)
        {
            _order.Abandon(wards.Count == 0 ? GroupOrder.NoOwnTroop(target.Formation) : "a troop cannot protect itself");
            return;
        }

        _marching.Stop();
        foreach (var troops in guards.GroupBy(troop => troop.Kind).Select(kind => kind.ToList()))
        {
            _duties.Add((new Protection(_order.Field, troops, step, wards), troops));
        }

        Tick(now);
    }

    private bool IsCirclingLeftToTheRiders(PlanStep step) =>
        step.Distance is null
        && _order.Troops.All(troop => troop.Kind == FormationKind.HorseArcher && troop.HasMissiles)
        && _order.Plan.Steps.All(other => other.Order != OrderKind.HoldFire)
        && !_order.Plan.Steps.Skip(_order.NextStep + 1).Any(next => next.Order.ChangesPosition() && next.WaitFor is null);
}

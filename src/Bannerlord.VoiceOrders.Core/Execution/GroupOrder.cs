using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class GroupOrder
{
    private readonly Action<string> _report;

    public GroupOrder(IBattlefield field, FriendlyTroops friends, Crews crews, VoicePlan wholePlan, GroupPlan plan, IEnumerable<ITroop> troops, Action<string> report, float now)
    {
        Field = field;
        Friends = friends;
        Crews = crews;
        WholePlan = wholePlan;
        Plan = plan;
        Troops = troops.ToList();
        _report = report;
        PreviousStepAt = now;
    }

    public IBattlefield Field { get; }

    public FriendlyTroops Friends { get; }

    public Crews Crews { get; }

    public VoicePlan WholePlan { get; }

    public GroupPlan Plan { get; }

    public List<ITroop> Troops { get; }

    public int NextStep { get; private set; }

    public float PreviousStepAt { get; private set; }

    public bool IsAbandoned { get; private set; }

    public bool HasStepsLeft => NextStep < Plan.Steps.Count;

    public bool IsEveryoneCalled => Plan.Formations.Contains(FormationKind.All);

    public static string NoEnemy(FormationKind kind) => kind == FormationKind.All ? "there are no enemies" : $"the enemy has no {kind}";

    public static string NoOwnTroop(FormationKind kind) => kind == FormationKind.All ? "there are no other troops" : $"we have no {kind}";

    public void GoOn(float now)
    {
        NextStep++;
        PreviousStepAt = now;
    }

    public IReadOnlyList<ITroop> FindTargets(PlanTarget target) =>
        target.Side == TargetSide.Enemy ? Field.EnemyTroops.OfKind(target.Formation) : Friends.Called(target.Formation).Except(Troops).ToList();

    public void Abandon(string reason)
    {
        IsAbandoned = true;
        Report(reason);
    }

    public void Report(string reason) => _report($"{Plan.Addressee()}: {reason}");
}

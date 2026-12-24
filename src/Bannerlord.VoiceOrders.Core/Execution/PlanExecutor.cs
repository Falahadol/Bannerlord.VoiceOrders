using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

public sealed class PlanExecutor
{
    private readonly IBattlefield _field;
    private readonly Action<string> _report;
    private readonly List<GroupRun> _runs = new();

    public PlanExecutor(IBattlefield field, Action<string> report)
    {
        _field = field;
        _report = report;
    }

    public void Start(VoicePlan plan, GroundPoint? pointedAt, float now)
    {
        if (_field.CommandedTroops.OfKind(FormationKind.All).Count == 0)
        {
            _report("there are no troops under your command");
            return;
        }

        var assignments = Assign(plan);
        Cancel(assignments.SelectMany(assignment => assignment.Troops).Distinct().ToList());
        var friends = new FriendlyTroops(_field);
        _runs.AddRange(assignments
            .Where(assignment => assignment.Troops.Count > 0)
            .Select(assignment => new GroupRun(_field, friends, assignment.Group, pointedAt, assignment.Troops, IsHeadingOut, _report, now)));
        Tick(now);
    }

    public void Tick(float now)
    {
        foreach (var run in _runs)
        {
            run.Tick(now);
        }

        _runs.RemoveAll(run => run.IsFinished);
    }

    public void Cancel(IReadOnlyCollection<ITroop> troops)
    {
        foreach (var run in _runs)
        {
            run.Release(troops);
        }

        _runs.RemoveAll(run => run.IsFinished);
    }

    public void CancelAll() => _runs.Clear();

    private static bool IsBroad(GroupPlan group) => group.Formations.Count == 0 || group.Formations.Contains(FormationKind.All);

    private List<(GroupPlan Group, IReadOnlyList<ITroop> Troops)> Assign(VoicePlan plan)
    {
        var named = plan.Groups.Where(group => !IsBroad(group)).Select(group => (Group: group, Troops: Named(group))).ToList();
        var movedSeparately = named
            .Where(assignment => assignment.Group.Steps.Any(step => step.Order.ChangesPosition()))
            .SelectMany(assignment => assignment.Troops)
            .ToList();
        var others = _field.CommandedTroops.OfKind(FormationKind.All).Except(movedSeparately).ToList();
        return plan.Groups.Where(IsBroad).Select(group => (group, WithoutExcepted(group, others))).Concat(named).ToList();
    }

    private IReadOnlyList<ITroop> WithoutExcepted(GroupPlan group, IReadOnlyList<ITroop> troops) =>
        troops.Except(group.Except.SelectMany(_field.CommandedTroops.Called)).ToList();

    private IReadOnlyList<ITroop> Named(GroupPlan group)
    {
        var troops = new List<ITroop>();
        foreach (var kind in group.Formations.Distinct())
        {
            var found = _field.CommandedTroops.Called(kind);
            if (found.Count == 0)
            {
                _report($"{kind}: no such troops under your command");
            }

            troops.AddRange(found.Except(troops));
        }

        return WithoutExcepted(group, troops);
    }

    private bool IsHeadingOut(ITroop troop) => _runs.Any(run => run.IsHeadingOut(troop));
}

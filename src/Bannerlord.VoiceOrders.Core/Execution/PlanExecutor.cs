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
        foreach (var group in plan.Groups.Where(group => group.NamesNobody))
        {
            _report($"{group.Addressee()}: there is no such troop");
        }

        var groups = plan.Groups.Where(group => !group.NamesNobody).ToList();
        var named = FindNamed(groups.Where(group => !IsBroad(group)).ToList());
        var movedSeparately = named
            .Where(assignment => assignment.Group.Steps.Any(step => step.Order.ChangesPosition()))
            .SelectMany(assignment => assignment.Troops)
            .ToList();
        var others = _field.CommandedTroops.OfKind(FormationKind.All).Except(movedSeparately).ToList();
        return groups.Where(IsBroad).Select(group => (group, WithoutExcepted(group, others))).Concat(named).ToList();
    }

    private IReadOnlyList<ITroop> WithoutExcepted(GroupPlan group, IReadOnlyList<ITroop> troops) =>
        troops.Except(group.Except.SelectMany(_field.CommandedTroops.Called)).ToList();

    private List<(GroupPlan Group, IReadOnlyList<ITroop> Troops)> FindNamed(IReadOnlyList<GroupPlan> groups)
    {
        var occupied = groups.SelectMany(group => WithoutExcepted(group, group.Formations.SelectMany(kind => FindExactly(group, kind)).ToList())).ToList();
        return groups.Select(group => (group, Named(group, occupied))).ToList();
    }

    private IReadOnlyList<ITroop> FindExactly(GroupPlan group, FormationKind kind) =>
        group.IsKindImplied && kind.GroupNumber() is not null ? [] : _field.CommandedTroops.Called(kind);

    private IReadOnlyList<ITroop> FindReplacement(FormationKind kind, List<ITroop> occupied)
    {
        var found = kind.AsGroup() is { } replacement ? _field.CommandedTroops.Called(replacement).Except(occupied).ToList() : [];
        occupied.AddRange(found);
        return found;
    }

    private IReadOnlyList<ITroop> Named(GroupPlan group, List<ITroop> occupied)
    {
        var troops = new List<ITroop>();
        foreach (var kind in group.Formations.Distinct())
        {
            var found = FindExactly(group, kind);
            if (found.Count == 0 && group.IsKindImplied)
            {
                found = FindReplacement(kind, occupied);
            }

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

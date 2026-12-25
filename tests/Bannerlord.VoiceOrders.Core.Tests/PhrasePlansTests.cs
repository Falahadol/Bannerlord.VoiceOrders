using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Execution;
using Bannerlord.VoiceOrders.Core.Plans;
using FluentAssertions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class PhrasePlansTests
{
    private const float Tick = 0.25f;
    private const float LongestBattle = 300;
    private const float TroopSpeed = 8;
    private const float EnemySpeed = 3;
    private static readonly GroundPoint Hill = new(new FieldVector(70, 80), 12);
    private static readonly JArray Phrases = PhraseSets.Read<JArray>("plans.ru.json");

    private readonly FakeBattlefield _field = new();
    private readonly List<string> _messages = new();
    private readonly List<Issue> _issues = new();
    private readonly PlanExecutor _executor;
    private float _now;

    public PhrasePlansTests()
    {
        _field.Own.AddRange(new[]
        {
            new FakeTroop(FormationKind.Infantry, 0, 0),
            new FakeTroop(FormationKind.Ranged, 0, 30) { MissileRange = 100 },
            new FakeTroop(FormationKind.Cavalry, -60, 0),
            new FakeTroop(FormationKind.HorseArcher, 60, 0) { MissileRange = 80 }
        });
        _field.Enemies.AddRange(new[]
        {
            new FakeTroop(FormationKind.Infantry, 0, 300) { Facing = FakeTroop.South, Width = 60 },
            new FakeTroop(FormationKind.Ranged, 0, 330) { Facing = FakeTroop.South, Width = 40, MissileRange = 100 }
        });
        _executor = new PlanExecutor(_field, _messages.Add);
    }

    public static IEnumerable<object[]> Texts => Phrases.Where(HasAnEnd).Select(phrase => new object[] { phrase.Value<string>("text")! });

    [Theory]
    [MemberData(nameof(Texts))]
    public void Runs_to_the_end_in_the_right_sequence(string text)
    {
        var groups = Phrases.First(phrase => phrase.Value<string>("text") == text)["expected"]!;
        var plan = VoicePlan.Parse(new JObject { ["groups"] = groups }.ToString());
        var waits = plan.Groups.SelectMany(group => group.Steps).Select(step => step.WaitFor).OfType<WaitCondition>().ToList();
        foreach (var awaited in waits.Where(wait => wait.Event == WaitEvent.Arrived))
        {
            _field.Own.Single(troop => troop.Kind == awaited.Formation).SetOut(new FieldVector(100, 100));
        }

        Observe(() => _executor.Start(plan, Hill, _now));
        while (_now < LongestBattle)
        {
            Advance(waits.Any(wait => wait.Event == WaitEvent.EnemyWithin));
        }

        _messages.Should().BeEmpty();
        _issues.Where(issue => !issue.Order.IsCorrection).Should().HaveCount(plan.Groups.Sum(group => group.Steps.Count));
        foreach (var group in plan.Groups)
        {
            VerifySequence(group);
        }

        MoveEveryTarget();
        var countAtTheEnd = _issues.Count;
        for (var tick = 0; tick < 40; tick++)
        {
            Observe(() => _executor.Tick(_now += Tick));
        }

        _issues.Should().HaveCount(countAtTheEnd, "a finished plan does not react to its targets any more");
    }

    private static bool HasAnEnd(JToken phrase) =>
        phrase["expected"]!.SelectMany(group => group["steps"]!).All(step => step.Value<string>("order") != nameof(OrderKind.Protect));

    private void VerifySequence(GroupPlan group)
    {
        var troops = _field.Own.Where(troop => IsAddressed(group, troop)).ToList<ITroop>();
        var issues = _issues.Where(issue => !issue.Order.IsCorrection && issue.Order.Troops.Intersect(troops).Any()).ToList();
        issues.Select(issue => issue.Order.Order).Should().Equal(group.Steps.Select(step => step.Order));
        issues.Should().OnlyContain(issue => issue.Order.Troops.Count == troops.Count && issue.Order.Troops.All(troops.Contains));

        for (var index = 0; index < issues.Count; index++)
        {
            var step = group.Steps[index];
            VerifyTarget(step, issues[index]);
            VerifyMoment(step, issues[index], index == 0 ? null : (group.Steps[index - 1], issues[index - 1]));
        }
    }

    private static void VerifyTarget(PlanStep step, Issue issue)
    {
        if (step.Order is OrderKind.Charge or OrderKind.Advance)
        {
            var expected = step.Target?.Formation is { } kind && kind != FormationKind.All ? kind : (FormationKind?)null;
            issue.Order.Target?.Kind.Should().Be(expected);
            (issue.Order.Target is null).Should().Be(expected is null);
        }
    }

    private static void VerifyMoment(PlanStep step, Issue issue, (PlanStep Step, Issue Issue)? previous)
    {
        switch (step.WaitFor?.Event)
        {
            case WaitEvent.Elapsed:
                (issue.At - (previous?.Issue.At ?? 0)).Should().BeInRange(step.WaitFor.Seconds!.Value, step.WaitFor.Seconds.Value + 2 * Tick);
                break;
            case WaitEvent.EnemyWithin:
                issue.EnemyDistance.Should().BeInRange(step.WaitFor.Meters!.Value - 2, step.WaitFor.Meters.Value);
                break;
            case WaitEvent.Arrived:
                issue.At.Should().BeGreaterThan(1);
                issue.Arrived.Should().Contain(step.WaitFor.Formation!.Value);
                break;
            default:
                if (previous is { Step.IsMovement: true })
                {
                    issue.At.Should().BeGreaterThan(previous.Value.Issue.At);
                    issue.Arrived.Should().Contain(issue.Order.Troops.Select(troop => troop.Kind));
                }
                else
                {
                    issue.At.Should().Be(previous?.Issue.At ?? 0, "nothing holds the step back");
                }

                break;
        }
    }

    private static bool IsAddressed(GroupPlan group, FakeTroop troop) =>
        group.Formations.Count == 0 || group.Formations.Contains(FormationKind.All) || group.Formations.Contains(troop.Kind);

    private void Advance(bool isEnemyComing)
    {
        _now += Tick;
        _field.Own.ForEach(troop => troop.Walk(TroopSpeed * Tick));
        if (isEnemyComing && _now < 90)
        {
            _field.Enemies.ForEach(enemy => enemy.Position += FakeTroop.South * (EnemySpeed * Tick));
        }

        Observe(() => _executor.Tick(_now));
    }

    private void MoveEveryTarget()
    {
        foreach (var troop in _field.Own.Concat(_field.Enemies))
        {
            troop.Position += new FieldVector(50, 0);
        }
    }

    private void Observe(Action act)
    {
        var known = _field.Orders.Count;
        var arrived = _field.Own.Where(troop => troop.HasArrived).Select(troop => troop.Kind).ToList();
        act();
        _issues.AddRange(_field.Orders.Skip(known).Select(order => new Issue(order, _now, arrived, DistanceToEnemy(order))));
    }

    private float DistanceToEnemy(IssuedOrder order) =>
        order.Troops.Min(troop => _field.Enemies.Min(enemy => enemy.Position.Y - enemy.Depth / 2 - troop.Position.Y));

    private sealed class Issue
    {
        public Issue(IssuedOrder order, float at, IReadOnlyCollection<FormationKind> arrived, float enemyDistance)
        {
            Order = order;
            At = at;
            Arrived = arrived;
            EnemyDistance = enemyDistance;
        }

        public IssuedOrder Order { get; }

        public float At { get; }

        public IReadOnlyCollection<FormationKind> Arrived { get; }

        public float EnemyDistance { get; }
    }
}

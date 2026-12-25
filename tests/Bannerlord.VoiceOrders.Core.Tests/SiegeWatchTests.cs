using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Sieges;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class SiegeWatchTests
{
    private readonly List<string> _journal = new();
    private readonly SiegeWatch _watch;
    private readonly SiegeTroop _infantry = new() { Number = 1, Name = "Infantry 1", Task = TroopTask.Attack, Men = 50, OrderedAt = 0 };
    private readonly SiegePassage _ladder = new() { Name = "Left ladder 1", IsUp = true, Position = new FieldVector(10, 20) };
    private readonly SiegePassage _nextLadder = new() { Name = "Left ladder 2", IsUp = true, Position = new FieldVector(18, 20) };
    private readonly SiegeEngine _ram = new() { Name = "Middle ram", Troops = { 1 } };
    private readonly SiegeEngine _tower = new() { Name = "Right tower", IsTower = true, Troops = { 1 } };
    private readonly SiegeMoment _moment = new() { Time = 100 };
    private int _nextClimber = 1000;

    public SiegeWatchTests()
    {
        _watch = new SiegeWatch(_journal.Add);
        _moment.Troops = [_infantry];
    }

    [Fact]
    public void Queue_that_nobody_leaves_is_a_jam()
    {
        QueueUp(_ladder, 14);
        _ladder.MenAtFoot = 2;

        Wait(4);
        _journal.Should().BeEmpty("a short pause is normal");

        Wait(3);
        _journal.Should().ContainSingle().Which.Should()
            .Contain(nameof(JamCause.LadderQueueStands)).And.Contain("Left ladder 1 (10, 20)").And.Contain("Infantry 1")
            .And.Contain("16 men").And.Contain("queue 14").And.Contain("at the foot 2");

        Wait(60);
        _journal.Should().HaveCount(1, "a jam is reported once");
    }

    [Fact]
    public void Queue_that_moves_slowly_is_not_a_jam()
    {
        QueueUp(_ladder, 14);

        for (var man = 0; man < 10; man++)
        {
            Wait(4);
            Climb(_ladder);
        }

        _journal.Should().BeEmpty();
    }

    [Fact]
    public void Man_who_goes_up_and_down_does_not_move_the_queue()
    {
        QueueUp(_ladder, 14);
        for (var second = 0; second < 10; second++)
        {
            _ladder.Climbers = second % 2 == 0 ? new HashSet<int> { 7 } : new HashSet<int>();
            Wait(1);
        }

        _journal.Should().ContainSingle();
    }

    [Fact]
    public void Queue_waiting_for_a_fight_on_the_top_is_not_a_jam()
    {
        QueueUp(_ladder, 14);
        _ladder.Climbers = new HashSet<int> { 1, 2, 3 };
        _ladder.IsTopFighting = true;

        Wait(30);

        _journal.Should().BeEmpty();
    }

    [Fact]
    public void Men_standing_on_the_ladder_without_a_fight_mean_a_blocked_top()
    {
        QueueUp(_ladder, 14);
        _ladder.Climbers = new HashSet<int> { 1, 2, 3 };
        _ladder.MenAtTop = 9;

        Wait(10);

        _journal.Should().ContainSingle().Which.Should().Contain(nameof(JamCause.LadderTopBlocked)).And.Contain("on the ladder 3").And.Contain("on the top 9");
    }

    [Fact]
    public void Few_men_at_the_ladder_are_not_a_queue()
    {
        QueueUp(_ladder, 3);

        Wait(30);

        _journal.Should().BeEmpty();
    }

    [Theory]
    [InlineData(TroopTask.Hold)]
    [InlineData(TroopTask.Flee)]
    public void Queue_of_a_troop_told_otherwise_is_not_a_jam(TroopTask task)
    {
        QueueUp(_ladder, 14);
        _infantry.Task = task;

        Wait(30);

        _journal.Should().BeEmpty();
    }

    [Fact]
    public void Jam_that_dissolves_is_reported_with_its_length()
    {
        QueueUp(_ladder, 14);
        Wait(20);

        Climb(_ladder);
        Wait(1);

        _journal.Should().HaveCount(2);
        _journal[1].Should().Contain(nameof(JamCause.LadderQueueStands)).And.Contain("Left ladder 1").And.Contain("lasted 20 s").And.Contain("by itself");
    }

    [Theory]
    [InlineData("order", "after an order")]
    [InlineData("fight", "a fight started")]
    [InlineData("loss", "nobody is left")]
    [InlineData("collapse", "Left ladder 1 is gone")]
    [InlineData("push", "Left ladder 1 has fallen")]
    public void End_of_a_jam_names_its_reason(string change, string reason)
    {
        QueueUp(_ladder, 14);
        Wait(20);

        switch (change)
        {
            case "order":
                _infantry.OrderedAt = _moment.Time;
                _infantry.Task = TroopTask.Hold;
                break;
            case "fight":
                _ladder.IsTopFighting = true;
                break;
            case "push":
                _ladder.IsUp = false;
                break;
            case "loss":
                _moment.Troops = [];
                _ladder.MenQueued = 0;
                break;
            default:
                _moment.Passages = [];
                break;
        }

        Wait(1);

        _journal.Should().HaveCount(2);
        _journal[1].Should().Contain(reason);
    }

    [Fact]
    public void Jam_lasting_until_the_end_of_the_battle_is_closed()
    {
        QueueUp(_ladder, 14);
        Wait(20);

        _watch.Finish(_moment.Time);
        _watch.Finish(_moment.Time);

        _journal.Should().HaveCount(2);
        _journal[1].Should().Contain("the battle is over");
    }

    [Fact]
    public void Fresh_order_gives_time_to_obey()
    {
        QueueUp(_ladder, 14);
        Wait(4);
        _infantry.OrderedAt = _moment.Time;

        Wait(4);

        _journal.Should().BeEmpty();
    }

    [Theory]
    [InlineData(18, 20, 3, true)]
    [InlineData(18, 20, 10, false)]
    [InlineData(180, 20, 0, false)]
    public void Crowd_next_to_a_free_ladder_is_noticed_even_when_it_moves(float x, float y, int menAtTheOther, bool isJam)
    {
        QueueUp(_ladder, 20);
        _nextLadder.Position = new FieldVector(x, y);
        _nextLadder.MenQueued = menAtTheOther;
        _moment.Passages = [_ladder, _nextLadder];

        for (var man = 0; man < 10; man++)
        {
            Climb(_ladder);
            Wait(1);
        }

        _journal.Any(line => line.Contains(nameof(JamCause.LadderCrowdedNextToFreeOne)) && line.Contains("Left ladder 2")).Should().Be(isJam);
        _journal.Count.Should().Be(isJam ? 1 : 0);
    }

    [Fact]
    public void Lying_ladder_with_men_below_is_a_jam()
    {
        LayDown(_ladder, 12);

        Wait(10);

        _journal.Should().ContainSingle().Which.Should().Contain(nameof(JamCause.LadderLiesOnGround)).And.Contain("12 men");
    }

    [Theory]
    [InlineData("raised")]
    [InlineData("another way")]
    [InlineData("nobody below")]
    [InlineData("fight")]
    [InlineData("told to stand")]
    public void Lying_ladder_is_not_always_a_jam(string circumstance)
    {
        LayDown(_ladder, 12);
        _infantry.HasArrived = true;
        switch (circumstance)
        {
            case "raised":
                _ladder.IsBeingRaised = true;
                break;
            case "another way":
                _moment.IsWayInsideOpen = true;
                break;
            case "nobody below":
                _ladder.MenWaitingBelow = 0;
                break;
            case "fight":
                _infantry.MenFighting = 20;
                break;
            default:
                _infantry.Task = TroopTask.Hold;
                break;
        }

        Wait(30);

        _journal.Should().NotContain(line => line.Contains(nameof(JamCause.LadderLiesOnGround)));
    }

    [Fact]
    public void Engine_that_nobody_pushes_is_a_jam()
    {
        _moment.Engines = [_tower];
        _infantry.Task = TroopTask.Follow;

        Wait(10);

        _journal.Should().ContainSingle().Which.Should().Contain(nameof(JamCause.EngineStandsOnTheWay)).And.Contain("Right tower").And.Contain("crew 0");
    }

    [Theory]
    [InlineData("pushed")]
    [InlineData("enemy near")]
    [InlineData("abandoned by order")]
    [InlineData("told to stand")]
    [InlineData("crew fights")]
    [InlineData("not ours")]
    public void Engine_that_stands_is_not_always_a_jam(string circumstance)
    {
        _moment.Engines = [_ram];
        _infantry.Task = TroopTask.Follow;
        switch (circumstance)
        {
            case "pushed":
                _ram.Crew = 1;
                break;
            case "enemy near":
                _ram.IsEnemyNear = true;
                break;
            case "abandoned by order":
                _ram.IsAbandonedByOrder = true;
                break;
            case "told to stand":
                _infantry.Task = TroopTask.Hold;
                break;
            case "crew fights":
                _infantry.MenFighting = 20;
                break;
            default:
                _ram.Troops.Clear();
                break;
        }

        Wait(30);

        _journal.Should().BeEmpty();
    }

    [Fact]
    public void Closed_ramp_of_an_arrived_tower_is_a_jam()
    {
        _moment.Engines = [_tower];
        _infantry.Task = TroopTask.Follow;
        _tower.HasArrived = true;

        Wait(10);
        _tower.IsWorkDone = true;
        Wait(10);

        _journal.Should().HaveCount(2).And.OnlyContain(line => line.Contains(nameof(JamCause.TowerRampClosed)));
    }

    [Theory]
    [InlineData(false, 0, true)]
    [InlineData(true, 0, true)]
    [InlineData(true, 20, false)]
    public void Idle_ram_at_the_gate_is_a_jam_unless_its_crew_fights(bool isEnemyNear, int fighting, bool isJam)
    {
        _moment.Engines = [_ram];
        _infantry.Task = TroopTask.Follow;
        _infantry.MenFighting = fighting;
        _ram.HasArrived = true;
        _ram.IsEnemyNear = isEnemyNear;

        Wait(10);

        _journal.Any(line => line.Contains(nameof(JamCause.RamDoesNotStrike))).Should().Be(isJam);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void Attackers_sent_to_a_ladder_past_the_inner_gate_are_noticed(bool isOnlyInnerGateLeft, bool isSentToLadder, bool isJam)
    {
        _moment.IsOnlyInnerGateLeft = isOnlyInnerGateLeft;
        _infantry.IsSentToLadder = isSentToLadder;

        March(10);

        _journal.Any(line => line.Contains(nameof(JamCause.LadderInsteadOfInnerGate))).Should().Be(isJam);
    }

    [Theory]
    [InlineData(TroopTask.Attack, true)]
    [InlineData(TroopTask.Go, true)]
    [InlineData(TroopTask.Hold, false)]
    [InlineData(TroopTask.Follow, false)]
    [InlineData(TroopTask.Flee, false)]
    public void Troop_that_must_move_but_stands_is_a_jam(TroopTask task, bool isJam)
    {
        _infantry.Task = task;

        Wait(20);

        _journal.Count(line => line.Contains(nameof(JamCause.TroopStands)) && line.Contains("50 men")).Should().Be(isJam ? 1 : 0);
        _journal.Count.Should().Be(isJam ? 1 : 0);
    }

    [Fact]
    public void Gate_that_nobody_strikes_on_an_order_is_a_jam()
    {
        TellToBreakTheGate();
        _infantry.MenAtMachines = 8;
        _moment.Engines = [_ram];
        _ram.Crew = 4;

        Wait(4);
        _journal.Should().BeEmpty("the men need some time to begin");

        Wait(3);
        _journal.Should().ContainSingle().Which.Should()
            .Contain(nameof(JamCause.GateNotStruck)).And.Contain("Infantry 1").And.Contain("12 m away").And.Contain("strength 900").And.Contain("at machines 8");
    }

    [Theory]
    [InlineData("the gate is struck")]
    [InlineData("the men fight")]
    [InlineData("the troop is on its way")]
    public void Gate_order_that_is_being_carried_out_is_not_a_jam(string circumstance)
    {
        TellToBreakTheGate();
        _infantry.MenFighting = circumstance == "the men fight" ? 20 : 0;

        Watch(40, () =>
        {
            _infantry.Gate!.Strength -= circumstance == "the gate is struck" ? 5 : 0;
            _infantry.Position += new FieldVector(circumstance == "the troop is on its way" ? 1 : 0, 0);
        });

        _journal.Should().BeEmpty();
    }

    [Fact]
    public void Troop_that_walks_slowly_is_not_a_jam()
    {
        March(60, 0.4f);

        _journal.Should().BeEmpty();
    }

    [Fact]
    public void Troop_that_has_arrived_is_not_a_jam()
    {
        _infantry.Task = TroopTask.Go;
        _infantry.HasArrived = true;

        Wait(60);

        _journal.Should().BeEmpty();
    }

    [Fact]
    public void Archers_who_shoot_now_and_then_are_not_a_jam()
    {
        for (var volley = 0; volley < 10; volley++)
        {
            _infantry.MenFighting = 8;
            Wait(1);
            _infantry.MenFighting = 0;
            Wait(5);
        }

        _journal.Should().BeEmpty();
    }

    [Fact]
    public void Lone_scuffle_does_not_hide_a_standing_troop()
    {
        _infantry.MenFighting = 1;

        Wait(20);

        _journal.Should().ContainSingle();
    }

    [Fact]
    public void Troop_whose_men_keep_getting_inside_is_not_a_jam()
    {
        for (var man = 0; man < 10; man++)
        {
            _infantry.MenInside++;
            Wait(6);
        }

        _journal.Should().BeEmpty();
    }

    [Theory]
    [InlineData("moving queue")]
    [InlineData("raising a ladder")]
    [InlineData("ram at work")]
    public void Troop_waiting_for_its_own_work_is_not_a_jam(string work)
    {
        switch (work)
        {
            case "moving queue":
                QueueUp(_ladder, 4);
                break;
            case "raising a ladder":
                LayDown(_ladder, 12);
                _ladder.IsBeingRaised = true;
                break;
            default:
                _moment.Engines = [_ram];
                _ram.HasArrived = true;
                _ram.Crew = 4;
                break;
        }

        Wait(60);

        _journal.Should().BeEmpty();
    }

    [Fact]
    public void Troop_stuck_at_a_jammed_ladder_is_reported_once()
    {
        LayDown(_ladder, 12);

        Wait(60);

        _journal.Should().ContainSingle();
    }

    [Fact]
    public void Troop_led_by_the_AI_is_marked()
    {
        _infantry.IsLedByAi = true;

        Wait(20);

        _journal.Should().ContainSingle().Which.Should().Contain("Infantry 1 led by AI");
    }

    [Fact]
    public void Two_places_are_two_jams()
    {
        QueueUp(_ladder, 14);
        QueueUp(_nextLadder, 14);
        _moment.Passages = [_ladder, _nextLadder];

        Wait(10);

        _journal.Should().HaveCount(2);
    }

    [Fact]
    public void Numbers_are_written_the_same_way_in_every_language()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
        try
        {
            _moment.Time = 100.26f;
            QueueUp(_ladder, 14);
            Wait(10);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }

        _journal.Should().ContainSingle().Which.Should().Contain("since 100.3 s");
    }

    private void TellToBreakTheGate()
    {
        _infantry.Task = TroopTask.BreakGate;
        _infantry.Gate = new GateToBreak { Position = _infantry.Position + new FieldVector(0, 12), Strength = 900 };
    }

    private void QueueUp(SiegePassage passage, int men)
    {
        passage.MenQueued = men;
        passage.Troops = new HashSet<int> { _infantry.Number };
        _moment.Passages = [passage];
    }

    private void LayDown(SiegePassage ladder, int menBelow)
    {
        ladder.IsUp = false;
        ladder.MenWaitingBelow = menBelow;
        ladder.Troops = new HashSet<int> { _infantry.Number };
        _moment.Passages = [ladder];
    }

    private void Climb(SiegePassage passage) => passage.Climbers = new HashSet<int> { _nextClimber++ };

    private void Wait(int seconds) => Watch(seconds, () => { });

    private void March(int seconds, float speed = 1) => Watch(seconds, () => _infantry.Position += new FieldVector(speed, 0));

    private void Watch(int seconds, Action change)
    {
        for (var second = 0; second < seconds; second++)
        {
            change();
            _watch.Observe(_moment);
            _moment.Time++;
        }
    }
}

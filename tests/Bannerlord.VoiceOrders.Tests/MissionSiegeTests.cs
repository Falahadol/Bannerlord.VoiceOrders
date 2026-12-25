using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Execution;
using Bannerlord.VoiceOrders.Core.Plans;
using FluentAssertions;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class MissionSiegeTests
{
    private readonly List<string> _messages = new();
    private GameSiege _siege = new(BattleSideEnum.Attacker);

    public static IEnumerable<object[]> Orders { get; } = new[]
    {
        OrderKind.Man, OrderKind.Leave, OrderKind.Destroy, OrderKind.CloseGate, OrderKind.OpenGate, OrderKind.Guard, OrderKind.ShootAt
    }.Select(order => new object[] { order });

    [Theory]
    [InlineData(Mission.MissionTeamAITypeEnum.Siege, true)]
    [InlineData(Mission.MissionTeamAITypeEnum.SallyOut, true)]
    [InlineData(Mission.MissionTeamAITypeEnum.FieldBattle, false)]
    [InlineData(Mission.MissionTeamAITypeEnum.NoTeamAI, false)]
    public void Siege_is_told_from_a_field_battle(Mission.MissionTeamAITypeEnum mission, bool isSiege) =>
        (new GameSiege(BattleSideEnum.Attacker, mission).Battle.Field.Siege is not null).Should().Be(isSiege);

    [Theory]
    [MemberData(nameof(Orders))]
    public void Nothing_is_ordered_in_a_field_battle(OrderKind order)
    {
        _siege = new GameSiege(BattleSideEnum.Attacker, Mission.MissionTeamAITypeEnum.FieldBattle);
        _siege.Add<BatteringRam>();

        Start("Infantry", order, SiegeObjectKind.Ram);

        _siege.Received.Should().BeEmpty();
        _messages.Should().ContainSingle();
    }

    [Fact]
    public void Every_machine_of_the_game_has_its_kind_owner_and_place()
    {
        _siege.Add<BatteringRam>(1);
        _siege.Add<SiegeTower>(2);
        _siege.Add<SiegeLadder>(3);
        _siege.Add<CastleGate>(4);
        _siege.Add<Ballista>(5).With("DefaultSide", BattleSideEnum.Attacker);
        _siege.Add<FireBallista>(6).With("DefaultSide", BattleSideEnum.Defender);
        _siege.Add<Mangonel>(7).With("DefaultSide", BattleSideEnum.Attacker);
        _siege.Add<FireMangonel>(8).With("DefaultSide", BattleSideEnum.Defender);
        _siege.Add<Trebuchet>(9).With("DefaultSide", BattleSideEnum.Attacker);
        _siege.Add<StonePile>(10);
        _siege.Add<TaleWorlds.MountAndBlade.Objects.Usables.ArrowBarrel>(11);

        Objects.Select(found => (found.Kind, found.IsOurs, found.Position.X)).Should().Equal(
            (SiegeObjectKind.Ram, true, 1f),
            (SiegeObjectKind.SiegeTower, true, 2f),
            (SiegeObjectKind.Ladder, true, 3f),
            (SiegeObjectKind.Gate, false, 4f),
            (SiegeObjectKind.Ballista, true, 5f),
            (SiegeObjectKind.Ballista, false, 6f),
            (SiegeObjectKind.Catapult, true, 7f),
            (SiegeObjectKind.Catapult, false, 8f),
            (SiegeObjectKind.Trebuchet, true, 9f),
            (SiegeObjectKind.Stones, false, 10f));
    }

    [Fact]
    public void Hidden_and_disabled_machines_are_not_on_the_field()
    {
        _siege.Hide(_siege.Add<SiegeLadder>());
        _siege.Add<SiegeLadder>().With("IsDisabled", true);

        Objects.Should().BeEmpty();
    }

    [Fact]
    public void State_is_read_from_the_machine()
    {
        AddRam();
        _siege.Add<BatteringRam>(isDestroyed: true);
        _siege.Add<BatteringRam>();
        _siege.Add<CastleGate>().With("State", CastleGate.GateState.Open);
        _siege.Add<CastleGate>().With("State", CastleGate.GateState.Closed);
        _siege.Add<CastleGate>(isDestroyed: true).With("State", CastleGate.GateState.Closed);
        _siege.Add<StonePile>().With("AmmoCount", 3);
        _siege.Add<StonePile>().With("AmmoCount", 0);

        Objects.Select(found => found.State).Should().Equal(
            SiegeObjectState.Ready,
            SiegeObjectState.Destroyed,
            SiegeObjectState.Finished,
            SiegeObjectState.Open,
            SiegeObjectState.Closed,
            SiegeObjectState.Destroyed,
            SiegeObjectState.Ready,
            SiegeObjectState.Empty);
    }

    [Fact]
    public void Same_machine_stays_the_same_object()
    {
        _siege.Add<BatteringRam>();

        Objects.Single().Should().BeSameAs(Objects.Single(), "the object under the crosshair is remembered while the order is recognized");
    }

    [Theory]
    [InlineData(BattleSideEnum.Attacker, 1)]
    [InlineData(BattleSideEnum.Defender, -1)]
    public void Enemy_is_on_the_other_side_of_the_walls(BattleSideEnum side, float y)
    {
        _siege = new GameSiege(side);

        _siege.Battle.Field.Siege!.EnemyDirection.Should().Be(new FieldVector(0, y));
    }

    [Fact]
    public void Direction_is_unknown_without_the_lanes_of_the_game()
    {
        GameSiege.ForgetDirection();
        _siege.Battle.Field.Siege!.EnemyDirection.Should().BeNull();

        GameSiege.Direct(Vec3.Zero, new Vec3(0, 100));
        _siege.Battle.Field.Siege.EnemyDirection.Should().BeNull();
    }

    [Theory]
    [InlineData(BattleSideEnum.Attacker, "Left", -40)]
    [InlineData(BattleSideEnum.Defender, "Left", 40)]
    public void Left_is_mirrored_for_the_defender(BattleSideEnum side, string flank, float x)
    {
        _siege = new GameSiege(side);
        AddWeapon<Mangonel>(-40, side: side);
        AddWeapon<Mangonel>(40, side: side);

        Start("Infantry", OrderKind.Man, SiegeObjectKind.Catapult, flank);

        ((UsableMachine)_siege.Received.Single().Object!).GameEntity.GlobalPosition.x.Should().Be(x);
    }

    [Fact]
    public void Troop_starts_to_use_a_catapult_and_a_repeated_order_does_not_take_it_away()
    {
        var catapult = AddWeapon<Mangonel>();

        Start("Infantry", OrderKind.Man, SiegeObjectKind.Catapult);
        catapult.UserFormations.Should().Equal(Infantry);

        Start("Infantry", OrderKind.Man, SiegeObjectKind.Catapult);
        catapult.UserFormations.Should().Equal(Infantry);
        _siege.Received.Should().ContainSingle();
        _siege.Received[0].IsVoiced.Should().BeTrue();
        _siege.Received[0].IsIssuing.Should().BeTrue("the behavior must not take the order for a manual one");
        _messages.Should().BeEmpty();
    }

    [Fact]
    public void The_game_itself_takes_the_troop_away_when_the_order_is_repeated()
    {
        var catapult = AddWeapon<Mangonel>();
        _siege.Battle.SelectSilently(Infantry);

        _siege.Battle.Orders.SetOrderWithOrderableObject(catapult);
        catapult.UserFormations.Should().Equal(Infantry);
        _siege.Battle.Orders.SetOrderWithOrderableObject(catapult);

        catapult.UserFormations.Should().BeEmpty("the other tests rely on this switch of the game");
    }

    [Fact]
    public void Only_free_troops_join_those_already_at_the_catapult()
    {
        var catapult = AddWeapon<Mangonel>();
        Start("Infantry", OrderKind.Man, SiegeObjectKind.Catapult);

        Start("All", OrderKind.Man, SiegeObjectKind.Catapult);

        catapult.UserFormations.Should().BeEquivalentTo(new[] { Infantry, _siege.Battle.Archers, _siege.Battle.Cavalry, _siege.Battle.HorseArchers });
    }

    [Fact]
    public void Defender_throws_stones()
    {
        _siege = new GameSiege(BattleSideEnum.Defender);
        var stones = _siege.Add<StonePile>().With("AmmoCount", 5);

        Start("Ranged", OrderKind.Man, SiegeObjectKind.Stones);

        stones.UserFormations.Should().Equal(_siege.Battle.Archers);
    }

    [Fact]
    public void Attacker_gets_no_stones()
    {
        _siege.Add<StonePile>().With("AmmoCount", 5);

        Start("Ranged", OrderKind.Man, SiegeObjectKind.Stones);

        _siege.Received.Should().BeEmpty();
        _messages.Should().Equal("Ranged: only the enemy has Stones");
    }

    [Fact]
    public void Troop_follows_the_ram_and_is_not_sent_twice()
    {
        var ram = AddRam();
        var place = _siege.LeadBy(ram, 0, 40);

        Start("Infantry", OrderKind.Man, SiegeObjectKind.Ram);
        Start("Infantry", OrderKind.Man, SiegeObjectKind.Ram);

        _siege.Received.Should().ContainSingle();
        Movement(Infantry).OrderEnum.Should().Be(MovementOrder.MovementOrderEnum.FollowEntity);
        (Movement(Infantry).TargetEntity == place).Should().BeTrue();
    }

    [Fact]
    public void Troop_sent_to_the_ram_by_the_game_still_follows_it_when_told_to()
    {
        var ram = AddRam();
        _siege.LeadBy(ram, 0, 40);
        Infantry.StartUsingMachine(ram, isPlayerOrder: true);

        Start("Infantry", OrderKind.Man, SiegeObjectKind.Ram);

        Movement(Infantry).OrderEnum.Should().Be(MovementOrder.MovementOrderEnum.FollowEntity);
        ram.UserFormations.Should().Equal(Infantry);
    }

    [Fact]
    public void Named_troop_pushes_the_ram_instead_of_the_one_sent_by_the_game()
    {
        var ram = AddRam();
        ram.SetForcedUse(true);
        _siege.LeadBy(ram, 0, 40);
        _siege.Battle.Archers.StartUsingMachine(ram, isPlayerOrder: true);

        Start("Infantry", OrderKind.Man, SiegeObjectKind.Ram);

        ram.UserFormations.Should().Equal(Infantry);
        ram.ForcedUse.Should().BeFalse("otherwise the game sends the nearest troop");
    }

    [Fact]
    public void Replaced_troop_stops_following_the_ram()
    {
        var ram = AddRam();
        _siege.LeadBy(ram, 0, 40);
        Start("Ranged", OrderKind.Man, SiegeObjectKind.Ram);

        Start("Infantry", OrderKind.Man, SiegeObjectKind.Ram);

        ram.UserFormations.Should().Equal(Infantry);
        var stop = _siege.Received.Single(order => order.ToString() == "SetOrder(StandYourGround)");
        stop.Formations.Should().Equal(_siege.Battle.Archers);
        stop.IsVoiced.Should().BeFalse("the player did not address this troop");
        Movement(Infantry).OrderEnum.Should().Be(MovementOrder.MovementOrderEnum.FollowEntity);
    }

    [Fact]
    public void Abandoned_ram_is_not_manned_by_the_game()
    {
        var ram = AddRam();
        ram.SetForcedUse(true);
        _siege.LeadBy(ram, 0, 40);
        Infantry.StartUsingMachine(ram, isPlayerOrder: true);

        Start("Infantry", OrderKind.Leave, SiegeObjectKind.Ram);

        ram.UserFormations.Should().BeEmpty();
        ram.ForcedUse.Should().BeFalse();
    }

    [Fact]
    public void Charging_troop_keeps_the_ladder()
    {
        var ladder = _siege.Add<SiegeLadder>();
        _siege.LeadBy(ladder, 0, 40);
        Infantry.Team.With("TeamAI", Internals.CreateWithoutEngine<TeamAISiegeAttacker>().With("_ladders", new MBList<SiegeLadder> { ladder }));
        Infantry.With("_movementOrder", MovementOrder.MovementOrderCharge);

        Start("Infantry", OrderKind.Man, SiegeObjectKind.Ladder);

        ladder.UserFormations.Should().Equal(new[] { Infantry }, "the end of the charge takes the troop away from its ladders");
        _siege.Received.Select(order => order.IsVoiced).Should().Equal(true, false);
    }

    [Fact]
    public void Troop_leaves_the_catapult_and_stops_following_it()
    {
        var catapult = AddWeapon<Mangonel>();
        _siege.LeadBy(catapult, 0, 40);
        Start("Infantry\",\"Ranged", OrderKind.Man, SiegeObjectKind.Catapult);

        Start("Infantry", OrderKind.Leave, SiegeObjectKind.Catapult);

        catapult.UserFormations.Should().Equal(_siege.Battle.Archers);
        _siege.Received.Last().ToString().Should().Be("SetOrder(StandYourGround)");
        _siege.Received.Last().Formations.Should().Equal(Infantry);
        _siege.Received.Last().IsIssuing.Should().BeTrue();
    }

    [Fact]
    public void Attacker_breaks_the_gate()
    {
        var gate = _siege.Add<CastleGate>().With("State", CastleGate.GateState.Closed);

        Start("Infantry", OrderKind.Destroy, SiegeObjectKind.Gate);

        VerifyAttacks(gate);
    }

    [Fact]
    public void Attack_on_the_gate_is_begun_anew_through_a_stop_because_the_game_ignores_the_same_order()
    {
        _siege.Add<CastleGate>().With("State", CastleGate.GateState.Closed);
        Start("Infantry", OrderKind.Destroy, SiegeObjectKind.Gate);
        var siege = _siege.Battle.Field.Siege!;
        var before = Infantry.AttackEntityOrderSecondaryDetachment;

        _siege.Battle.SelectSilently(Infantry);
        _siege.Battle.Orders.SetOrderWithOrderableObject(((SiegeMachine)Objects.Single()).Machine);
        Infantry.AttackEntityOrderSecondaryDetachment.Should().BeSameAs(before, "the game ignores the same order");

        siege.DestroyAnew(_siege.Battle.Field.CommandedTroops.Where(troop => troop.Number == 1).ToList(), Objects.Single());

        _siege.Received.Skip(2).Select(order => order.ToString()).Should().Equal("SetOrder(StandYourGround)", "SetOrderWithOrderableObject(AttackEntity)");
        _siege.Received.Skip(2).Should().OnlyContain(order => !order.IsVoiced, "the player has not given the order again");
        Movement(Infantry).OrderEnum.Should().Be(MovementOrder.MovementOrderEnum.AttackEntity);
        _siege.Received.Skip(2).Should().OnlyContain(order => order.IsIssuing, "own orders must not cancel the plan");
    }

    [Fact]
    public void Repeated_order_to_break_the_gate_really_begins_the_attack_anew()
    {
        var gate = _siege.Add<CastleGate>().With("State", CastleGate.GateState.Closed);
        Start("Infantry", OrderKind.Destroy, SiegeObjectKind.Gate);

        Start("Infantry\",\"Ranged", OrderKind.Destroy, SiegeObjectKind.Gate);

        _siege.Received.Skip(1).Select(order => order.ToString())
            .Should().Equal(["SetOrder(StandYourGround)", "SetOrderWithOrderableObject(AttackEntity)"], "the player repeats the order because the men stand idle, and the game ignores the same order");
        (Movement(Infantry).TargetEntity == gate.GameEntity).Should().BeTrue();
        var stop = _siege.Received[1];
        stop.Formations.Should().Equal(Infantry);
        stop.IsVoiced.Should().BeFalse("nobody has told the troop to stop");
        _siege.Received.Last().Formations.Should().Equal(Infantry, _siege.Battle.Archers);
        _siege.Received.Last().IsVoiced.Should().BeTrue();
    }

    [Fact]
    public void Strength_of_the_gate_is_read()
    {
        var gate = _siege.Add<CastleGate>();

        gate.DestructionComponent.With("_hitPoint", 70f);

        Objects.Single().Strength.Should().Be(70);
    }

    [Fact]
    public void Defender_breaks_the_ram()
    {
        _siege = new GameSiege(BattleSideEnum.Defender);
        var ram = _siege.Add<BatteringRam>();

        Start("Infantry", OrderKind.Destroy, SiegeObjectKind.Ram);

        VerifyAttacks(ram);
    }

    [Fact]
    public void Only_the_enemy_catapult_is_broken()
    {
        AddWeapon<Mangonel>(0, 5);
        var hostile = AddWeapon<Mangonel>(0, 200, BattleSideEnum.Defender);

        Start("Infantry", OrderKind.Destroy, SiegeObjectKind.Catapult);

        VerifyAttacks(hostile);
    }

    [Theory]
    [InlineData(OrderKind.CloseGate, CastleGate.GateState.Open)]
    [InlineData(OrderKind.OpenGate, CastleGate.GateState.Closed)]
    public void Defender_goes_to_switch_the_gate_only_once(OrderKind order, CastleGate.GateState state)
    {
        _siege = new GameSiege(BattleSideEnum.Defender);
        var gate = _siege.Add<CastleGate>().With("State", state);

        Start("Infantry", order);
        Start("Infantry", order);

        gate.UserFormations.Should().Equal(Infantry);
        _siege.Received.Should().ContainSingle();
    }

    [Fact]
    public void Troop_on_its_way_to_open_the_gate_is_called_off()
    {
        _siege = new GameSiege(BattleSideEnum.Defender);
        var gate = _siege.Add<CastleGate>().With("State", CastleGate.GateState.Closed);
        Start("Infantry", OrderKind.OpenGate);

        Start("Infantry", OrderKind.CloseGate);

        gate.UserFormations.Should().BeEmpty();
        _messages.Should().BeEmpty();
    }

    [Fact]
    public void Defender_guards_the_gate_from_inside_and_the_ladder_from_the_wall()
    {
        _siege = new GameSiege(BattleSideEnum.Defender);
        _siege.Add<CastleGate>().With("_defenseWaitFrame", GameSiege.FrameAt(1, 60, 5));
        _siege.Add<SiegeLadder>().With("_targetWallSegment", Internals.CreateWithoutEngine<WallSegment>().With("MiddleFrame", GameSiege.FrameAt(30, 55, 12)));

        Objects.Select(found => (found.GuardPoint.Position, found.GuardPoint.Height)).Should().Equal(
            (new FieldVector(1, 60), 5f),
            (new FieldVector(30, 55), 12f));
    }

    [Fact]
    public void Attacker_stands_in_front_of_the_gate_and_near_the_machines()
    {
        _siege.Add<CastleGate>(0, 50);
        _siege.LeadBy(AddRam(5, 20), 5, 15);
        _siege.Add<SiegeLadder>(30, 48);

        Objects.Select(found => found.GuardPoint.Position).Should().Equal(new FieldVector(0, 40), new FieldVector(5, 15), new FieldVector(30, 48));
    }

    [Fact]
    public void Guard_is_a_march_to_the_object()
    {
        _siege.Add<SiegeLadder>(30, 48);

        Start("Infantry", OrderKind.Guard, SiegeObjectKind.Ladder);

        var received = _siege.Received.Should().ContainSingle().Subject;
        received.Method.Should().Be(nameof(OrderController.SetOrderWithTwoPositions));
        received.Points.Should().OnlyContain(point => point == new Vec2(30, 48));
    }

    [Fact]
    public void Part_of_a_machine_under_the_crosshair_stands_for_the_whole_machine()
    {
        _siege.Add<SiegeTower>();
        var ram = _siege.Add<BatteringRam>();

        var found = ((MissionSiege)_siege.Battle.Field.Siege!).Find(_siege.AddPartOf(ram), null);

        ((SiegeMachine)found!).Machine.Should().BeSameAs(ram);
    }

    [Theory]
    [InlineData(BattleSideEnum.Attacker, CastleGate.GateState.Open, CastleGate.GateState.Closed, true)]
    [InlineData(BattleSideEnum.Attacker, CastleGate.GateState.Closed, CastleGate.GateState.Closed, false)]
    [InlineData(BattleSideEnum.Attacker, CastleGate.GateState.Open, CastleGate.GateState.Open, false)]
    [InlineData(BattleSideEnum.Defender, CastleGate.GateState.Open, CastleGate.GateState.Closed, false)]
    public void Inner_gate_stops_the_attacker_behind_the_open_outer_one(BattleSideEnum side, CastleGate.GateState outer, CastleGate.GateState inner, bool isStopped)
    {
        _siege = new GameSiege(side);
        var gate = _siege.CreateGate(inner);
        Infantry.Team.With("TeamAI", Internals.CreateWithoutEngine<TeamAISiegeAttacker>().With("OuterGate", _siege.CreateGate(outer)).With("InnerGate", gate));

        var found = _siege.Battle.Field.Siege!.ClosedInnerGate;

        (found as SiegeMachine)?.Machine.Should().BeSameAs(gate);
        (found is not null).Should().Be(isStopped);
    }

    [Fact]
    public void Target_is_marked_for_the_guns_of_the_game()
    {
        var ram = AddRam();
        var siege = _siege.Battle.Field.Siege!;

        siege.Mark(Objects.Single());
        GameSiege.TagsOf(ram).Should().Equal(RangedSiegeWeaponAi.ForceTargetEntityTag);

        siege.Unmark(Objects.Single());
        GameSiege.TagsOf(ram).Should().BeEmpty();
    }

    [Fact]
    public void Gun_without_a_crew_reaches_nothing()
    {
        _siege = new GameSiege(BattleSideEnum.Defender);
        AddWeapon<Mangonel>(side: BattleSideEnum.Defender);
        AddWeapon<Ballista>(side: BattleSideEnum.Attacker);
        AddRam();
        var siege = _siege.Battle.Field.Siege!;

        siege.GunsReaching(Objects.Single(target => target.Kind == SiegeObjectKind.Ram)).Should().BeEmpty();
    }

    [Fact]
    public void Castle_without_an_inner_gate_does_not_stop_the_attacker()
    {
        Infantry.Team.With("TeamAI", Internals.CreateWithoutEngine<TeamAISiegeAttacker>().With("OuterGate", _siege.CreateGate(CastleGate.GateState.Open)));

        _siege.Battle.Field.Siege!.ClosedInnerGate.Should().BeNull();
    }

    private IReadOnlyList<ISiegeObject> Objects => _siege.Battle.Field.Siege!.Objects;

    private Formation Infantry => _siege.Battle.Infantry;

    private static MovementOrder Movement(Formation formation) => formation.GetReadonlyMovementOrderReference();

    private BatteringRam AddRam(float x = 0, float y = 50) =>
        _siege.Add<BatteringRam>(x, y).With("_gate", _siege.CreateGate(CastleGate.GateState.Closed));

    private T AddWeapon<T>(float x = 0, float y = 50, BattleSideEnum side = BattleSideEnum.Attacker)
        where T : RangedSiegeWeapon => _siege.Add<T>(x, y).With("DefaultSide", side);

    private void VerifyAttacks(UsableMachine target)
    {
        var received = _siege.Received.Should().ContainSingle().Subject;
        received.Object.Should().BeSameAs(target);
        received.Formations.Should().Equal(Infantry);
        Movement(Infantry).OrderEnum.Should().Be(MovementOrder.MovementOrderEnum.AttackEntity);
        (Movement(Infantry).TargetEntity == target.GameEntity).Should().BeTrue();
        _messages.Should().BeEmpty();
    }

    private void Start(string formation, OrderKind order, SiegeObjectKind? kind = null, string? side = null)
    {
        var place = side is null ? "" : $",\"side\":\"{side}\"";
        var siegeObject = kind is null ? "" : $",\"object\":{{\"kind\":\"{kind}\"{place}}}";
        var plan = $"{{\"groups\":[{{\"formations\":[\"{formation}\"],\"steps\":[{{\"order\":\"{order}\"{siegeObject}}}]}}]}}";
        new PlanExecutor(_siege.Battle.Field, _messages.Add).Start(VoicePlan.Parse(plan), null, 0);
    }
}

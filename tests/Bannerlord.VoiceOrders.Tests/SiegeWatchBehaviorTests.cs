using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using Bannerlord.VoiceOrders.Core.Sieges;
using Bannerlord.VoiceOrders.Sieges;
using FluentAssertions;
using TaleWorlds.Core;
using TaleWorlds.DotNet;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using Xunit;
using Debug = TaleWorlds.Library.Debug;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class SiegeWatchBehaviorTests : IDisposable
{
    private const int LadderFace = 77;
    private const float WayOfEngine = 100;
    private static readonly Vec3 Foot = new(0, 30);

    private readonly GameBattle _battle = new();
    private readonly List<string> _journal = new();
    private readonly List<string> _log = new();
    private readonly List<IntPtr> _memory = new();
    private readonly MBList<MissionObject> _objects = new();
    private readonly HashSet<UsableMachine> _abandoned = new();
    private readonly SiegeWatchBehavior _behavior;
    private bool _isMachineVisible = true;
    private int _manAction;
    private int _face;
    private float _time = 100;

    public SiegeWatchBehaviorTests()
    {
        Debug.DebugManager = (IDebugManager)Stub.Of(typeof(IDebugManager), new()
        {
            ["Print"] = call =>
            {
                _journal.Add((string)call[0]!);
                return null;
            }
        });
        var engine = typeof(Scene).Assembly.GetType("TaleWorlds.Engine.EngineApplicationInterface", true);
        Internals.SetStatic(engine, "IGameEntity", Stub.Of(Internals.TypeOfField(engine, "IGameEntity"), new()
        {
            ["IsVisibleIncludeParents"] = _ => _isMachineVisible,
            ["GetScriptComponentCount"] = _ => 0,
            ["GetChildCount"] = _ => 0,
            ["GetGlobalFrame"] = call =>
            {
                call[1] = new MatrixFrame(Mat3.Identity, Foot);
                return null;
            }
        }));
        Internals.SetStatic(engine, "IPath", Stub.Of(Internals.TypeOfField(engine, "IPath"), new() { ["GetTotalLength"] = _ => WayOfEngine }));
        Internals.SetStatic(typeof(MBAPI), "IMBAgent", Stub.Of(Internals.TypeOfField(typeof(MBAPI), "IMBAgent"), new()
        {
            ["GetCurrentActionType"] = _ => _manAction,
            ["GetCurrentNavigationFaceId"] = _ => _face
        }));

        Internals.SetStatic(typeof(Managed), "_moduleTypes", new Dictionary<string, Type>());

        _battle.LetThePlayerCommand();
        _battle.Mission.PlayerTeam.With("Side", BattleSideEnum.Attacker);
        _battle.Mission
            .With("MissionTeamAIType", Mission.MissionTeamAITypeEnum.Siege)
            .With("_activeMissionObjects", _objects);
        foreach (var formation in _battle.Mission.PlayerTeam.FormationsIncludingEmpty.Concat([_battle.Enemy]))
        {
            Embody(formation);
        }

        _behavior = new SiegeWatchBehavior(_abandoned.Contains).With("<Mission>k__BackingField", _battle.Mission);
    }

    public void Dispose() => _memory.ForEach(Marshal.FreeHGlobal);

    [Fact]
    public void Standing_attackers_get_into_the_game_log()
    {
        Command(_battle.Infantry, MovementOrder.MovementOrderCharge);

        Wait(15);

        Jams().Should().ContainSingle().Which.Should()
            .StartWith("Voice Orders siege: ").And.Contain(nameof(JamCause.TroopStands)).And.Contain("Infantry (group 1)").And.Contain("10 men");
    }

    [Fact]
    public void Shooting_men_are_not_jammed()
    {
        Command(_battle.Archers, MovementOrder.MovementOrderCharge);
        _manAction = (int)Agent.ActionCodeType.ReadyRanged;

        Wait(30);

        Jams().Should().BeEmpty();
    }

    [Fact]
    public void Queue_at_a_ladder_is_noticed()
    {
        AddLadder(SiegeLadder.LadderState.OnWall);
        Command(_battle.Infantry, MovementOrder.MovementOrderCharge);
        foreach (var man in _battle.Infantry.DetachedUnits.Take(7))
        {
            Place(man, Foot).With("IsInLadderQueue", true);
        }

        Wait(10);

        Jams().Should().ContainSingle().Which.Should().Contain(nameof(JamCause.LadderQueueStands)).And.Contain("Left ladder 1 (0, 30)").And.Contain("queue 7");
    }

    [Fact]
    public void Men_on_the_ladder_are_told_by_the_ground_under_them()
    {
        AddLadder(SiegeLadder.LadderState.OnWall);
        Command(_battle.Infantry, MovementOrder.MovementOrderCharge);
        var men = _battle.Infantry.DetachedUnits.ToList();
        men.Take(7).ToList().ForEach(man => Place(man, Foot).With("IsInLadderQueue", true));
        men.Skip(7).ToList().ForEach(man => Place(man, Foot + new Vec3(0, 1, 5)));
        _face = LadderFace;

        Wait(10);

        Jams().Should().ContainSingle().Which.Should().Contain(nameof(JamCause.LadderTopBlocked)).And.Contain("on the ladder 1", "one man is known to the stub");
    }

    [Theory]
    [InlineData(SiegeLadder.LadderState.OnLand, true)]
    [InlineData(SiegeLadder.LadderState.BeingRaisedStopped, true)]
    [InlineData(SiegeLadder.LadderState.BeingRaised, false)]
    public void Ladder_that_nobody_raises_is_noticed(SiegeLadder.LadderState state, bool isJam)
    {
        AddLadder(state);
        Command(_battle.Infantry, MovementOrder.MovementOrderCharge);
        foreach (var man in _battle.Infantry.DetachedUnits)
        {
            Place(man, Foot);
        }

        Wait(30);

        Jams().Any(line => line.Contains(nameof(JamCause.LadderLiesOnGround))).Should().Be(isJam);
    }

    [Theory]
    [InlineData("tower", 40, "EngineStandsOnTheWay", "Left tower 1")]
    [InlineData("tower", 100, "TowerRampClosed", "Left tower 1")]
    [InlineData("ram", 40, "EngineStandsOnTheWay", "Left ram 1")]
    [InlineData("ram", 100, "RamDoesNotStrike", "Left ram 1")]
    public void Engine_left_by_its_troop_is_noticed(string kind, float travelled, string cause, string place)
    {
        AssignTo(_battle.Infantry, AddEngine(kind, travelled));

        Wait(10);

        Jams().Should().ContainSingle().Which.Should().Contain(cause).And.Contain(place).And.Contain("Infantry (group 1)");
    }

    [Theory]
    [InlineData("tower", "abandoned")]
    [InlineData("ram", "abandoned")]
    [InlineData("tower", "enemy near")]
    [InlineData("ram", "enemy near")]
    [InlineData("tower", "hidden")]
    [InlineData("ram", "hidden")]
    [InlineData("tower", "pushed")]
    [InlineData("ram", "pushed")]
    [InlineData("tower", "open")]
    [InlineData("ram", "open")]
    public void Engine_that_stands_for_a_reason_is_left_alone(string kind, string reason)
    {
        var engine = AddEngine(kind, reason == "open" ? WayOfEngine : 40);
        AssignTo(_battle.Infantry, engine);
        switch (reason)
        {
            case "abandoned":
                _abandoned.Add(engine);
                break;
            case "enemy near":
                engine.With("IsDisabledForAttackerAIDueToEnemyInRange", new QueryData<bool>(() => true, 1));
                break;
            case "hidden":
                _isMachineVisible = false;
                break;
            case "pushed":
                engine.With("StandingPoints", new MBList<StandingPoint> { Occupied() });
                break;
            default:
                Open(engine);
                break;
        }

        Wait(30);

        _journal.Should().ContainSingle("only the start of the watch is written").Which.Should().Contain($"{kind}s 1");
    }

    [Fact]
    public void Order_ends_the_jam_and_is_named_as_the_reason()
    {
        Command(_battle.Infantry, MovementOrder.MovementOrderCharge);
        Wait(15);

        TellAboutOrderTo(_battle.Infantry);
        Command(_battle.Infantry, MovementOrder.MovementOrderStop);
        Wait(3);

        Jams().Should().HaveCount(2);
        Jams()[1].Should().Contain("after an order");
    }

    [Fact]
    public void Troop_that_does_not_strike_the_gate_is_noticed()
    {
        var gate = Gate(CastleGate.GateState.Closed)
            .With("_gameEntity", Entity())
            .With("DestructionComponent", Internals.CreateWithoutEngine<DestructableComponent>().With("_hitPoint", 500f));
        _objects.Add(gate);
        object order = default(MovementOrder);
        typeof(MovementOrder).GetField(nameof(MovementOrder.OrderEnum)).SetValue(order, MovementOrder.MovementOrderEnum.AttackEntity);
        typeof(MovementOrder).GetField(nameof(MovementOrder.TargetEntity)).SetValue(order, Internals.CreateWithoutEngine<GameEntity>().With("Pointer", new UIntPtr(1)));
        Command(_battle.Infantry, (MovementOrder)order);

        Wait(10);

        Jams().Should().ContainSingle().Which.Should().Contain(nameof(JamCause.GateNotStruck)).And.Contain("30 m away").And.Contain("strength 500");
    }

    [Fact]
    public void Watching_gives_no_orders()
    {
        AddLadder(SiegeLadder.LadderState.OnWall);
        Command(_battle.Infantry, MovementOrder.MovementOrderCharge);
        _battle.Orders.Received.Clear();

        Wait(60);

        _battle.Orders.Received.Should().BeEmpty();
    }

    [Theory]
    [InlineData(Mission.MissionTeamAITypeEnum.FieldBattle, MissionMode.Battle)]
    [InlineData(Mission.MissionTeamAITypeEnum.Siege, MissionMode.Deployment)]
    public void Only_a_running_siege_is_watched(Mission.MissionTeamAITypeEnum battle, MissionMode mode)
    {
        _battle.Mission.With("MissionTeamAIType", battle).With("_missionMode", mode);
        Command(_battle.Infantry, MovementOrder.MovementOrderCharge);

        Wait(30);
        _behavior.OnRemoveBehavior();

        _journal.Should().BeEmpty();
    }

    [Fact]
    public void Battle_is_looked_at_once_a_second()
    {
        for (var frame = 0; frame < 600; frame++)
        {
            _battle.SetTime(_time + frame / 60f);
            _behavior.OnMissionTick(1 / 60f);
        }

        _behavior.OnRemoveBehavior();
        _behavior.OnRemoveBehavior();

        _journal.Should().HaveCount(2);
        _journal[1].Should().Contain("finished, 10 looks");
    }

    [Fact]
    public void Failure_is_written_once_and_stops_the_watch()
    {
        _battle.Mission.With("_activeMissionObjects", null);

        Wait(10);

        _journal.Should().ContainSingle().Which.Should().Contain("stopped after a failure");
    }

    private List<string> Jams() => _journal.Where(line => line.Contains(" JAM ") || line.Contains(" END ")).ToList();

    private void Command(Formation formation, MovementOrder order) => formation.With("_movementOrder", order);

    private void TellAboutOrderTo(Formation formation)
    {
        var listeners = (OnOrderIssuedDelegate)typeof(OrderController)
            .GetField(nameof(OrderController.OnOrderIssued), BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(_battle.Orders);
        listeners(OrderType.StandYourGround, new MBList<Formation> { formation }, _battle.Orders);
    }

    private void Wait(int seconds)
    {
        for (var second = 0; second < seconds; second++)
        {
            _battle.SetTime(_time++);
            _behavior.OnMissionTick(1);
        }
    }

    private void AddLadder(SiegeLadder.LadderState state) =>
        _objects.Add(Internals.CreateWithoutEngine<SiegeLadder>()
            .With("_state", state)
            .With("WeaponSide", FormationAI.BehaviorSide.Left)
            .With("OnWallNavMeshId", LadderFace)
            .With("_userFormations", new MBList<Formation>())
            .With("StandingPoints", new MBList<StandingPoint>()));

    private SiegeWeapon AddEngine(string kind, float travelled)
    {
        var tracker = Internals.CreateWithoutEngine<PathTracker>()
            .With("_path", Internals.CreateWithoutEngine<Path>())
            .With("TotalDistanceTraveled", travelled);
        SiegeWeapon engine = kind == "tower" ? Internals.CreateWithoutEngine<SiegeTower>() : Internals.CreateWithoutEngine<BatteringRam>().With("_gate", Gate(CastleGate.GateState.Closed));
        engine
            .With("_gameEntity", Entity())
            .With("MovementComponent", Internals.CreateWithoutEngine<SiegeWeaponMovementComponent>().With("_pathTracker", tracker))
            .With("_hasArrivedAtTarget", travelled >= WayOfEngine)
            .With(kind == "tower" ? "WeaponSide" : "_weaponSide", FormationAI.BehaviorSide.Left)
            .With("EnemyRangeToStopUsing", 5f)
            .With("IsDisabledForAttackerAIDueToEnemyInRange", new QueryData<bool>(() => false, 1))
            .With("_userFormations", new MBList<Formation>())
            .With("StandingPoints", new MBList<StandingPoint>());
        _objects.Add(engine);
        return engine;
    }

    private static object Entity() =>
        Activator.CreateInstance(typeof(WeakGameEntity), BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { new UIntPtr(1) }, null);

    private static CastleGate Gate(CastleGate.GateState state) => Internals.CreateWithoutEngine<CastleGate>().With("State", state);

    private static void Open(SiegeWeapon engine)
    {
        if (engine is SiegeTower)
        {
            engine.With("_state", SiegeTower.GateState.Open);
        }
        else
        {
            engine.With("_gate", Gate(CastleGate.GateState.Open));
        }
    }

    private StandingPoint Occupied() =>
        Internals.CreateWithoutEngine<StandingPoint>().With("_userAgent", _battle.Infantry.DetachedUnits[0]);

    private void AssignTo(Formation formation, SiegeWeapon engine)
    {
        object order = default(MovementOrder);
        typeof(MovementOrder).GetField(nameof(MovementOrder.OrderEnum)).SetValue(order, MovementOrder.MovementOrderEnum.FollowEntity);
        Command(formation, (MovementOrder)order);
        engine.With("_userFormations", new MBList<Formation> { formation });
    }

    private void Embody(Formation formation)
    {
        formation.QuerySystem.With("_insideCastleUnitCountIncludingUnpositioned", new QueryData<int>(() => 0, 3));
        foreach (var man in formation.DetachedUnits)
        {
            Place(man, new Vec3(0, 0))
                .With("LastRangedHitTime", float.MinValue)
                .With("_statePointer", Allocate(BitConverter.GetBytes((int)AgentState.Active)))
                .With("_controllerTypePointer", Allocate(BitConverter.GetBytes((int)AgentControllerType.AI)));
        }
    }

    private Agent Place(Agent man, Vec3 position) =>
        man.With("_positionPointer", Allocate(new[] { position.x, position.y, position.z, position.w }.SelectMany(BitConverter.GetBytes).ToArray()));

    private UIntPtr Allocate(byte[] bytes)
    {
        var memory = Marshal.AllocHGlobal(bytes.Length);
        _memory.Add(memory);
        Marshal.Copy(bytes, 0, memory, bytes.Length);
        return new UIntPtr((ulong)memory.ToInt64());
    }
}

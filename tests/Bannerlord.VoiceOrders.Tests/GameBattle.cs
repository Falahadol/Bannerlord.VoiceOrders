using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using TaleWorlds.Core;
using TaleWorlds.DotNet;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders.Tests;

internal sealed class GameBattle
{
    public const float HalfField = 500;

    private static readonly UIntPtr NoController = AllocateState((int)AgentControllerType.None);

    private readonly Mission _mission = Internals.CreateWithoutEngine<Mission>();
    private readonly Agent _player = Internals.CreateWithoutEngine<Agent>().With("_name", new TextObject("Player"));
    private readonly Team _ownTeam;
    private readonly Team _enemyTeam;
    private readonly Dictionary<Formation, Formation> _simulationFormations = new();

    static GameBattle()
    {
        var library = typeof(NativeObject).Assembly.GetType("TaleWorlds.DotNet.LibraryApplicationInterface", true);
        StubEngine(library, "IManaged", new() { ["GetClassTypeDefinitionCount"] = _ => 0, ["IncreaseReferenceCount"] = _ => null });
        StubEngine("IMBAnimation", new() { ["GetActionCodeWithName"] = _ => 0 });
        StubEngine("IMBTeam", new() { ["IsEnemy"] = call => !Equals(call[1], call[2]) });
        StubEngine("IMBMission", new()
        {
            ["GetCameraFrame"] = _ => MatrixFrame.Identity,
            ["SetRandomDecideTimeOfAgents"] = _ => null,
            ["IsPositionInsideBoundaries"] = call => IsInside((Vec2)call[1]!),
            ["GetClosestBoundaryPosition"] = call => Clamp((Vec2)call[1]!)
        });
        var engine = typeof(Scene).Assembly.GetType("TaleWorlds.Engine.EngineApplicationInterface", true);
        StubEngine(engine, "IScene", new() { ["RayCastForClosestEntityOrTerrain"] = _ => false });
    }

    public GameBattle()
    {
        ListenToTheGame();
        _ownTeam = CreateTeam(0);
        _enemyTeam = CreateTeam(1);
        Orders = Internals.CreateWithoutEngine<RecordingOrderController>()
            .With("_mission", _mission)
            .With("Team", _ownTeam)
            .With("Owner", _player)
            .With("_selectedFormations", new MBList<Formation>())
            .With("simulationFormations", _simulationFormations)
            .With("_gesturesEnabled", true)
            .With("Received", new List<GameOrder>());
        _ownTeam.With("_orderControllers", new List<OrderController> { Orders, Orders });

        var teams = Internals.CreateWithoutEngine<Mission.TeamCollection>();
        typeof(List<Team>).GetConstructor(Type.EmptyTypes)!.Invoke(teams, null);
        ((List<Team>)teams).AddRange(new[] { _ownTeam, _enemyTeam });
        teams.With("_playerTeam", _ownTeam);
        Internals.SetStatic(typeof(Mission), "_current", _mission);
        _mission.With("Scene", Internals.CreateWithoutEngine<Scene>()).With("Teams", teams).With("_mainAgent", _player);

        StandAt(0, 0);

        Infantry = AddOwn(FormationClass.Infantry, 0, 0);
        Archers = AddOwn(FormationClass.Ranged, 0, -20);
        Cavalry = AddOwn(FormationClass.Cavalry, -60, 0);
        HorseArchers = AddOwn(FormationClass.HorseArcher, 60, 0);
        Enemy = AddTo(_enemyTeam, FormationClass.Infantry, 0, 300);
        Field = new MissionBattlefield(_mission);
        Orders.With("IsIssuing", () => Field.IsIssuing);
    }

    public MissionBattlefield Field { get; }

    public RecordingOrderController Orders { get; }

    public Mission Mission => _mission;

    public Agent Player => _player;

    public Formation Infantry { get; }

    public Formation Archers { get; }

    public Formation Cavalry { get; }

    public Formation HorseArchers { get; }

    public Formation Enemy { get; }

    public List<string> RejectedByGame { get; } = new();

    public Formation AddOwn(FormationClass formationClass, float x, float y, int units = 10, bool isCommanded = true) =>
        AddTo(_ownTeam, formationClass, x, y, units).With("_playerOwner", isCommanded ? _player : null);

    public void LetThePlayerCommand()
    {
        _player.With("_statePointer", AllocateState((int)AgentState.Active));
        _ownTeam.With("IsPlayerGeneral", true);
        _mission.With("MissionTeamAIType", Mission.MissionTeamAITypeEnum.FieldBattle);
    }

    public void SetTime(float seconds) => _mission.With("_cachedMissionTime", seconds);

    public void StandAt(float x, float y) => _player.With("_positionPointer", AllocatePosition(x, y));

    public void FollowThePlayer(Formation followers) =>
        followers.With("_movementOrder", ((object)default(MovementOrder)).With("OrderEnum", MovementOrder.MovementOrderEnum.Follow).With("_targetAgent", _player));

    public void Shoot(Formation shooters, float shareOfUnits) => shooters.QuerySystem.With("_makingRangedAttackRatio", new QueryData<float>(() => shareOfUnits, 1));

    public void HitInMelee(Formation attackers) => attackers.DetachedUnits[0].With("LastMeleeHitTime", _mission.CurrentTime);

    public void SelectSilently(params Formation[] formations)
    {
        var gestures = Orders.BackupAndDisableGesturesEnabled();
        foreach (var formation in formations)
        {
            Orders.SelectFormation(formation);
        }

        Orders.RestoreGesturesEnabled(gestures);
    }

    private Formation AddTo(Team team, FormationClass formationClass, float x, float y, int units = 10)
    {
        var position = new Vec2(x, y);
        var men = new MBList<Agent>();
        men.AddRange(Enumerable.Range(0, units).Select(_ => Internals.CreateWithoutEngine<Agent>().With("_health", 100f).With("LastMeleeHitTime", float.MinValue).With("_controllerTypePointer", NoController)));
        var formation = Internals.CreateWithoutEngine<Formation>()
            .With("Team", team)
            .With("Index", team.FormationsIncludingEmpty.Count)
            .With("FormationIndex", formationClass)
            .With("_logicalClass", formationClass)
            .With("_detachedUnits", men)
            .With("_looseDetachedUnits", new MBList<Agent>())
            .With("_arrangement", Stub.Of(typeof(IFormationArrangement), new()
            {
                ["get_UnitCount"] = _ => 0,
                ["get_Width"] = _ => 20f,
                ["get_Depth"] = _ => 4f,
                ["GetAllUnits"] = _ => new MBList<IFormationUnit>()
            }))
            .With("QuerySystem", Internals.CreateWithoutEngine<FormationQuerySystem>().With("_missileRangeAdjusted", new QueryData<float>(() => 0, 1)).With("_makingRangedAttackRatio", new QueryData<float>(() => 0, 1)))
            .With("CachedAveragePosition", position)
            .With("CachedMedianPosition", new WorldPosition(null, UIntPtr.Zero, new Vec3(x, y), true))
            .With("_orderPosition", new WorldPosition(null, UIntPtr.Zero, new Vec3(x, y), true))
            .With("Direction", new Vec2(0, 1))
            .With("FacingOrder", FacingOrder.FacingOrderLookAtEnemy);
        _simulationFormations.Add(formation, formation);
        team.FormationsIncludingEmpty.Add(formation);
        team.FormationsIncludingSpecialAndEmpty.Add(formation);
        return formation;
    }

    private Team CreateTeam(int index) =>
        Internals.CreateWithoutEngine<Team>()
            .With("MBTeam", Activator.CreateInstance(typeof(MBTeam), System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new object[] { _mission, index }, null))
            .With("FormationsIncludingEmpty", new MBList<Formation>())
            .With("FormationsIncludingSpecialAndEmpty", new MBList<Formation>());

    private void ListenToTheGame() =>
        Debug.DebugManager = (IDebugManager)Stub.Of(typeof(IDebugManager), new()
        {
            ["Print"] = _ => null,
            ["Assert"] = call =>
            {
                if (((string)call[3]!).StartsWith(nameof(OrderController.SetOrder), StringComparison.Ordinal))
                {
                    RejectedByGame.Add($"{call[3]}: {call[1]}");
                }

                return null;
            }
        });

    private static void StubEngine(string name, Dictionary<string, Func<object?[], object?>> answers) =>
        StubEngine(typeof(MBAPI), name, answers);

    internal static void StubEngine(Type owner, string name, Dictionary<string, Func<object?[], object?>> answers) =>
        Internals.SetStatic(owner, name, Stub.Of(Internals.TypeOfField(owner, name), answers));

    private static UIntPtr AllocateState(int value)
    {
        var state = Marshal.AllocHGlobal(sizeof(int));
        Marshal.WriteInt32(state, value);
        return new UIntPtr((ulong)state.ToInt64());
    }

    private static UIntPtr AllocatePosition(float x, float y)
    {
        var position = Marshal.AllocHGlobal(Marshal.SizeOf<Vec3>());
        Marshal.StructureToPtr(new Vec3(x, y), position, false);
        return new UIntPtr((ulong)position.ToInt64());
    }

    private static bool IsInside(Vec2 point) => Math.Abs(point.x) <= HalfField && Math.Abs(point.y) <= HalfField;

    private static Vec2 Clamp(Vec2 point) =>
        new(Math.Max(-HalfField, Math.Min(HalfField, point.x)), Math.Max(-HalfField, Math.Min(HalfField, point.y)));
}

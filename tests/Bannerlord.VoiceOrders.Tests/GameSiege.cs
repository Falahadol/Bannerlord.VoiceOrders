using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.DotNet;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders.Tests;

internal sealed class GameSiege
{
    private static readonly Dictionary<UIntPtr, EntityState> Entities = new();

    private readonly GameBattle _battle;
    private readonly Team _team;
    private readonly MBList<MissionObject> _objects = new();

    static GameSiege()
    {
        Internals.SetStatic(typeof(Managed), "_moduleTypes", new Dictionary<string, Type>());
        GameBattle.StubEngine(typeof(Scene).Assembly.GetType("TaleWorlds.Engine.EngineApplicationInterface", true), "IGameEntity", new()
        {
            ["GetScriptComponentCount"] = _ => 0,
            ["IsVisibleIncludeParents"] = call => Entities[(UIntPtr)call[0]!].IsVisible,
            ["AddTag"] = call => Entities[(UIntPtr)call[0]!].Tags.Add((string)call[1]!),
            ["RemoveTag"] = call => Entities[(UIntPtr)call[0]!].Tags.Remove((string)call[1]!),
            ["GetParentPointer"] = call => Entities[(UIntPtr)call[0]!].Parent,
            ["GetGlobalFrame"] = call => call[1] = new MatrixFrame(Mat3.Identity, Entities[(UIntPtr)call[0]!].Place)
        });
    }

    public GameSiege(BattleSideEnum side, Mission.MissionTeamAITypeEnum mission = Mission.MissionTeamAITypeEnum.Siege)
    {
        _battle = new GameBattle();
        _team = _battle.Infantry.Team;
        _team.With("Side", side).With("DetachmentManager", new DetachmentManager(_team));
        _battle.Mission.With("MissionTeamAIType", mission).With("_activeMissionObjects", _objects);
        Direct(new Vec3(0, -100), new Vec3(0, 100));
        ArrangeTroops();
    }

    public GameBattle Battle => _battle;

    public IReadOnlyList<GameOrder> Received => _battle.Orders.Received;

    public static void Direct(Vec3 attackers, Vec3 defenders) =>
        typeof(TeamAISiegeComponent).GetProperty(nameof(TeamAISiegeComponent.QuerySystem))!.GetSetMethod(true).Invoke(
            null,
            new object[] { Internals.CreateWithoutEngine<SiegeQuerySystem>().With("MiddleAttackerOrigin", attackers).With("MidDefenderOrigin", defenders) });

    public static void ForgetDirection() =>
        typeof(TeamAISiegeComponent).GetProperty(nameof(TeamAISiegeComponent.QuerySystem))!.GetSetMethod(true).Invoke(null, new object?[] { null });

    public static WorldFrame FrameAt(float x, float y, float z) => new(Mat3.Identity, new WorldPosition(null, UIntPtr.Zero, new Vec3(x, y, z), true));

    public T Add<T>(float x = 0, float y = 50, bool isDestroyed = false)
        where T : UsableMachine
    {
        var machine = Create<T>(x, y, isDestroyed);
        _objects.Add(machine);
        return machine;
    }

    public CastleGate CreateGate(CastleGate.GateState state) => Create<CastleGate>(0, 0, false).With("State", state);

    private static T Create<T>(float x, float y, bool isDestroyed)
        where T : UsableMachine =>
        Internals.CreateWithoutEngine<T>()
            .With("_userFormations", new MBList<Formation>())
            .With("StandingPoints", new MBList<StandingPoint>())
            .With("DestructionComponent", Internals.CreateWithoutEngine<DestructableComponent>().With("_hitPoint", isDestroyed ? 0f : 100f))
            .With("_gameEntity", AddEntity(x, y));

    public GameEntity LeadBy(UsableMachine machine, float x, float y)
    {
        var place = Internals.CreateWithoutEngine<GameEntity>().With("Pointer", AddEntity(x, y).Pointer);
        machine.With("ActiveWaitStandingPoint", place);
        return place;
    }

    public static IReadOnlyCollection<string> TagsOf(UsableMachine machine) => Entities[machine.GameEntity.Pointer].Tags;

    public void Hide(UsableMachine machine) => Entities[machine.GameEntity.Pointer].IsVisible = false;

    public WeakGameEntity AddPartOf(UsableMachine machine)
    {
        var part = AddEntity(0, 0);
        Entities[part.Pointer].Parent = machine.GameEntity.Pointer;
        return part;
    }

    private void ArrangeTroops()
    {
        foreach (var formation in _team.FormationsIncludingEmpty)
        {
            formation
                .With("_detachments", new MBList<IDetachment>())
                .With("_movementOrder", MovementOrder.MovementOrderStop);
        }
    }

    private static WeakGameEntity AddEntity(float x, float y)
    {
        var pointer = new UIntPtr((uint)Entities.Count + 1);
        Entities.Add(pointer, new EntityState { Place = new Vec3(x, y, 3) });
        return (WeakGameEntity)Activator.CreateInstance(
            typeof(WeakGameEntity),
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
            null,
            new object[] { pointer },
            null);
    }

    private sealed class EntityState
    {
        public Vec3 Place { get; set; }

        public bool IsVisible { get; set; } = true;

        public UIntPtr Parent { get; set; }

        public HashSet<string> Tags { get; } = new();
    }
}

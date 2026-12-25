using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Sieges;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders.Sieges;

internal sealed class WatchedPassage
{
    private const float ClimbingRadius = 15;
    private const float FootRadius = 5;
    private const float TopRadius = 10;
    private const float WaitingRadius = 20;
    private const float FootHeight = 2;
    private const float TopHeight = 3;

    private readonly UsableMachine _machine;
    private readonly Func<bool> _isUp;
    private readonly Func<bool> _isMoving;
    private readonly LadderQueueManager? _queue;
    private readonly HashSet<int> _climbingFaces;
    private Vec3 _foot;

    private WatchedPassage(string name, UsableMachine machine, Func<bool> isUp, Func<bool> isMoving, LadderQueueManager? queue, IEnumerable<int> climbingFaces)
    {
        Name = name;
        _machine = machine;
        _isUp = isUp;
        _isMoving = isMoving;
        _queue = queue;
        _climbingFaces = new HashSet<int>(climbingFaces);
    }

    public string Name { get; }

    public SiegePassage Current { get; private set; } = new();

    public static WatchedPassage Of(string name, SiegeLadder ladder) =>
        new(
            name,
            ladder,
            () => ladder.State == SiegeLadder.LadderState.OnWall,
            () => ladder.State is not (SiegeLadder.LadderState.OnWall or SiegeLadder.LadderState.OnLand or SiegeLadder.LadderState.BeingRaisedStopped),
            null,
            [ladder.OnWallNavMeshId]);

    public static WatchedPassage? Of(string name, SiegeTower tower)
    {
        var queue = QueuesUnder(tower.GameEntity).FirstOrDefault(manager => manager.ManagedNavigationFaceId > 0);
        return queue is null
            ? null
            : new WatchedPassage(
                name,
                tower,
                tower.HasCompletedAction,
                () => false,
                queue,
                [queue.ManagedNavigationFaceId, queue.ManagedNavigationFaceAlternateID1, queue.ManagedNavigationFaceAlternateID2]);
    }

    public bool Look()
    {
        if (!_machine.IsStanding() || (_queue is not null && !_isUp()))
        {
            return false;
        }

        _foot = (_queue?.GameEntity ?? _machine.GameEntity).GlobalPosition;
        Current = new SiegePassage
        {
            Name = Name,
            Position = _foot.AsVec2.ToField(),
            IsUp = _isUp(),
            IsBeingRaised = _isMoving() || _machine.UserCountNotInStruckAction > 0
        };
        return true;
    }

    public bool IsAssigned(Formation formation) => _machine.IsUsedByFormation(formation);

    public float SquaredDistanceTo(Vec3 position) => (position.AsVec2 - _foot.AsVec2).LengthSquared;

    public void Queue(SiegeTroop troop)
    {
        Current.MenQueued++;
        Current.Troops.Add(troop.Number);
    }

    public void Count(Agent man, Vec3 position, bool isFighting, SiegeTroop troop)
    {
        var distance = SquaredDistanceTo(position);
        var height = position.z - _foot.z;
        if (!Current.IsUp)
        {
            if (IsWithin(WaitingRadius) && height < TopHeight && !troop.MayStand)
            {
                Current.MenWaitingBelow++;
                Current.Troops.Add(troop.Number);
            }

            return;
        }

        if (IsWithin(ClimbingRadius) && _climbingFaces.Contains(man.GetCurrentNavigationFaceId()))
        {
            Current.Climbers.Add(man.Index);
            Current.Troops.Add(troop.Number);
        }
        else if (IsWithin(FootRadius) && Math.Abs(height) < FootHeight)
        {
            Current.MenAtFoot++;
            Current.MenAtFootFighting += isFighting ? 1 : 0;
        }
        else if (IsWithin(TopRadius) && height > TopHeight)
        {
            Current.MenAtTop++;
            Current.IsTopFighting |= isFighting;
        }

        bool IsWithin(float radius) => distance <= radius * radius;
    }

    private static IEnumerable<LadderQueueManager> QueuesUnder(WeakGameEntity entity) =>
        entity.GetScriptComponents<LadderQueueManager>().Concat(entity.GetChildren().SelectMany(QueuesUnder));
}

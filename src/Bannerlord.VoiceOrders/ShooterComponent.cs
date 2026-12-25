using System;
using Bannerlord.VoiceOrders.Core.Shooting;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders;

internal sealed class ShooterComponent : AgentComponent
{
    private const int UpperBody = 1;
    private const int StepsOfEndurance = 10;
    private const float ShortestHold = 3;
    private const float DangerousDistance = 5;

    private Formation? _served;
    private bool _isListening;
    private Agent.MovementControlFlag _aimingFlags = Agent.MovementControlFlag.AttackDown;

    private ShooterComponent(Agent agent)
        : base(agent)
    {
    }

    public ShooterHand Hand { get; } = new();

    public bool CanShoot => !IsEnemyNear;

    public static ShooterComponent Of(Agent agent)
    {
        if (agent.GetComponent<ShooterComponent>() is { } existing)
        {
            return existing;
        }

        var added = new ShooterComponent(agent);
        agent.AddComponent(added);
        return added;
    }

    public void Serve(Formation formation)
    {
        _served = formation;
        if (!_isListening)
        {
            Agent.SetHasOnAiInputSetCallback(true);
            _isListening = true;
        }
    }

    public override void OnAIInputSet(ref Agent.EventControlFlag eventFlag, ref Agent.MovementControlFlag movementFlag, ref Vec2 inputVector)
    {
        if (!Hand.IsUnderCommand || Agent.Formation != _served || !HoldsMissiles || IsEnemyNear)
        {
            return;
        }

        var attack = movementFlag & Agent.MovementControlFlag.AttackMask;
        if (attack != Agent.MovementControlFlag.None)
        {
            _aimingFlags = attack;
        }

        var isGivingUp = (movementFlag & Agent.MovementControlFlag.DefendMask) != Agent.MovementControlFlag.None;
        switch (Hand.Next(State, attack != Agent.MovementControlFlag.None, isGivingUp, SecondsBeforeTired, Mission.Current.CurrentTime))
        {
            case HandMove.KeepDrawn:
                movementFlag |= attack == Agent.MovementControlFlag.None ? _aimingFlags : attack;
                break;
            case HandMove.Loose:
                movementFlag &= ~Agent.MovementControlFlag.AttackMask;
                break;
            case HandMove.Lower:
                movementFlag = (movementFlag & ~Agent.MovementControlFlag.AttackMask) | Agent.MovementControlFlag.DefendDown;
                break;
        }
    }

    private bool HoldsMissiles => Agent.WieldedWeapon is { IsEmpty: false } weapon && weapon.CurrentUsageItem.IsRangedWeapon;

    private bool IsEnemyNear =>
        (Agent.GetTargetAgent() ?? Agent.ImmediateEnemy) is { } enemy && enemy.Position.DistanceSquared(Agent.Position) < DangerousDistance * DangerousDistance;

    private HandState State =>
        Agent.GetCurrentActionStage(UpperBody) switch
        {
            Agent.ActionStage.AttackReady or Agent.ActionStage.AttackQuickReady => HandState.Drawn,
            Agent.ActionStage.AttackRelease => HandState.Loosing,
            _ => Agent.WieldedWeapon.IsReloading ? HandState.Reloading : HandState.Idle
        };

    private float SecondsBeforeTired
    {
        get
        {
            var steady = Agent.AgentDrivenProperties.WeaponUnsteadyBeginTime;
            var unsteady = Agent.AgentDrivenProperties.WeaponUnsteadyEndTime;
            return Math.Max(ShortestHold, steady + (unsteady - steady) * (Agent.Index % StepsOfEndurance) / StepsOfEndurance);
        }
    }
}

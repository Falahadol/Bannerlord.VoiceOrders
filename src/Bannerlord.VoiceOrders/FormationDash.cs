using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders;

internal sealed class FormationDash
{
    private const float LongestSilence = 3;

    private readonly Formation _formation;
    private float _remindedAt;

    public FormationDash(Formation formation) => _formation = formation;

    public bool? WasFacingFixed { get; private set; }

    private MovementOrder.MovementOrderEnum Movement => _formation.GetReadonlyMovementOrderReference().OrderEnum;

    public void RideOn(bool isFacingFixed, float now)
    {
        WasFacingFixed ??= isFacingFixed;
        _remindedAt = now;
        _formation.ApplyActionOnEachUnit(PreferTheWayToTheFight);
    }

    public void Stop()
    {
        if (WasFacingFixed is null)
        {
            return;
        }

        WasFacingFixed = null;
        var movement = Movement;
        var arrangement = _formation.ArrangementOrder.OrderEnum;
        _formation.ApplyActionOnEachUnit(man => man.HumanAIComponent?.RefreshBehaviorValues(movement, arrangement));
    }

    public bool Tick(float now)
    {
        if (WasFacingFixed is not { } wasFacingFixed || (Movement == MovementOrder.MovementOrderEnum.Move && now - _remindedAt < LongestSilence))
        {
            return false;
        }

        Stop();
        return !wasFacingFixed;
    }

    private static void PreferTheWayToTheFight(Agent man)
    {
        if (!man.IsAIControlled || man.IsDetachedFromFormation || man.HumanAIComponent is not { } mind)
        {
            return;
        }

        mind.OverrideBehaviorParams(HumanAIComponent.AISimpleBehaviorKind.GoToPos, 8, 7, 8, 20, 8);
        mind.OverrideBehaviorParams(HumanAIComponent.AISimpleBehaviorKind.Melee, 1, 3, 0.5f, 10, 0);
        mind.OverrideBehaviorParams(HumanAIComponent.AISimpleBehaviorKind.ChargeHorseback, 2, 3, 1, 10, 0);
        mind.OverrideBehaviorParams(HumanAIComponent.AISimpleBehaviorKind.Ranged, 0, 7, 0, 20, 0);
        mind.OverrideBehaviorParams(HumanAIComponent.AISimpleBehaviorKind.RangedHorseback, 0, 15, 0, 30, 0);
    }
}

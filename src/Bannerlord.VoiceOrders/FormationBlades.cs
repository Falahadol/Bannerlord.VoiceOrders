using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders;

internal sealed class FormationBlades
{
    private const float RefreshSeconds = 1;

    private readonly Formation _formation;
    private bool _isDrawn;
    private bool _shootsAfterwards;
    private bool _isShootingDue;
    private float? _refreshedAt;

    public FormationBlades(Formation formation) => _formation = formation;

    public bool IsShootingAtWillOtherwise => _isDrawn || _isShootingDue ? _shootsAfterwards : IsShootingAtWill;

    private bool IsShootingAtWill => _formation.FiringOrder.OrderEnum == FiringOrder.RangedWeaponUsageOrderEnum.FireAtWill;

    private bool IsCharging =>
        _formation.GetReadonlyMovementOrderReference().OrderEnum is MovementOrder.MovementOrderEnum.Charge or MovementOrder.MovementOrderEnum.ChargeToTarget;

    public void Draw(bool shootsAfterwards)
    {
        _isDrawn = true;
        _shootsAfterwards = shootsAfterwards;
        _isShootingDue = false;
        _refreshedAt = null;
    }

    public void Sheathe()
    {
        if (!_isDrawn)
        {
            return;
        }

        _isDrawn = false;
        _isShootingDue = _shootsAfterwards;
        var movement = _formation.GetReadonlyMovementOrderReference().OrderEnum;
        var arrangement = _formation.ArrangementOrder.OrderEnum;
        _formation.ApplyActionOnEachUnit(man => man.HumanAIComponent?.RefreshBehaviorValues(movement, arrangement));
    }

    public void KeepHoldingFire()
    {
        _shootsAfterwards = false;
        _isShootingDue = false;
    }

    public bool Tick(float now)
    {
        if (_isDrawn && IsShootingAtWill)
        {
            KeepHoldingFire();
            Sheathe();
        }
        else if (_isDrawn && !IsCharging)
        {
            Sheathe();
        }
        else if (_isDrawn && !(now - _refreshedAt < RefreshSeconds))
        {
            _refreshedAt = now;
            _formation.ApplyActionOnEachUnit(FightHandToHand);
        }

        var isShootingDue = _isShootingDue;
        _isShootingDue = false;
        return isShootingDue;
    }

    private static void FightHandToHand(Agent man)
    {
        if (!man.IsAIControlled || man.IsDetachedFromFormation || man.HumanAIComponent is not { } mind)
        {
            return;
        }

        mind.OverrideBehaviorParams(HumanAIComponent.AISimpleBehaviorKind.GoToPos, 3, 7, 5, 20, 6);
        mind.OverrideBehaviorParams(HumanAIComponent.AISimpleBehaviorKind.Melee, 8, 7, 4, 20, 1);
        mind.OverrideBehaviorParams(HumanAIComponent.AISimpleBehaviorKind.ChargeHorseback, 5, 25, 5, 30, 5);
        mind.OverrideBehaviorParams(HumanAIComponent.AISimpleBehaviorKind.Ranged, 0, 7, 0, 20, 0);
        mind.OverrideBehaviorParams(HumanAIComponent.AISimpleBehaviorKind.RangedHorseback, 0, 15, 0, 30, 0);
        if (man.WieldedWeapon is { IsEmpty: false } held && held.CurrentUsageItem.IsRangedWeapon && FindBlade(man) is { } blade)
        {
            man.TryToWieldWeaponInSlot(blade, Agent.WeaponWieldActionType.WithAnimation, false);
        }
    }

    private static EquipmentIndex? FindBlade(Agent man)
    {
        for (var slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.ExtraWeaponSlot; slot++)
        {
            if (man.Equipment[slot] is { IsEmpty: false } weapon && weapon.Item.PrimaryWeapon.IsMeleeWeapon)
            {
                return slot;
            }
        }

        return null;
    }
}

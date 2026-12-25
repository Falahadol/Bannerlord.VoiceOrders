using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Battle;

public interface ITroop
{
    FormationKind Kind { get; }

    int Number { get; }

    int UnitCount { get; }

    FieldVector Position { get; }

    FieldVector Facing { get; }

    float Width { get; }

    float Depth { get; }

    float MissileRange { get; }

    bool HasArrived { get; }

    bool IsInMelee { get; }

    bool HasMissiles { get; }

    bool IsShooting { get; }

    bool IsFollowingPlayer { get; }

    bool IsMoving { get; }

    bool IsAiming { get; }

    bool IsShotPending { get; }
}

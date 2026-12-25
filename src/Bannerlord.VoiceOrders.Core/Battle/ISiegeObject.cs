using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Battle;

public interface ISiegeObject
{
    SiegeObjectKind Kind { get; }

    bool IsOurs { get; }

    FieldVector Position { get; }

    GroundPoint GuardPoint { get; }

    SiegeObjectState State { get; }

    float Strength { get; }

    int CrewSize { get; }

    int Places { get; }

    bool IsAssignedTo(ITroop troop);

    bool IsMannedBy(ITroop troop);
}

public enum SiegeObjectState
{
    Ready,
    Open,
    Closed,
    Climbable,
    Finished,
    Empty,
    Destroyed
}

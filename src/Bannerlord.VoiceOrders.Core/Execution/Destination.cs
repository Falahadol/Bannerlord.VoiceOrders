using Bannerlord.VoiceOrders.Core.Battle;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class Destination
{
    private Destination(FieldVector frontCenter, FieldVector facing, bool isFinal, bool isHere)
    {
        FrontCenter = frontCenter;
        Facing = facing;
        IsFinal = isFinal;
        IsHere = isHere;
    }

    public FieldVector FrontCenter { get; }

    public FieldVector Facing { get; }

    public bool IsFinal { get; }

    public bool IsHere { get; }

    public static Destination Here(FieldVector position) => new(position, default, true, true);

    public static Destination Final(FieldVector frontCenter, FieldVector facing) => new(frontCenter, facing, true, false);

    public static Destination Waypoint(FieldVector frontCenter, FieldVector facing) => new(frontCenter, facing, false, false);
}

namespace Bannerlord.VoiceOrders.Core.Battle;

public readonly struct GroundPoint
{
    public GroundPoint(FieldVector position, float height)
    {
        Position = position;
        Height = height;
    }

    public FieldVector Position { get; }

    public float Height { get; }
}

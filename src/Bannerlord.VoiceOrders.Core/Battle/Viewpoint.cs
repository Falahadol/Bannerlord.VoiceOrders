using System;

namespace Bannerlord.VoiceOrders.Core.Battle;

public readonly struct Viewpoint
{
    private const int Bearings = 8;

    public Viewpoint(FieldVector position, FieldVector direction)
    {
        Position = position;
        Direction = direction;
    }

    public FieldVector Position { get; }

    public FieldVector Direction { get; }

    public Bearing BearingOf(FieldVector point)
    {
        var offset = point - Position;
        var clockwise = Math.Atan2(offset.Dot(Direction.Right), offset.Dot(Direction));
        var sector = (int)Math.Round(clockwise / (2 * Math.PI) * Bearings);
        return (Bearing)((sector + Bearings) % Bearings);
    }
}

public enum Bearing
{
    Ahead,
    AheadRight,
    Right,
    BehindRight,
    Behind,
    BehindLeft,
    Left,
    AheadLeft
}

using System;

namespace Bannerlord.VoiceOrders.Core.Battle;

public readonly struct FieldVector : IEquatable<FieldVector>
{
    public FieldVector(float x, float y)
    {
        X = x;
        Y = y;
    }

    public float X { get; }

    public float Y { get; }

    public float Length => (float)Math.Sqrt(X * X + Y * Y);

    public FieldVector Left => new(-Y, X);

    public FieldVector Right => new(Y, -X);

    public static FieldVector operator +(FieldVector a, FieldVector b) => new(a.X + b.X, a.Y + b.Y);

    public static FieldVector operator -(FieldVector a, FieldVector b) => new(a.X - b.X, a.Y - b.Y);

    public static FieldVector operator -(FieldVector a) => new(-a.X, -a.Y);

    public static FieldVector operator *(FieldVector a, float factor) => new(a.X * factor, a.Y * factor);

    public float Dot(FieldVector other) => X * other.X + Y * other.Y;

    public float DistanceTo(FieldVector other) => (this - other).Length;

    public FieldVector DirectionOr(FieldVector fallback) => Length > 0.001f ? this * (1 / Length) : fallback;

    public bool Equals(FieldVector other) => X.Equals(other.X) && Y.Equals(other.Y);

    public override bool Equals(object? obj) => obj is FieldVector other && Equals(other);

    public override int GetHashCode() => (X, Y).GetHashCode();

    public override string ToString() => $"({X:F1}, {Y:F1})";
}

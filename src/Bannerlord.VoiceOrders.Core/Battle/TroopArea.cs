using System;
using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Battle;

internal sealed class TroopArea
{
    private readonly FieldVector _axis;

    private TroopArea(FieldVector center, FieldVector axis, float halfDepth, float halfWidth)
    {
        Center = center;
        _axis = axis;
        HalfDepth = halfDepth;
        HalfWidth = halfWidth;
    }

    public FieldVector Center { get; }

    public float HalfDepth { get; }

    public float HalfWidth { get; }

    public static TroopArea Of(ITroop troop) =>
        new(troop.Position, troop.Facing, troop.Depth / 2, troop.Width / 2);

    public static TroopArea Around(IReadOnlyCollection<ITroop> troops, FieldVector axis)
    {
        var (rear, front) = Span(troops, axis);
        var (right, left) = Span(troops, axis.Left);
        var center = axis * ((rear + front) / 2) + axis.Left * ((right + left) / 2);
        return new TroopArea(center, axis, (front - rear) / 2, (left - right) / 2);
    }

    public float DistanceTo(FieldVector position) => NearestPointTo(position).DistanceTo(position);

    public FieldVector NearestPointTo(FieldVector position)
    {
        var offset = position - Center;
        return At(Clamp(offset.Dot(_axis), HalfDepth), Clamp(offset.Dot(_axis.Left), HalfWidth));
    }

    public IReadOnlyList<FieldVector> CornersWithMargin(float margin)
    {
        var depth = HalfDepth + margin;
        var width = HalfWidth + margin;
        return new[] { At(depth, width), At(depth, -width), At(-depth, -width), At(-depth, width) };
    }

    public bool IsCrossedBy(FieldVector from, FieldVector to)
    {
        var start = from - Center;
        var path = to - from;
        var entry = 0f;
        var exit = 1f;
        return Clip(start.Dot(_axis), path.Dot(_axis), HalfDepth, ref entry, ref exit)
            && Clip(start.Dot(_axis.Left), path.Dot(_axis.Left), HalfWidth, ref entry, ref exit);
    }

    private static bool Clip(float start, float path, float half, ref float entry, ref float exit)
    {
        if (path == 0)
        {
            return Math.Abs(start) < half;
        }

        var one = (-half - start) / path;
        var other = (half - start) / path;
        entry = Math.Max(entry, Math.Min(one, other));
        exit = Math.Min(exit, Math.Max(one, other));
        return entry < exit;
    }

    private static (float Min, float Max) Span(IReadOnlyCollection<ITroop> troops, FieldVector direction)
    {
        var spans = troops.Select(troop =>
        {
            var middle = troop.Position.Dot(direction);
            var half = Math.Abs(troop.Facing.Dot(direction)) * troop.Depth / 2 + Math.Abs(troop.Facing.Left.Dot(direction)) * troop.Width / 2;
            return (Min: middle - half, Max: middle + half);
        }).ToList();
        return (spans.Min(span => span.Min), spans.Max(span => span.Max));
    }

    private static float Clamp(float value, float limit) => Math.Max(-limit, Math.Min(limit, value));

    private FieldVector At(float depth, float width) => Center + _axis * depth + _axis.Left * width;
}

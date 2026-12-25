using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class Circling : IDuty
{
    private const float ShareOfMissileRange = 0.5f;
    private const float WidestGap = 60;
    private const float GapWithoutMissiles = 40;
    private const float RefreshSeconds = 1;
    private const double Lead = Math.PI / 4;
    private const double WholeCircle = 2 * Math.PI;

    private readonly IBattlefield _field;
    private readonly List<ITroop> _troops;
    private readonly Func<IReadOnlyList<ITroop>> _findTargets;
    private readonly StepDistance? _distance;
    private readonly FieldVector _axis;
    private readonly Standstill _standstill;
    private double _direction = 1;
    private double _travelled;
    private double? _previousAngle;
    private float? _orderedAt;

    public Circling(IBattlefield field, List<ITroop> troops, Func<IReadOnlyList<ITroop>> findTargets, StepDistance? distance, float now)
    {
        _field = field;
        _troops = troops;
        _findTargets = findTargets;
        _distance = distance;
        _axis = (findTargets().Center() - troops.Center()).DirectionOr(troops.Facing());
        _standstill = new Standstill(troops.Center(), now);
    }

    public bool IsBegun => Math.Abs(_travelled) >= WholeCircle;

    public bool HasLostTarget { get; private set; }

    public void Tick(float now)
    {
        if (HasLostTarget || now - _orderedAt < RefreshSeconds)
        {
            return;
        }

        var targets = _findTargets();
        if (targets.Count == 0)
        {
            HasLostTarget = true;
            return;
        }

        var here = _troops.Center();
        if (_standstill.IsLong(here, now))
        {
            _direction = -_direction;
            _standstill.Restart(here, now);
        }

        var area = TroopArea.Around(targets, _axis);
        var gap = Gap();
        var depth = area.HalfDepth + gap;
        var width = area.HalfWidth + gap;
        var offset = here - area.Center;
        var angle = Math.Atan2(offset.Dot(_axis) / depth, offset.Dot(_axis.Left) / width);
        _travelled += _previousAngle is { } previous ? Math.IEEERemainder(angle - previous, WholeCircle) : 0;
        _previousAngle = angle;

        var next = angle + _direction * Lead;
        var point = _field.KeepInside(area.Center + _axis * (float)(Math.Sin(next) * depth) + _axis.Left * (float)(Math.Cos(next) * width));
        var facing = (point - here).DirectionOr(_axis);
        _field.FormUp(_troops.OrderBy(troop => troop.Position.Dot(facing.Right)).ToList(), point, facing, _orderedAt is not null);
        _orderedAt = now;
    }

    private float Gap()
    {
        var range = _troops.MissileRange();
        var usual = range > 0 ? Math.Min(range * ShareOfMissileRange, WidestGap) : GapWithoutMissiles;
        return _distance?.Resolve(usual) ?? usual;
    }
}

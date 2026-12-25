using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class March
{
    private const float SettleSeconds = 1;
    private const float RefreshSeconds = 2;
    private const float NoticeableShift = 5;
    private const float LongestBreakthrough = 40;

    private readonly IBattlefield _field;
    private readonly List<ITroop> _troops;
    private readonly IRoute? _route;
    private readonly Standstill _standstill;
    private Destination? _destination;
    private float _orderedAt;
    private float _routeCheckedAt;

    private March(IBattlefield field, List<ITroop> troops, IRoute? route, float now)
    {
        _field = field;
        _troops = troops;
        _route = route;
        _orderedAt = now;
        _routeCheckedAt = now;
        _standstill = new Standstill(troops.Center(), now);
    }

    public bool IsComplete { get; private set; }

    public bool HasLostTarget { get; private set; }

    public static March ToPoint(IBattlefield field, List<ITroop> troops, GroundPoint point, float now)
    {
        field.Move(troops, point);
        return new March(field, troops, null, now);
    }

    public static March ByDistance(IBattlefield field, List<ITroop> troops, FieldVector way, FieldVector facing, float now, bool isCorrection = false)
    {
        foreach (var troop in troops)
        {
            field.FormUp(new[] { troop }, field.KeepInside(troop.Position + way), facing, isCorrection || troop != troops[0]);
        }

        return new March(field, troops, null, now);
    }

    public static March Along(IBattlefield field, List<ITroop> troops, IRoute route, float now)
    {
        var march = new March(field, troops, route, now);
        march.FollowRoute(now);
        return march;
    }

    public void Tick(float now)
    {
        if (IsComplete || HasLostTarget)
        {
            return;
        }

        if (_route is not null && now - _routeCheckedAt >= RefreshSeconds)
        {
            _routeCheckedAt = now;
            FollowRoute(now);
        }

        if (HasLostTarget)
        {
            return;
        }

        IsComplete = HasReachedTheEnd(now) || (_standstill.IsLong(_troops.Center(), now) && !IsStillBreakingThrough(now));
    }

    private bool IsStillBreakingThrough(float now) =>
        _route is { IsBreakingThrough: true, HasBrokenThrough: false } && now - _orderedAt < LongestBreakthrough;

    private void FollowRoute(float now)
    {
        var next = _route!.Next();
        if (next is null)
        {
            HasLostTarget = true;
            return;
        }

        var isCorrection = _destination is not null;
        var isTheSame = _destination is { } current && !IsNoticeablyDifferent(current, next);
        if (isTheSame && !_route.IsBreakingThrough)
        {
            return;
        }

        if (!isTheSame)
        {
            _orderedAt = now;
        }

        _destination = next;
        if (next.IsHere)
        {
            _field.Issue(_troops, OrderKind.StandYourGround);
            return;
        }

        var fromLeftToRight = _troops.OrderBy(troop => troop.Position.Dot(next.Facing.Right)).ToList();
        if (_route.IsBreakingThrough)
        {
            _field.RideThrough(fromLeftToRight, next.FrontCenter, next.Facing);
            return;
        }

        _field.FormUp(fromLeftToRight, next.FrontCenter, next.Facing, isCorrection);
    }

    private static bool IsNoticeablyDifferent(Destination current, Destination next) =>
        current.IsHere != next.IsHere
        || current.IsFinal != next.IsFinal
        || (!next.IsHere && current.FrontCenter.DistanceTo(next.FrontCenter) >= NoticeableShift);

    private bool HasReachedTheEnd(float now) =>
        now - _orderedAt >= SettleSeconds
        && _destination is null or { IsFinal: true }
        && _troops.All(troop => troop.HasArrived)
        && _route is null or { IsTargetSettled: true };
}

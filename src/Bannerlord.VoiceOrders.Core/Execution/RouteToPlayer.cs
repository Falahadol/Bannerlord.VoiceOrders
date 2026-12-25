using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class RouteToPlayer : IRoute
{
    private const float DefaultGap = 5;
    private const float GapInLine = 1.5f;

    private readonly Destination _place;

    public RouteToPlayer(IBattlefield field, IReadOnlyList<ITroop> troops, Viewpoint player, PlanStep step)
    {
        var facing = player.Direction;
        var gap = step.Distance?.Resolve(troops.MissileRange()) ?? DefaultGap;
        var sideways = gap + (troops.Sum(troop => troop.Width) + (troops.Count - 1) * GapInLine) / 2;
        var frontCenter = step.Approach switch
        {
            Approach.Left => player.Position + facing.Left * sideways,
            Approach.Rear => player.Position - facing * gap,
            Approach.Front => player.Position + facing * (gap + troops.Max(troop => troop.Depth)),
            _ => player.Position + facing.Right * sideways
        };
        _place = Destination.Final(field.KeepInside(frontCenter), facing);
    }

    public bool IsTargetSettled => true;

    public bool IsBreakingThrough => false;

    public bool HasBrokenThrough => false;

    public Destination? Next() => _place;
}

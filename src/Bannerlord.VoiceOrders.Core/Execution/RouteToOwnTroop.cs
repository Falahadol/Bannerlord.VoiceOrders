using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class RouteToOwnTroop : IRoute
{
    private const float DefaultGap = 5;
    private const float GapOnHorsebackFlank = 30;
    private const float GapInLine = 1.5f;

    private readonly IBattlefield _field;
    private readonly IReadOnlyList<ITroop> _troops;
    private readonly IReadOnlyList<ITroop> _targets;
    private readonly Approach _approach;
    private readonly StepDistance? _distance;

    public RouteToOwnTroop(IBattlefield field, IReadOnlyList<ITroop> troops, PlanStep step, IReadOnlyList<ITroop> targets, Approach? usualPlace = null)
    {
        _field = field;
        _troops = troops;
        _targets = targets;
        _approach = step.Approach ?? usualPlace ?? NearerFlank(troops.Center(), targets);
        _distance = step.Distance;
    }

    public bool IsTargetSettled => _targets.OfKind(FormationKind.All).All(troop => troop.HasArrived);

    public bool IsBreakingThrough => false;

    public bool HasBrokenThrough => false;

    public Destination? Next()
    {
        var targets = _targets.OfKind(FormationKind.All);
        if (targets.Count == 0)
        {
            return null;
        }

        var facing = targets.Facing();
        var area = TroopArea.Around(targets, facing);
        var gap = _distance?.Resolve(_troops.MissileRange()) ?? UsualGap;
        var ourWidth = _troops.Sum(troop => troop.Width) + (_troops.Count - 1) * GapInLine;
        var targetFront = area.Center + facing * area.HalfDepth;
        var sideways = area.HalfWidth + gap + ourWidth / 2;
        var frontCenter = _approach switch
        {
            Approach.Left => targetFront + facing.Left * sideways,
            Approach.Right => targetFront + facing.Right * sideways,
            Approach.Rear => area.Center - facing * (area.HalfDepth + gap),
            _ => targetFront + facing * (gap + _troops.Max(troop => troop.Depth))
        };
        return Destination.Final(_field.KeepInside(frontCenter), facing);
    }

    private float UsualGap => _approach is Approach.Left or Approach.Right && _troops.All(troop => troop.Kind.IsMounted()) ? GapOnHorsebackFlank : DefaultGap;

    private static Approach NearerFlank(FieldVector here, IReadOnlyList<ITroop> targets) =>
        (here - targets.Center()).Dot(targets.Facing().Left) >= 0 ? Approach.Left : Approach.Right;
}

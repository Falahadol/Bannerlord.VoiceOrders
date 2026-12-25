using System.Collections.Generic;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Battle;

public interface IBattlefield
{
    IReadOnlyList<ITroop> CommandedTroops { get; }

    IReadOnlyList<ITroop> FriendlyTroops { get; }

    IReadOnlyList<ITroop> EnemyTroops { get; }

    ISiege? Siege { get; }

    FieldVector? PlayerPosition { get; }

    Viewpoint? PlayerViewpoint { get; }

    FieldVector KeepInside(FieldVector position);

    void Move(IReadOnlyList<ITroop> troops, GroundPoint destination);

    void FormUp(IReadOnlyList<ITroop> troopsFromLeftToRight, FieldVector frontCenter, FieldVector facing, bool isCorrection);

    void RideThrough(IReadOnlyList<ITroop> troopsFromLeftToRight, FieldVector frontCenter, FieldVector facing);

    void LookAt(IReadOnlyList<ITroop> troops, GroundPoint point);

    void Engage(IReadOnlyList<ITroop> troops, OrderKind order, ITroop target);

    void Issue(IReadOnlyList<ITroop> troops, OrderKind order);

    ITroop? SeparateRightHalf(ITroop troop);

    void Unite(ITroop troop, IReadOnlyList<ITroop> others);
}

using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Battle;

internal static class TroopQueries
{
    private const float StraightTowards = 0.7f;

    public static IReadOnlyList<ITroop> OfKind(this IEnumerable<ITroop> troops, FormationKind kind) =>
        troops.Where(troop => troop.UnitCount > 0 && (kind == FormationKind.All || troop.Kind == kind)).ToList();

    public static IReadOnlyList<ITroop> Called(this IEnumerable<ITroop> troops, FormationKind formation)
    {
        if (formation.GroupNumber() is { } number)
        {
            return troops.Where(troop => troop.UnitCount > 0 && troop.Number == number).ToList();
        }

        return formation.PlaceInKind() is { } place
            ? troops.OfKind(place.Kind).OrderBy(troop => troop.Number).Skip(place.Number - 1).Take(1).ToList()
            : troops.OfKind(formation);
    }

    public static FieldVector Center(this IReadOnlyCollection<ITroop> troops) =>
        troops.Aggregate(new FieldVector(), (sum, troop) => sum + troop.Position * troop.UnitCount) * (1f / troops.Sum(troop => troop.UnitCount));

    public static FieldVector Facing(this IReadOnlyCollection<ITroop> troops) =>
        troops.Aggregate(new FieldVector(), (sum, troop) => sum + troop.Facing * troop.UnitCount).DirectionOr(troops.First().Facing);

    public static ITroop NearestTo(this IEnumerable<ITroop> troops, FieldVector position) =>
        troops.OrderBy(troop => TroopArea.Of(troop).DistanceTo(position)).First();

    public static bool IsAttacking(this ITroop attacker, ITroop victim) =>
        attacker.IsMoving && attacker.Facing.Dot((victim.Position - attacker.Position).DirectionOr(attacker.Facing)) >= StraightTowards;

    public static bool IsShooter(this ITroop troop) => troop.MissileRange > 0 && troop.Kind is FormationKind.Ranged or FormationKind.HorseArcher;

    public static float MissileRange(this IReadOnlyCollection<ITroop> troops)
    {
        var armed = troops.Where(troop => troop.MissileRange > 0).ToList();
        var shooters = armed.Where(IsShooter).ToList();
        return (shooters.Count > 0 ? shooters : armed).Select(troop => troop.MissileRange).DefaultIfEmpty(0).Min();
    }
}

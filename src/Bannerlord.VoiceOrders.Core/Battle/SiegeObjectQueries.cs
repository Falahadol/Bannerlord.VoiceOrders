using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Battle;

internal static class SiegeObjectQueries
{
    private const float SamePlace = 5;

    public static IReadOnlyList<ISiegeObject> OfKind(this IEnumerable<ISiegeObject> objects, SiegeObjectKind kind) =>
        objects.Where(siegeObject => siegeObject.Kind == kind || (kind == SiegeObjectKind.SiegeEngine && IsShooting(siegeObject.Kind))).ToList();

    public static IReadOnlyList<ISiegeObject> OnSide(this IReadOnlyList<ISiegeObject> objects, Flank side, FieldVector enemyDirection)
    {
        var fromLeftToRight = enemyDirection.DirectionOr(enemyDirection).Right;
        var places = objects.Select(siegeObject => siegeObject.Position.Dot(fromLeftToRight)).ToList();
        var left = places.Min();
        var third = (places.Max() - left) / 3;
        return third * 3 < SamePlace ? objects : objects.Where((_, index) => SideOf(places[index] - left, third) == side).ToList();
    }

    public static ISiegeObject NearestTo(this IEnumerable<ISiegeObject> objects, FieldVector position) =>
        objects.OrderBy(siegeObject => siegeObject.Position.DistanceTo(position)).First();

    private static Flank SideOf(float distanceFromTheLeftmost, float third) =>
        distanceFromTheLeftmost <= third ? Flank.Left : distanceFromTheLeftmost >= third * 2 ? Flank.Right : Flank.Middle;

    private static bool IsShooting(SiegeObjectKind kind) => kind is SiegeObjectKind.Ballista or SiegeObjectKind.Catapult or SiegeObjectKind.Trebuchet;
}

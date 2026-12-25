using System;
using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Plans;

internal static class FormationKindTraits
{
    private const int PlacesInKind = FormationKind.Ranged1 - FormationKind.Infantry1;

    public static IReadOnlyList<FormationKind> Every { get; } = (FormationKind[])Enum.GetValues(typeof(FormationKind));

    public static IReadOnlyList<FormationKind> Groups { get; } = Every.Where(formation => formation.GroupNumber() is not null).ToList();

    public static IReadOnlyList<FormationKind> NumberedInKind { get; } = Every.Where(formation => formation.PlaceInKind() is not null).ToList();

    public static bool IsMounted(this FormationKind kind) => kind is FormationKind.Cavalry or FormationKind.HorseArcher;

    public static int? GroupNumber(this FormationKind formation) =>
        formation is >= FormationKind.Group1 and <= FormationKind.Group8 ? formation - FormationKind.Group1 + 1 : null;

    public static FormationKind? AsPlaceIn(this FormationKind group, FormationKind kind) =>
        NumberedInKind.Where(formation => formation.PlaceInKind() == (kind, group.GroupNumber()))
            .Select(formation => (FormationKind?)formation)
            .FirstOrDefault();

    public static FormationKind? AsGroup(this FormationKind formation) =>
        formation.GroupNumber() is not null ? formation : formation.PlaceInKind() is { } place ? Groups[place.Number - 1] : null;

    public static (FormationKind Kind, int Number)? PlaceInKind(this FormationKind formation) =>
        formation is >= FormationKind.Infantry1 and <= FormationKind.HorseArcher4
            ? (FormationKind.Infantry + (formation - FormationKind.Infantry1) / PlacesInKind, (formation - FormationKind.Infantry1) % PlacesInKind + 1)
            : null;
}

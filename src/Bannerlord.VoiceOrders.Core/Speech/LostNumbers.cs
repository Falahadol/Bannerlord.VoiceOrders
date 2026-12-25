using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class LostNumbers
{
    public const string Callings = "а|и|ну|эй|теперь|пусть|пускай|давай";

    private const string NumberAlone = "NumberAlone";
    private const string Everyone = "(?:все|всем)(?: группы| группам| отряды| отрядам)?";

    private static readonly TroopNames Names = TroopNames.WithWrongNumbers;

    private static readonly Regex Name = Address($"{Names.OneOrSeveral}|(?<{NumberAlone}>{Names.NumberAlone})");

    private static readonly Regex Exception = Address(
        $"{Everyone},? (?:кроме|за исключением) (?:{Names.OneOrSeveralExcepted}|(?<{NumberAlone}>{Names.OneOrSeveralNumbersExcepted}))");

    private static readonly IReadOnlyDictionary<Agreement, Regex> NumbersOfTheSameKind =
        TroopNames.Agreements.ToDictionary(agreement => agreement, agreement => Address(Names.OneOrSeveralNumbers(agreement)));

    private static readonly Regex NumbersOfGroups =
        Address(OrderWords.AnyOf(Names.OneOrSeveralNumbers(Agreement.Feminine), Names.OneOrSeveralNumbers(Agreement.Masculine)));

    public static VoicePlan Restore(VoicePlan plan)
    {
        var areGroupsNamed = false;
        (FormationKind Kind, Agreement Agreement)? named = null;
        foreach (var group in plan.Groups)
        {
            var to = SpokenText.Normalize(group.To ?? "");
            if (named is { } previous && NumbersOfTheSameKind[previous.Agreement].Match(to) is { Success: true } numbers)
            {
                NameTheSameKind(group, numbers, previous.Kind);
                continue;
            }

            if (areGroupsNamed && NumbersOfGroups.Match(to) is { Success: true } groups)
            {
                NameGroups(group, groups);
                continue;
            }

            var isNumberAloneClear = !plan.Groups.Any(other => other.Formations.Any(formation => formation.PlaceInKind() is not null));
            var name = Name.Match(to);
            named = name.Success ? TroopNames.KindIn(name) : null;
            areGroupsNamed = name.Success && TroopNames.AreGroups(name);
            if (name.Success)
            {
                RestoreName(group, name, isNumberAloneClear);
            }
            else if (Exception.Match(to) is { Success: true } exception)
            {
                RestoreException(group, exception, isNumberAloneClear);
            }
        }

        return plan;
    }

    public static bool IsNameAlone(string to) => Name.IsMatch(SpokenText.Normalize(to));

    private static Regex Address(string names) => new(
        $"^(?:(?:{Callings}),? )*(?:{names.Replace(" ", ",? ")})$",
        RegexOptions.CultureInvariant);

    private static void NameTheSameKind(GroupPlan group, Match numbers, FormationKind kind)
    {
        if (TroopNames.HasWrongNumber(numbers))
        {
            group.NameNobody();
            return;
        }

        group.NameByNumbers(TroopNames.FoundIn(numbers).Select(formation => formation.AsPlaceIn(kind) ?? formation).ToList());
    }

    private static void NameGroups(GroupPlan group, Match numbers)
    {
        if (TroopNames.HasWrongNumber(numbers))
        {
            group.NameNobody();
            return;
        }

        group.Name(TroopNames.FoundIn(numbers));
    }

    private static void RestoreName(GroupPlan group, Match match, bool isNumberAloneClear)
    {
        if (TroopNames.HasWrongNumber(match))
        {
            group.NameNobody();
        }
        else if (FindLost(match, group.Formations, isNumberAloneClear) is { } formations)
        {
            group.Name(formations);
        }
    }

    private static void RestoreException(GroupPlan group, Match match, bool isNumberAloneClear)
    {
        if (TroopNames.HasWrongNumber(match))
        {
            group.NameNobody();
        }
        else if (FindLost(match, group.Except, isNumberAloneClear) is { } excepted)
        {
            group.NameEveryoneExcept(excepted);
        }
    }

    private static IReadOnlyList<FormationKind>? FindLost(Match match, IReadOnlyList<FormationKind> understood, bool isNumberAloneClear)
    {
        var said = TroopNames.FoundIn(match);
        var isClear = !match.Groups[NumberAlone].Success || (isNumberAloneClear && understood.Count == 0);
        return isClear && said.Any(formation => IsNumbered(formation) && !understood.Contains(formation)) ? said : null;
    }

    private static bool IsNumbered(FormationKind formation) => formation.GroupNumber() is not null || formation.PlaceInKind() is not null;
}

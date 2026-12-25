using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class InventedNumbers
{
    private static readonly Regex Ordinal = Words(Enumerable.Range(1, NumberWords.Greatest).Select(NumberWords.OrdinalInAnyForm));

    private static readonly Regex Kind = Words(OrderWords.Kinds.Select(words => $"(?<{words.Kind}>{OrderWords.AnyOf(FormsOf(words))})"));

    public static void ReplaceWithKind(GroupPlan group, BattleReport? report)
    {
        if (group is not { To: { } to, Formations: { Count: 1 } formations, Except.Count: 0, NamesNobody: false })
        {
            return;
        }

        var said = SpokenText.Normalize(to);
        if (said.Length > 0 && !HasNumber(said) && FindMeant(formations[0], said, report) is { } kind)
        {
            group.Name([kind]);
        }
    }

    private static bool HasNumber(string said) => Ordinal.IsMatch(said) || SpokenNumbers.In(said).Count > 0;

    private static FormationKind? FindMeant(FormationKind understood, string said, BattleReport? report)
    {
        if (understood.PlaceInKind() is { } place)
        {
            return place.Kind;
        }

        return report is not null
            && understood.GroupNumber() is { } number
            && KindIn(said) is { } kind
            && !report.Troops.Any(troop => troop.Number == number && troop.Kind == kind)
                ? kind
                : null;
    }

    private static FormationKind? KindIn(string said)
    {
        var kinds = Kind.Matches(said).Cast<Match>().SelectMany(TroopNames.FoundIn).Distinct().ToList();
        return kinds.Count == 1 ? kinds[0] : null;
    }

    private static IEnumerable<string> FormsOf(KindWords words) =>
        new[] { words.Singular, words.SingularDative, words.Plural, words.PluralDative, words.Genitive }.OfType<string>();

    private static Regex Words(IEnumerable<string> words) => new($@"\b{OrderWords.AnyOf(words)}\b", RegexOptions.CultureInvariant);
}

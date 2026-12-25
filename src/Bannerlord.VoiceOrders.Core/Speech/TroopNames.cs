using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal sealed class TroopNames
{
    public const string Comma = @",\x20";

    private const string OneGroup = "(?:(?<Feminine>группа|группе)|(?<Masculine>отряд|отряду))";
    private const string SeveralGroups = "(?:(?<Feminine>группы|группам)|(?<Masculine>отряды|отрядам))";
    private const string GroupExcepted = "(?:группы|групп|отряда|отрядов)";
    private const string WrongNumber = "WrongNumber";

    private readonly bool _acceptsWrongNumbers;

    private TroopNames(bool acceptsWrongNumbers) => _acceptsWrongNumbers = acceptsWrongNumbers;

    public static TroopNames Existing { get; } = new(false);

    public static TroopNames WithWrongNumbers { get; } = new(true);

    public static IReadOnlyList<Agreement> Agreements { get; } = (Agreement[])Enum.GetValues(typeof(Agreement));

    public string OneOrSeveral => OneOrMore(OrderWords.AnyOf(All()));

    public string OneOrSeveralExcepted => OneOrMore(OrderWords.AnyOf(AllExcepted()));

    public string OneOrSeveralNumbersExcepted => OneOrMore(Group(Excepted));

    public string NumberAlone => Group(NumberWords.Nominative);

    public static IReadOnlyList<FormationKind> FoundIn(Match match) =>
        FormationKindTraits.Every
            .Where(formation => match.Groups[formation.ToString()].Success)
            .OrderBy(formation => match.Groups[formation.ToString()].Captures[0].Index)
            .ToList();

    public static (FormationKind Kind, Agreement Agreement)? KindIn(Match match)
    {
        var found = FoundIn(match);
        var kinds = found.Select(formation => formation.PlaceInKind()?.Kind ?? formation).Distinct().ToList();
        var agreements = Agreements.Where(agreement => match.Groups[agreement.ToString()].Success).ToList();
        return kinds.Count == 1 && agreements.Count == 1 && found.All(formation => formation.GroupNumber() is null) ? (kinds[0], agreements[0]) : null;
    }

    public static bool AreGroups(Match match) =>
        FoundIn(match) is { Count: > 0 } found
        && found.All(formation => formation.GroupNumber() is not null)
        && (match.Groups[nameof(Agreement.Feminine)].Success || match.Groups[nameof(Agreement.Masculine)].Success)
        && !HasWrongNumber(match);

    public static bool HasWrongNumber(Match match) => match.Groups[WrongNumber].Success;

    public string OneOrSeveralNumbers(Agreement agreement) =>
        OneOrMore(agreement switch
        {
            Agreement.Masculine => Group(number => OrderWords.AnyOf(NumberWords.Masculine(number), NumberWords.MasculineDative(number))),
            Agreement.Feminine => Group(number => OrderWords.AnyOf(NumberWords.Feminine(number), NumberWords.FeminineDative(number))),
            _ => Group(number => OrderWords.AnyOf(NumberWords.Plural(number), NumberWords.PluralDative(number)))
        });

    private static string Excepted(int number) => OrderWords.AnyOf(NumberWords.MasculineGenitive(number), NumberWords.FeminineGenitive(number));

    private static string OneOrMore(string item) => $"(?:{Several(item)}|{item})";

    private static string Several(string item) => $"{item}(?:(?: и |{Comma}){item})* и {item}";

    private IEnumerable<string> All()
    {
        var ordinal = Group(NumberWords.Ordinal);
        var any = Group(number => OrderWords.AnyOf(NumberWords.Ordinal(number), NumberWords.Cardinal(number)));
        return OrderWords.Kinds.SelectMany(NamesOf).Concat(
        [
            $"{ordinal} {OneGroup}",
            $"{OneGroup}(?: номер)? {any}",
            $"{Several(ordinal)} (?:{OneGroup}|{SeveralGroups})",
            $"{SeveralGroups} {Several(any)}"
        ]);
    }

    private IEnumerable<string> NamesOf(KindWords words)
    {
        var ordinal = Place(words.Kind, NumberWords.Ordinal);
        yield return $"{ordinal} {OneGroup} {words.Genitive}";
        yield return $"{Several(ordinal)} (?:{OneGroup}|{SeveralGroups}) {words.Genitive}";
        yield return NameOf(words.Kind, Agreement.Plural, NumberWords.Plural, words.Plural);
        yield return NameOf(words.Kind, Agreement.Plural, NumberWords.PluralDative, words.PluralDative);
        if (words is { Singular: { } singular, SingularDative: { } singularDative })
        {
            yield return NameOf(words.Kind, Agreement.Feminine, NumberWords.Feminine, singular);
            yield return NameOf(words.Kind, Agreement.Feminine, NumberWords.FeminineDative, singularDative);
        }
    }

    private string NameOf(FormationKind kind, Agreement agreement, Func<int, string> ordinal, string name) =>
        $"(?<{agreement}>{OneOrMore(Place(kind, ordinal))} {name}|(?<{kind}>{name}))";

    private IEnumerable<string> AllExcepted()
    {
        var ordinal = Group(Excepted);
        var any = Group(number => OrderWords.AnyOf(Excepted(number), NumberWords.Cardinal(number)));
        return OrderWords.Kinds.SelectMany(NamesOfExcepted).Concat(
        [
            $"{OneOrMore(ordinal)} {GroupExcepted}",
            $"{GroupExcepted}(?: номер)? {OneOrMore(any)}"
        ]);
    }

    private IEnumerable<string> NamesOfExcepted(KindWords words)
    {
        yield return $"(?<{words.Kind}>{words.Genitive})";
        yield return $"{OneOrMore(Place(words.Kind, Excepted))} {GroupExcepted} {words.Genitive}";
        yield return $"{OneOrMore(Place(words.Kind, number => OrderWords.AnyOf(NumberWords.PluralGenitive(number), NumberWords.FeminineGenitive(number))))} {words.Genitive}";
    }

    private string Group(Func<int, string> word) =>
        Number(FormationKindTraits.Groups.Select(group => (group, group.GroupNumber()!.Value)), word);

    private string Place(FormationKind kind, Func<int, string> word) =>
        Number(
            from formation in FormationKindTraits.NumberedInKind
            let place = formation.PlaceInKind()!.Value
            where place.Kind == kind
            select (formation, place.Number),
            word);

    private string Number(IEnumerable<(FormationKind Formation, int Number)> numbered, Func<int, string> word)
    {
        var existing = numbered.ToList();
        var names = existing.Select(item => $"(?<{item.Formation}>{item.Number}|{word(item.Number)})");
        if (!_acceptsWrongNumbers)
        {
            return OrderWords.AnyOf(names);
        }

        var words = Enumerable.Range(1, NumberWords.Greatest).Select(word).ToList();
        var existingDigits = OrderWords.AnyOf(existing.Select(item => item.Number.ToString(CultureInfo.InvariantCulture)));
        return OrderWords.AnyOf(names.Append(
            $@"(?<{WrongNumber}>(?!{existingDigits}\b)\d+|{OrderWords.AnyOf(words.Skip(existing.Count))}|{NumberWords.Tens} {OrderWords.AnyOf(words)})"));
    }
}

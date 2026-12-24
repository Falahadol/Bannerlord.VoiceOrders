using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

public static class SimpleOrders
{
    private const string Everyone = "(?<All>все|всем)";
    private const string OneGroup = "(?:группа|группе|отряд|отряду)";
    private const string SeveralGroups = "(?:группы|группам|отряды|отрядам)";
    private const string Comma = @",\x20";

    private static readonly Regex Order = BuildOrder();

    public static VoicePlan? Find(string phrase)
    {
        if (SpokenText.IsQuestion(phrase) || Order.Match(SpokenText.Normalize(phrase)) is not { Success: true } match)
        {
            return null;
        }

        var formations = FormationKindTraits.Every
            .Where(formation => match.Groups[formation.ToString()].Success)
            .OrderBy(formation => match.Groups[formation.ToString()].Captures[0].Index)
            .ToList();
        return VoicePlan.Of(formations, OrderWords.Commands.Keys.Single(order => match.Groups[order.ToString()].Success), phrase);
    }

    private static Regex BuildOrder()
    {
        var command = OrderWords.AnyOf(OrderWords.Commands.Select(words => $"(?<{words.Key}>{words.Value}(?: {words.Value})*)"));
        var name = OrderWords.AnyOf(TroopNames());
        var troops = $"(?:{Everyone}|(?<All>войско)|{Several(name)}|{name})";
        var phrase = $"(?:{troops} )?{command}|{command}{Comma}{troops}|{command} {Everyone}";
        return new Regex($"^(?:{phrase.Replace(" ", ",? ")})$", RegexOptions.CultureInvariant);
    }

    private static IEnumerable<string> TroopNames()
    {
        var ordinal = Group(NumberWords.Ordinal);
        var cardinal = Group(NumberWords.Cardinal);
        var any = $"(?:{ordinal}|{cardinal})";
        return OrderWords.Kinds.SelectMany(NamesOf).Concat(
        [
            $"{ordinal} {OneGroup}",
            $"{OneGroup}(?: номер)? {any}",
            $"{Several(ordinal)} (?:{OneGroup}|{SeveralGroups})",
            $"{SeveralGroups} {Several(any)}"
        ]);
    }

    private static IEnumerable<string> NamesOf(KindWords words)
    {
        var names = OrderWords.AnyOf(new[] { words.Singular, words.SingularDative, words.Plural, words.PluralDative }.OfType<string>());
        yield return $"(?<{words.Kind}>{names})";

        var ordinal = Place(words.Kind, NumberWords.Ordinal);
        yield return $"{ordinal} {OneGroup} {words.Genitive}";
        yield return $"{Several(ordinal)} (?:{OneGroup}|{SeveralGroups}) {words.Genitive}";
        yield return $"{Place(words.Kind, NumberWords.Plural)} {words.Plural}";
        yield return $"{Place(words.Kind, NumberWords.PluralDative)} {words.PluralDative}";
        if (words is { Singular: { } singular, SingularDative: { } singularDative })
        {
            yield return $"{Place(words.Kind, NumberWords.Feminine)} {singular}";
            yield return $"{Place(words.Kind, NumberWords.FeminineDative)} {singularDative}";
        }
    }

    private static string Group(Func<int, string> word) =>
        Number(FormationKindTraits.Groups.Select(group => (group, group.GroupNumber()!.Value)), word);

    private static string Place(FormationKind kind, Func<int, string> word) =>
        Number(
            from formation in FormationKindTraits.NumberedInKind
            let place = formation.PlaceInKind()!.Value
            where place.Kind == kind
            select (formation, place.Number),
            word);

    private static string Number(IEnumerable<(FormationKind Formation, int Number)> numbered, Func<int, string> word) =>
        OrderWords.AnyOf(numbered.Select(item => $"(?<{item.Formation}>{item.Number}|{word(item.Number)})"));

    private static string Several(string item) => $"{item}(?:(?: и |{Comma}){item})* и {item}";
}

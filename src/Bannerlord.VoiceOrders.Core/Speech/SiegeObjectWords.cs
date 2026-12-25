using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal enum GrammaticalCase
{
    Dative,
    Genitive,
    Accusative,
    Instrumental,
    Prepositional
}

internal enum SiegeNounForm
{
    Masculine,
    Feminine,
    Neuter,
    Plural
}

internal sealed class SiegeNoun
{
    public SiegeNoun(SiegeObjectKind kind, SiegeNounForm form, bool isEvery, params string[] cases)
    {
        Kind = kind;
        Form = form;
        IsEvery = isEvery;
        Cases = cases;
    }

    public SiegeObjectKind Kind { get; }

    public SiegeNounForm Form { get; }

    public bool IsEvery { get; }

    private IReadOnlyList<string> Cases { get; }

    public string In(GrammaticalCase grammaticalCase) => Cases[(int)grammaticalCase];
}

internal static class SiegeObjectWords
{
    public const string Every = "Every";

    private const string Enemy = "(?:(?:их|вражеск|чуж|неприятельск)[а-я]* )?";

    private static readonly IReadOnlyDictionary<Flank, (string[] Stems, string Adverb)> Sides = new Dictionary<Flank, (string[], string)>
    {
        [Flank.Left] = (["лев"], "слева"),
        [Flank.Middle] = (["средн", "центральн"], "(?:по центру|в центре|посередине)"),
        [Flank.Right] = (["прав"], "справа")
    };

    private static readonly IReadOnlyList<SiegeNoun> Nouns =
    [
        new(SiegeObjectKind.Ram, SiegeNounForm.Masculine, false, "тарану", "тарана", "таран", "тараном", "таране"),
        new(SiegeObjectKind.Ram, SiegeNounForm.Plural, true, "таранам", "таранов", "тараны", "таранами", "таранах"),
        new(SiegeObjectKind.SiegeTower, SiegeNounForm.Feminine, false, "башне", "башни", "башню", "башней", "башне"),
        new(SiegeObjectKind.SiegeTower, SiegeNounForm.Plural, true, "башням", "башен", "башни", "башнями", "башнях"),
        new(SiegeObjectKind.Ladder, SiegeNounForm.Feminine, false, "лестнице", "лестницы", "лестницу", "лестницей", "лестнице"),
        new(SiegeObjectKind.Ladder, SiegeNounForm.Plural, true, "лестницам", "лестниц", "лестницы", "лестницами", "лестницах"),
        new(SiegeObjectKind.Gate, SiegeNounForm.Plural, false, "воротам", "ворот", "ворота", "воротами", "воротах"),
        new(SiegeObjectKind.Ballista, SiegeNounForm.Feminine, false, "балл?исте", "балл?исты", "балл?исту", "балл?истой", "балл?исте"),
        new(SiegeObjectKind.Ballista, SiegeNounForm.Plural, true, "балл?истам", "балл?ист", "балл?исты", "балл?истами", "балл?истах"),
        new(SiegeObjectKind.Catapult, SiegeNounForm.Feminine, false, "катапульте", "катапульты", "катапульту", "катапультой", "катапульте"),
        new(SiegeObjectKind.Catapult, SiegeNounForm.Plural, true, "катапультам", "катапульт", "катапульты", "катапультами", "катапультах"),
        new(SiegeObjectKind.Trebuchet, SiegeNounForm.Masculine, false, "требушету", "требушета", "требушет", "требушетом", "требушете"),
        new(SiegeObjectKind.Trebuchet, SiegeNounForm.Plural, true, "требушетам", "требушетов", "требушеты", "требушетами", "требушетах"),
        new(SiegeObjectKind.Stones, SiegeNounForm.Plural, false, "камням", "камней", "камни", "камнями", "камнях"),
        new(SiegeObjectKind.SiegeEngine, SiegeNounForm.Neuter, false, "орудию", "орудия", "орудие", "орудием", "орудии"),
        new(SiegeObjectKind.SiegeEngine, SiegeNounForm.Plural, true, "орудиям", "орудий", "орудия", "орудиями", "орудиях")
    ];

    private static readonly Regex AnyName = new(
        $@"\b{OrderWords.AnyOf(from noun in Nouns from GrammaticalCase grammaticalCase in Enum.GetValues(typeof(GrammaticalCase)) select noun.In(grammaticalCase))}\b",
        RegexOptions.CultureInvariant);

    public static bool IsAnyNamed(string normalized) => AnyName.IsMatch(normalized);

    public static string In(GrammaticalCase grammaticalCase, params SiegeObjectKind[] kinds) =>
        OrderWords.AnyOf(
            from noun in Nouns
            where kinds.Contains(noun.Kind)
            let sides = OrderWords.AnyOf(Sides.Select(side => $"(?<{side.Key}>{OrderWords.AnyOf(side.Value.Stems.Select(stem => stem + Ending(grammaticalCase, noun.Form)))})"))
            let adverbs = OrderWords.AnyOf(Sides.Select(side => $"(?<{side.Key}>{side.Value.Adverb})"))
            let name = $"(?<{noun.Kind}>{noun.In(grammaticalCase)})"
            let counted = noun.IsEvery ? $"(?<{Every}>(?:вс[а-я]+ )?{Enemy}(?:{sides} )?(?:осадн[а-я]+ )?{name}(?: {adverbs})?)" : null
            select counted ?? $"{Enemy}(?:{sides} )?{Enemy}(?:осадн[а-я]+ )?{name}(?: {adverbs})?");

    private static string Ending(GrammaticalCase grammaticalCase, SiegeNounForm form) =>
        (form, grammaticalCase) switch
        {
            (SiegeNounForm.Feminine, GrammaticalCase.Accusative) => "(?:ую|юю)",
            (SiegeNounForm.Feminine, _) => "(?:ой|ей)",
            (SiegeNounForm.Plural, GrammaticalCase.Dative) => "(?:ым|им)",
            (SiegeNounForm.Plural, GrammaticalCase.Accusative) => "(?:ые|ие)",
            (SiegeNounForm.Plural, GrammaticalCase.Instrumental) => "(?:ыми|ими)",
            (SiegeNounForm.Plural, _) => "(?:ых|их)",
            (SiegeNounForm.Neuter, GrammaticalCase.Accusative) => "(?:ое|ее)",
            (_, GrammaticalCase.Accusative) => "(?:ый|ий)",
            (_, GrammaticalCase.Dative) => "(?:ому|ему)",
            (_, GrammaticalCase.Genitive) => "(?:ого|его)",
            (_, GrammaticalCase.Instrumental) => "(?:ым|им)",
            _ => "(?:ом|ем)"
        };
}

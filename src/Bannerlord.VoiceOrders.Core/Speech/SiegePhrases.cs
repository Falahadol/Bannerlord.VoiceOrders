using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class SiegePhrases
{
    private const string Except = "Except";
    private const string AimedAt = "AimedAt";
    private const string Shoot = "(?:стрелять|стреляй|стреляйте|огонь)";
    private const string Go = "(?:(?:идти|иди|идите|бегом|вперед|быстро|живо) )?";
    private const string NextGate = "(?:(?:внутренн|втор|следующ)[а-я]+ )?";
    private const string Stand = "(?:встать|встань|встаньте|становись|становитесь|станьте)";

    private static readonly SiegeObjectKind[] Engines = [SiegeObjectKind.Ballista, SiegeObjectKind.Catapult, SiegeObjectKind.Trebuchet, SiegeObjectKind.SiegeEngine];
    private static readonly SiegeObjectKind[] Pushed = [SiegeObjectKind.Ram, SiegeObjectKind.SiegeTower];
    private static readonly SiegeObjectKind[] WaysUp = [SiegeObjectKind.Ladder, SiegeObjectKind.SiegeTower];
    private static readonly SiegeObjectKind[] Machines = [.. Pushed, SiegeObjectKind.Ladder, .. Engines];
    private static readonly SiegeObjectKind[] Breakable = [.. Pushed, SiegeObjectKind.Gate, .. Engines];
    private static readonly SiegeObjectKind[] Targets = [.. Pushed, .. Engines];
    private static readonly SiegeObjectKind[] All = [.. Machines, SiegeObjectKind.Gate, SiegeObjectKind.Stones];

    private static readonly string Target = To(Targets);
    private static readonly string AnyGate = $"{NextGate}{The(SiegeObjectKind.Gate)}";

    private static readonly IReadOnlyList<(OrderKind Order, string Words)> Commands =
    [
        (OrderKind.Man, $"{Go}к {To([.. Machines, SiegeObjectKind.Stones])}"),
        (OrderKind.Man, $"{Stand} (?:к {To([.. Machines, SiegeObjectKind.Stones])}|за {The(Engines)})"),
        (OrderKind.Man, $"(?:занять|займи|займите|занимай|занимайте|взять|возьмите|берите) {The(Machines)}"),
        (OrderKind.Man, $"(?:{Go}|(?:лезть|лезь|лезьте|полезай|полезайте|подниматься|поднимайся|поднимайтесь|взбирайтесь) )на {The(WaysUp)}"),
        (OrderKind.Man, $"(?:лезть|лезь|лезьте|подниматься|поднимайся|поднимайтесь|взбирайтесь|вверх|наверх) по {To(SiegeObjectKind.Ladder)}"),
        (OrderKind.Man, $"(?:поднять|подними|поднимите|поднимайте|ставить|ставьте|поставьте|приставьте) {The(SiegeObjectKind.Ladder)}"),
        (OrderKind.Man, $"(?:толкать|толкай|толкайте|катить|кати|катите|двигайте|тащите|везите) {The(Pushed)}(?: к (?:стене|стенам|воротам))?"),
        (OrderKind.Man, $"(?:стрелять|стреляй|стреляйте|бейте|огонь) из {Of(Engines)}"),
        (OrderKind.Man, $"(?:сбрасывать|сбрасывай|сбрасывайте|сбросьте|скидывайте|бросать|бросай|бросайте|кидать|кидай|кидайте|швыряйте) {The(SiegeObjectKind.Stones)}(?: вниз| на них| на врага)?(?<{SiegeObjectWords.Every}> (?:со всех точек|отовсюду))?"),
        (OrderKind.Guard, $"{Go}к {To(SiegeObjectKind.Gate)}"),
        (OrderKind.Guard, $"(?:{Stand}|стоять|стой|стойте|ждать|жди|ждите) (?:(?:у|возле|около) {Of(All)}|к {To(SiegeObjectKind.Gate)})"),
        (OrderKind.Guard, $"(?:защищать|защищай|защищайте|охранять|охраняй|охраняйте|оборонять|обороняй|обороняйте|прикрыть|прикрой|прикройте|прикрывайте) {The(All)}"),
        (OrderKind.Guard, $"(?:держать|держи|держите|удерживайте) {The(SiegeObjectKind.Gate)}"),
        (OrderKind.Destroy, $"(?:ломать|ломай|ломайте|сломать|сломай|сломайте|выломать|выломай|выломайте|выбить|выбей|выбейте|выбивайте|вышибите|разбить|разбей|разбейте|уничтожить|уничтожь|уничтожьте|разрушить|разрушь|разрушьте|рубить|рубите|атаковать|атакуй|атакуйте|штурмовать|штурмуй|штурмуйте|в атаку на) (?:{The(Breakable)}|{AnyGate})"),
        (OrderKind.Destroy, $"{Go}на {AnyGate}"),
        (OrderKind.Destroy, $"{Go}к {NextGate}{To(SiegeObjectKind.Gate)} (?:и )?в атаку"),
        (OrderKind.ShootAt, $"{Shoot} по (?<{AimedAt}>{Target})(?: и (?:по )?(?<{AimedAt}>{Target}))*"),
        (OrderKind.ShootAt, $"(?:{Shoot} (?:по кому (?:хотите|угодно)|куда (?:хотите|угодно)|по любым целям)|(?:выбирай|выбирайте) цели (?:сам|сами))"),
        (OrderKind.CloseGate, $"(?:закрыть|закрой|закройте|закрывай|закрывайте|запереть|запри|заприте) {The(SiegeObjectKind.Gate)}"),
        (OrderKind.OpenGate, $"(?:открыть|открой|откройте|открывай|открывайте) {The(SiegeObjectKind.Gate)}"),
        (OrderKind.Leave, $"(?:отойти|отойди|отойдите|отходить|отходи|отходите|уйти|уйди|уйдите|уходите|прочь) от {Of(Machines)}"),
        (OrderKind.Leave, $"(?:бросить|брось|бросьте|бросай|бросайте|оставить|оставь|оставьте|покинуть|покинь|покиньте) {The(Machines)}")
    ];

    public static string Crew { get; } =
        $"(?:(?:(?:(?:все|те) )?кто|войска|войско|отряды|отряд|люди|бойцы|солдаты)(?: (?:стоит|стоят))? (?:с {Crewed(GrammaticalCase.Instrumental)}|(?:у|возле|около) {Crewed(GrammaticalCase.Genitive)}|(?:на|при) {Crewed(GrammaticalCase.Prepositional)})|(?:расчет|расчеты) {SiegeObjectWords.In(GrammaticalCase.Genitive, Engines)})";

    public static string Everyone { get; } = $"{SimpleOrders.Everyone}(?<{Except}> кроме {TroopNames.Existing.OneOrSeveralExcepted})?";

    public static string Troops { get; } = $"(?:{Everyone}|(?<All>войско)|{TroopNames.Existing.OneOrSeveral})";

    private static readonly Regex Phrase = BuildPhrase();
    private static readonly Regex Aim = new($"^(?:{Target.Replace(" ", ",? ")})$", RegexOptions.CultureInvariant);

    public static VoicePlan? Find(string normalized, string phrase)
    {
        if (Phrase.Match(normalized) is not { Success: true } match)
        {
            return null;
        }

        var order = Commands[Enumerable.Range(0, Commands.Count).Single(index => match.Groups[NameOf(index)].Success)].Order;
        var steps = order == OrderKind.ShootAt ? TargetsIn(match, phrase) : [StepWith(order, ObjectIn(match), phrase)];
        var troops = TroopNames.FoundIn(match);
        return VoicePlan.Of(match.Groups[Except].Success ? GroupPlan.OfEveryoneExcept(troops.Where(troop => troop != FormationKind.All).ToList(), steps) : GroupPlan.Of(troops, steps));
    }

    private static PlanStep[] TargetsIn(Match match, string phrase)
    {
        var targets = match.Groups[AimedAt].Captures.Cast<Capture>().Select(target => ObjectIn(Aim.Match(target.Value))).ToList();
        return targets.Count == 0 ? [PlanStep.Of(OrderKind.ShootAt, phrase)] : [.. targets.Select(target => PlanStep.Of(OrderKind.ShootAt, phrase, target))];
    }

    private static PlanStep StepWith(OrderKind order, PlanObject siegeObject, string phrase) =>
        PlanStep.Of(order, phrase, order is OrderKind.CloseGate or OrderKind.OpenGate && siegeObject.Side is null ? null : siegeObject);

    public static PlanObject ObjectIn(Match match) =>
        PlanObject.Of(
            Named<SiegeObjectKind>(match).Single(),
            Named<Flank>(match).Cast<Flank?>().FirstOrDefault(),
            match.Groups[SiegeObjectWords.Every].Success);

    private static IEnumerable<T> Named<T>(Match match)
        where T : struct, Enum => ((T[])Enum.GetValues(typeof(T))).Where(value => match.Groups[value.ToString()].Success);

    private static Regex BuildPhrase()
    {
        var command = OrderWords.AnyOf(Commands.Select((item, index) => $"(?<{NameOf(index)}>{item.Words})"));
        var phrase = $"(?:{Troops} )?{command}|{command}{TroopNames.Comma}{Troops}|{command} {Everyone}";
        return new Regex($"^(?:{phrase.Replace(" ", ",? ")})$", RegexOptions.CultureInvariant);
    }

    private static string NameOf(int command) => $"Command{command}";

    private static string Crewed(GrammaticalCase grammaticalCase) => SiegeObjectWords.In(grammaticalCase, [.. Machines, SiegeObjectKind.Stones]);

    private static string To(params SiegeObjectKind[] kinds) => SiegeObjectWords.In(GrammaticalCase.Dative, kinds);

    private static string Of(params SiegeObjectKind[] kinds) => SiegeObjectWords.In(GrammaticalCase.Genitive, kinds);

    private static string The(params SiegeObjectKind[] kinds) => SiegeObjectWords.In(GrammaticalCase.Accusative, kinds);
}

using System.Linq;
using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

public static class SimpleOrders
{
    internal const string Everyone = "(?<All>все|всем)";

    private static readonly string Command = OrderWords.AnyOf(OrderWords.Commands.Select(words => $"(?<{words.Key}>{words.Value}(?: {words.Value})*)"));
    private static readonly Regex Order = BuildOrder();
    private static readonly Regex CrewOrder = new($"^(?:{$"{SiegePhrases.Crew} {Command}".Replace(" ", ",? ")})$", RegexOptions.CultureInvariant);

    private static readonly Regex Troops = new($"^{SiegePhrases.Troops.Replace(" ", ",? ")}$", RegexOptions.CultureInvariant);

    public static bool NamesOnlyTroops(string phrase) => Troops.IsMatch(SpokenText.Normalize(phrase));

    public static VoicePlan? Find(string phrase)
    {
        if (SpokenText.IsQuestion(phrase))
        {
            return null;
        }

        var normalized = SpokenText.Normalize(phrase);
        if (Order.Match(normalized) is { Success: true } match)
        {
            return VoicePlan.Of(TroopNames.FoundIn(match), CommandIn(match), phrase);
        }

        return CrewOrder.Match(normalized) is { Success: true } called
            ? VoicePlan.Of(GroupPlan.OfCrew(SiegePhrases.ObjectIn(called), PlanStep.Of(CommandIn(called), phrase)))
            : SiegePhrases.Find(normalized, phrase);
    }

    private static OrderKind CommandIn(Match match) => OrderWords.Commands.Keys.Single(order => match.Groups[order.ToString()].Success);

    private static Regex BuildOrder()
    {
        var troops = $"(?:{Everyone}|(?<All>войско)|{TroopNames.Existing.OneOrSeveral})";
        var phrase = $"(?:{troops} )?{Command}|{Command}{TroopNames.Comma}{troops}|{Command} {Everyone}";
        return new Regex($"^(?:{phrase.Replace(" ", ",? ")})$", RegexOptions.CultureInvariant);
    }
}

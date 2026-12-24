using System.Linq;
using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

public static class SimpleOrders
{
    private const string Everyone = "(?<All>все|всем)";

    private static readonly Regex Order = BuildOrder();

    public static VoicePlan? Find(string phrase)
    {
        if (SpokenText.IsQuestion(phrase) || Order.Match(SpokenText.Normalize(phrase)) is not { Success: true } match)
        {
            return null;
        }

        return VoicePlan.Of(TroopNames.FoundIn(match), OrderWords.Commands.Keys.Single(order => match.Groups[order.ToString()].Success), phrase);
    }

    private static Regex BuildOrder()
    {
        var command = OrderWords.AnyOf(OrderWords.Commands.Select(words => $"(?<{words.Key}>{words.Value}(?: {words.Value})*)"));
        var troops = $"(?:{Everyone}|(?<All>войско)|{TroopNames.Existing.OneOrSeveral})";
        var phrase = $"(?:{troops} )?{command}|{command}{TroopNames.Comma}{troops}|{command} {Everyone}";
        return new Regex($"^(?:{phrase.Replace(" ", ",? ")})$", RegexOptions.CultureInvariant);
    }
}

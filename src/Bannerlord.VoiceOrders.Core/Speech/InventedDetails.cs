using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class InventedDetails
{
    private static readonly IReadOnlyDictionary<Flank, Regex> Sides = new Dictionary<Flank, Regex>
    {
        [Flank.Left] = Stem("лев"),
        [Flank.Middle] = Stem("сред|серед|центр"),
        [Flank.Right] = Stem("прав(?![ьлд]|ил|ит)")
    };

    public static VoicePlan Remove(VoicePlan plan, string phrase)
    {
        var said = SpokenText.Normalize(phrase);
        var numbers = SpokenNumbers.In(phrase);
        foreach (var step in plan.Groups.SelectMany(group => group.Steps))
        {
            if (step.Distance?.Meters is { } meters && !numbers.Contains(meters))
            {
                step.ForgetDistance();
            }

            if (step.Object is { Side: { } side } siegeObject && !Sides[side].IsMatch(said))
            {
                siegeObject.ForgetSide();
            }
        }

        return plan;
    }

    private static Regex Stem(string stem) => new(stem, RegexOptions.CultureInvariant);
}

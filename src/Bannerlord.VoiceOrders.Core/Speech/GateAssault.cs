using System.Linq;
using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class GateAssault
{
    private static readonly Regex OntoTheGate = new(@"\bна(?: \w+)? ворота\b", RegexOptions.CultureInvariant);
    private static readonly Regex NearTheGate = new(@"\bворот(?:ам)?\b|\b(?:охран|оборон|прикр|защи|держ|удерж|карауль|стереги)\w*", RegexOptions.CultureInvariant);

    public static VoicePlan BreakInsteadOfGuarding(VoicePlan plan, string phrase)
    {
        var words = SpokenText.Normalize(phrase);
        if (!OntoTheGate.IsMatch(words) || NearTheGate.IsMatch(words))
        {
            return plan;
        }

        foreach (var step in plan.Groups.SelectMany(group => group.Steps).Where(IsAtTheGate))
        {
            step.DestroyInstead();
        }

        return plan;
    }

    private static bool IsAtTheGate(PlanStep step) => step is { Order: OrderKind.Guard, Object.Kind: SiegeObjectKind.Gate };
}

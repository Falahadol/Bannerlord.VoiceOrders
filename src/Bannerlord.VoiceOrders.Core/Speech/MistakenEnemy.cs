using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class MistakenEnemy
{
    private static readonly Regex ToTheGate = new(@"\bк(?: \w+)? воротам\b", RegexOptions.CultureInvariant);
    private static readonly Regex Enemy = new(@"\b(?:враг|противник|неприятел|(?:их|им|ими|них|ним|ними)\b)", RegexOptions.CultureInvariant);

    public static VoicePlan ReplaceWithTheGate(VoicePlan plan, string phrase, BattleReport? report)
    {
        if (report is { IsAssault: true }
            && plan.Groups.Count == 1
            && plan.Groups[0].Steps.Count == 1
            && plan.Groups[0].Steps[0] is var step
            && IsJustToTheEnemy(step)
            && IsOnlyTheGateNamed(SpokenText.Normalize(phrase)))
        {
            step.GuardInstead(PlanObject.Of(SiegeObjectKind.Gate, null, false));
        }

        return plan;
    }

    private static bool IsJustToTheEnemy(PlanStep step) =>
        step is
        {
            Order: OrderKind.MoveTo,
            Target: { Side: TargetSide.Enemy, Formation: FormationKind.All },
            Object: null,
            Approach: null,
            Distance: null,
            WaitFor: null
        };

    private static bool IsOnlyTheGateNamed(string phrase) => ToTheGate.IsMatch(phrase) && !Enemy.IsMatch(ToTheGate.Replace(phrase, ""));
}

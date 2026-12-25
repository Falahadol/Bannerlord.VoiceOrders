using System.Linq;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class FlankAttack
{
    public static VoicePlan LeadAroundTheEnemy(VoicePlan plan)
    {
        foreach (var steps in plan.Groups.Select(group => group.Steps))
        {
            foreach (var (step, next) in steps.Zip(steps.Skip(1), (step, next) => (step, next)))
            {
                if (IsToOurFlank(step) && next is { Order: OrderKind.Charge or OrderKind.Melee, WaitFor: null })
                {
                    step.GoAgainst(next.Target?.Formation ?? FormationKind.All);
                }
            }
        }

        return plan;
    }

    private static bool IsToOurFlank(PlanStep step) =>
        step is
        {
            Order: OrderKind.MoveTo,
            Target: { Side: TargetSide.Own, Formation: FormationKind.All },
            Approach: Approach.Left or Approach.Right
        };
}

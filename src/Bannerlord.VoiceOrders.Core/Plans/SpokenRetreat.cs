using System;
using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Plans;

internal static class SpokenRetreat
{
    private const string FallBackStem = "отступ";

    private static readonly string[] FleeWords = ["бег", "беж", "спас", "поля боя", "из боя"];

    public static void ReadAsFallBack(IReadOnlyList<PlanStep> steps)
    {
        if (!steps.Any(step => Mentions(step, FallBackStem)))
        {
            return;
        }

        foreach (var step in steps.Where(step => step.Order == OrderKind.Retreat && !FleeWords.Any(word => Mentions(step, word))))
        {
            step.FallBackInstead();
        }
    }

    private static bool Mentions(PlanStep step, string word) =>
        step.Said.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
}

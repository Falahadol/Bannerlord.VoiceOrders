using System;
using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Events;

public static class GrudgeWords
{
    private const int MaxReasons = 2;

    public static string Tell(IEnumerable<Grudge> grudges, bool isOffenderFemale) => Explain(grudges, isOffenderFemale, "мою", "меня", "мой");

    public static string Remind(IEnumerable<Grudge> grudges, bool isOffenderFemale) => Explain(grudges, isOffenderFemale, "твою", "тебя", "твой");

    private static string Explain(IEnumerable<Grudge> grudges, bool isOffenderFemale, string her, string whom, string his)
    {
        var reasons = grudges.Select(grudge => Explain(grudge, isOffenderFemale, her, whom, his)).Distinct().Take(MaxReasons).ToList();
        var pronoun = isOffenderFemale ? "Она" : "Он";
        return $"{pronoun} {string.Join(" и ", reasons)}.";
    }

    private static string Explain(Grudge grudge, bool isFemale, string her, string whom, string his) => (grudge.Cause, isFemale) switch
    {
        (GrudgeCause.Raid, false) => $"сжёг {her} деревню {grudge.About}",
        (GrudgeCause.Raid, true) => $"сожгла {her} деревню {grudge.About}",
        (GrudgeCause.Defeat, false) => $"разбил {his} отряд",
        (GrudgeCause.Defeat, true) => $"разбила {his} отряд",
        (GrudgeCause.Captivity, false) => $"держал {whom} в плену",
        (GrudgeCause.Captivity, true) => $"держала {whom} в плену",
        (GrudgeCause.KinExecuted, false) => $"казнил {her} родню: {grudge.About}",
        (GrudgeCause.KinExecuted, true) => $"казнила {her} родню: {grudge.About}",
        (GrudgeCause.Betrayal, false) => $"обманул {whom}",
        (GrudgeCause.Betrayal, true) => $"обманула {whom}",
        (GrudgeCause.SentHunter, false) => $"нанял людей против {whom}",
        (GrudgeCause.SentHunter, true) => $"наняла людей против {whom}",
        _ => throw new ArgumentOutOfRangeException(nameof(grudge), grudge.Cause, "unknown cause")
    };
}

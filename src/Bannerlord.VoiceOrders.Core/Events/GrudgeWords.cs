using System;
using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Events;

public static class GrudgeWords
{
    private const int MaxReasons = 2;

    public static string Tell(IEnumerable<Grudge> grudges, bool isOffenderFemale) => Explain(grudges, isOffenderFemale, "мою", "меня", "мой", isOffenderFemale ? "Она" : "Он");

    public static string Remind(IEnumerable<Grudge> grudges, bool isOffenderFemale) => Explain(grudges, isOffenderFemale, "твою", "тебя", "твой", isOffenderFemale ? "Она" : "Он");

    public static string RemindOfPlayer(IEnumerable<Grudge> grudges, bool isPlayerFemale) => Explain(grudges, isPlayerFemale, "твою", "тебя", "твой", "Собеседник");

    public static string Accuse(IEnumerable<Grudge> grudges, bool isOffenderFemale, bool isHolderFemale) => Report(grudges, isOffenderFemale, isHolderFemale, "Ты");

    public static string ReportOnPlayer(IEnumerable<Grudge> grudges, bool isPlayerFemale, bool isHolderFemale) => Report(grudges, isPlayerFemale, isHolderFemale, "Собеседник");

    private static string Report(IEnumerable<Grudge> grudges, bool isOffenderFemale, bool isHolderFemale, string who)
    {
        var holder = isHolderFemale ? "её" : "его";
        return Explain(grudges, isOffenderFemale, holder, holder, holder, who);
    }

    private static string Explain(IEnumerable<Grudge> grudges, bool isOffenderFemale, string her, string whom, string his, string who)
    {
        var reasons = grudges.Select(grudge => Explain(grudge, isOffenderFemale, her, whom, his)).Distinct().Take(MaxReasons).ToList();
        return reasons.Count > 0 ? $"{who} {string.Join(" и ", reasons)}." : "";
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
        (GrudgeCause.SentHunter, false) => $"нанял людей, чтобы поймать {whom}",
        (GrudgeCause.SentHunter, true) => $"наняла людей, чтобы поймать {whom}",
        _ => throw new ArgumentOutOfRangeException(nameof(grudge), grudge.Cause, "unknown cause")
    };
}

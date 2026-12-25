using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.Localization;

namespace Bannerlord.VoiceOrders.Events;

internal sealed class EventLines
{
    public const string MainState = "hero_main_options";
    public const string End = "close_window";

    private const string StartState = "start";
    private const int OptionPriority = 110;
    private const int FirstLinePriority = 600;

    private readonly CampaignGameStarter _starter;
    private string _reply = "";

    public EventLines(CampaignGameStarter starter) => _starter = starter;

    public static Hero? Partner => Hero.OneToOneConversationHero;

    public static string ByPartner(string male, string female) => Partner!.IsFemale ? female : male;

    public static void Leave()
    {
        if (PlayerEncounter.Current is not null)
        {
            PlayerEncounter.LeaveEncounter = true;
        }
    }

    public void Greet(string id, string to, Func<bool> isPossible, Func<string> line, Action? onSaid = null) =>
        _starter.AddDialogLine(id, StartState, to, "{=!}{VO_REPLY}", () => isPossible() && Show(line()), onSaid is null ? null : () => onSaid(), FirstLinePriority);

    public void Say(string id, string from, string to, string text, Func<bool>? isPossible, Func<string> answer) => Say(id, from, () => to, new[] { to }, text, isPossible, answer);

    public void SayAndMaybeEnd(string id, string from, string text, Func<bool>? isPossible, Func<bool> isEnd, Func<string> answer) =>
        Say(id, from, () => isEnd() ? End : from, new[] { End, from }, text, isPossible, answer);

    private static bool Show(string line)
    {
        MBTextManager.SetTextVariable("VO_REPLY", line);
        return true;
    }

    private void Say(string id, string from, Func<string> pickNext, string[] all, string text, Func<bool>? isPossible, Func<string> answer)
    {
        var between = $"{id}_reply";
        var next = "";
        _starter.AddPlayerLine(id, from, between, $"{{=!}}{text}", isPossible is null ? null : () => isPossible(), Choose, OptionPriority);
        foreach (var to in all)
        {
            _starter.AddDialogLine($"{between}_{to}", between, to, "{=!}{VO_REPLY}", () => next == to && Show(_reply), null);
        }

        void Choose()
        {
            _reply = answer();
            next = pickNext();
        }
    }
}

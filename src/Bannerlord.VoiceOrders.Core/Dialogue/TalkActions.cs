using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Events;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class TalkActions
{
    private const string Farewell = " (игрок прощается и уходит)";
    private const string Door = " (игрок просит о разговоре, но не говорит о чём)";
    private const string OfferOfHelp = " (игрок сам предлагает помочь тебе; если он просит помощи у тебя, это не оно)";
    private const string OfferOfHelpId = "hero_give_issue";

    private static readonly Dictionary<string, string> Meanings = new()
    {
        ["lord_ask_ruling_philosophy"] = "только о политике; кто ты, новости, война и народы — не оно",
        ["main_option_prisoner_interaction"] = "игрок просит пустить его к пленнику; сколько их и кто они — не оно",
        ["lord_player_play_game"] = "игрок зовёт сыграть сейчас; как ты играешь — не оно",
        ["tavernkeeper_talk_to_get_quest"] = "игрок ищет работу или поручение для себя",
        [DiscussionDoor.WayBack] = "игрок передумал говорить об этом"
    };

    private readonly IReadOnlyList<TalkOption> _unavailable;

    public TalkActions(IReadOnlyList<TalkOption> options)
    {
        Available = options.Where(option => option.Answer.IsAvailable).ToList();
        _unavailable = options.Where(option => !option.Answer.IsAvailable).ToList();
    }

    public IReadOnlyList<TalkOption> Available { get; }

    public string Describe()
    {
        var lines = new List<string> { "Действия:" };
        lines.AddRange(Available.Select((option, index) => $"{index + 1}. {option.Answer.Text}{Explain(option)}"));
        if (_unavailable.Count > 0)
        {
            lines.Add("Сейчас нельзя:");
            lines.AddRange(_unavailable.Select(option => option.Answer.Hint.Length > 0 ? $"- {option.Answer.Text} ({option.Answer.Hint})" : $"- {option.Answer.Text}"));
        }

        lines.Add("Примеры для этого меню:");
        lines.AddRange(TalkExamples.For(Available));
        return string.Join("\n", lines);
    }

    private static string Explain(TalkOption option) => option.Id switch
    {
        DiscussionDoor.PeacefulDoor => Door,
        OfferOfHelpId => OfferOfHelp,
        _ when Meanings.TryGetValue(option.Id, out var meaning) => $" ({meaning})",
        _ when ContractHints.For(option.Id) is { } hint => $" ({hint})",
        _ => TalkExits.IsFarewell(option) ? Farewell : ""
    };
}

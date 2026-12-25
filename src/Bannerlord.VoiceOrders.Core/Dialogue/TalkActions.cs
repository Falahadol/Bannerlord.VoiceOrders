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

        return string.Join("\n", lines);
    }

    private static string Explain(TalkOption option) => option.Id switch
    {
        DiscussionDoor.PeacefulDoor => Door,
        OfferOfHelpId => OfferOfHelp,
        _ when ContractHints.For(option.Id) is { } hint => $" ({hint})",
        _ => TalkExits.IsFarewell(option) ? Farewell : ""
    };
}

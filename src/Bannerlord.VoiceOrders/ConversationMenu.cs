using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;
using TaleWorlds.CampaignSystem.ViewModelCollection.Conversation;

namespace Bannerlord.VoiceOrders;

internal sealed class ConversationMenu : IAnswerMenu
{
    private readonly Func<MissionConversationVM?> _findScreen;
    private readonly List<ConversationItemVM> _items;

    private ConversationMenu(Func<MissionConversationVM?> findScreen, MissionConversationVM screen)
    {
        _findScreen = findScreen;
        _items = screen.AnswerList.ToList();
        PartnerLine = PlainText.From(screen.DialogText ?? "");
        Answers = _items.Select(item => new AnswerOption(item.ItemText, item.IsEnabled, item.OptionHint?.HintText?.ToString() ?? "")).ToList();
    }

    public string PartnerLine { get; }

    public IReadOnlyList<AnswerOption> Answers { get; }

    public bool IsOpen =>
        _findScreen() is { } screen
        && screen.AnswerList.SequenceEqual(_items)
        && !IsChosen(screen);

    public static bool IsShownOn(MissionConversationVM? screen) => screen is { AnswerList.Count: > 0 } && !IsChosen(screen);

    public static ConversationMenu? Find(Func<MissionConversationVM?> findScreen)
    {
        var screen = findScreen();
        return IsShownOn(screen) ? new ConversationMenu(findScreen, screen!) : null;
    }

    public void Choose(int index) => _items[index].ExecuteAction();

    private static bool IsChosen(MissionConversationVM screen) =>
        screen.AnswerList.Any(item => item.PersuasionItem is { IsPersuasionResultReady: true });
}

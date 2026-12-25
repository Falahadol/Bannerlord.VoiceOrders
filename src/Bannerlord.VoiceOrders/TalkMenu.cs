using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.ViewModelCollection.Conversation;

namespace Bannerlord.VoiceOrders;

internal sealed class TalkMenu : ITalkMenu
{
    private static readonly string[] TalkStates =
    {
        "hero_main_options",
        DiscussionDoor.RoomState,
        "player_responds_to_surrender_demand",
        "defeated_lord_answer",
        "freed_lord_answer",
        "player_wants_to_sponsor_call_to_war_list_kingdoms",
        "weaponsmith_talk_player",
        "caravan_talk",
        "player_caravan_talk_start"
    };

    private readonly ConversationMenu _answers;
    private readonly MissionConversationVM _screen;

    private TalkMenu(ConversationMenu answers, MissionConversationVM screen, IReadOnlyList<TalkOption> visible, IReadOnlyList<TalkOption> options)
    {
        _answers = answers;
        _screen = screen;
        Visible = visible;
        Options = options;
    }

    public IReadOnlyList<TalkOption> Visible { get; }

    public IReadOnlyList<TalkOption> Options { get; }

    public bool IsOpen => _answers.IsOpen;

    public string LordLine
    {
        get => _screen.DialogText;
        set => _screen.DialogText = value;
    }

    public static TalkMenu? Find(Func<MissionConversationVM?> findScreen)
    {
        if (findScreen() is not { } screen || ConversationMenu.Find(findScreen) is not { } answers || !ConversationPartner.CanTalkFreely)
        {
            return null;
        }

        var manager = Campaign.Current.ConversationManager;
        if (!TalkStates.Any(state => manager.ActiveToken == manager.GetStateIndex(state)))
        {
            return null;
        }

        var visible = ReadOptions(manager);
        var options = DiscussionDoor.FindIn(visible) is { } door
            ? DiscussionDoor.Open(visible, door, LookBehindDoor(manager))
            : visible;
        return new TalkMenu(answers, screen, visible, options);
    }

    public void Choose(TalkOption visibleOption) => _answers.Choose(Visible.TakeWhile(option => option != visibleOption).Count());

    private static List<TalkOption> LookBehindDoor(ConversationManager manager)
    {
        var here = manager.ActiveToken;
        try
        {
            manager.ActiveToken = manager.GetStateIndex(DiscussionDoor.RoomState);
            manager.GetPlayerSentenceOptions();
            return ReadOptions(manager);
        }
        finally
        {
            manager.ActiveToken = here;
            manager.GetPlayerSentenceOptions();
        }
    }

    private static List<TalkOption> ReadOptions(ConversationManager manager) =>
        manager.CurOptions
            .Select(option => new TalkOption(option.Id, new AnswerOption(option.Text.ToString(), option.IsClickable, option.HintText?.ToString() ?? "")))
            .ToList();
}

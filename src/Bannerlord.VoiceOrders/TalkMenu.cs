using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.ViewModelCollection.Conversation;

namespace Bannerlord.VoiceOrders;

internal sealed class TalkMenu : ITalkMenu
{
    private static readonly string[] TalkStates =
    {
        "hero_main_options",
        ContractTalk.OfferState,
        ContractTalk.PreyState,
        ContractTalk.RansomState,
        CaptainTalk.CaptainState,
        CaptainTalk.BeatenState,
        CaptainTalk.AudienceState,
        CaptainTalk.FeudState,
        RiderTalk.RiderState,
        SquadTalk.SquadState,
        SquadTalk.DeliveryState,
        OrderTalk.ListState,
        OrderTalk.DealState,
        DiscussionDoor.RoomState,
        "player_responds_to_surrender_demand",
        "defeated_lord_answer",
        "freed_lord_answer",
        "player_wants_to_sponsor_call_to_war_list_kingdoms",
        "weaponsmith_talk_player",
        "caravan_talk",
        "player_caravan_talk_start",
        "village_farmer_talk",
        "bandit_attacker",
        "bandit_defender",
        "patrol_talk_start_1",
        "disbanding_leaderless_party_start_response",
        "tavernkeeper_talk",
        "tavernmaid_talk",
        "taverngamehost_talk",
        "talk_bard_player",
        "mercenary_tavern_talk",
        "ransom_broker_talk",
        "arena_master_talk",
        "blacksmith_player",
        "barber_question1",
        "castle_guard_talk",
        "prison_guard_talk",
        "shopworker_npc_player",
        "player_options",
        "alley_talk_start",
        "alley_player_owned_start",
        "town_or_village_player",
        "town_or_village_children_player_no_rhyme"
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
        if (findScreen() is not { } screen || ConversationMenu.Find(findScreen) is not { } answers)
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

using Bannerlord.VoiceOrders.Core.Dialogue;
using TaleWorlds.CampaignSystem;

namespace Bannerlord.VoiceOrders;

internal sealed class ConversationLord : IConversationLord
{
    public object? Partner => Conversation.IsInProgress ? Hero.OneToOneConversationHero : null;

    public ITalkMenu? FindMenu() => TalkMenu.Find(() => Conversation.FocusedScreen);

    public LordFacts ReadFacts() => LordFactsReader.Read(Hero.OneToOneConversationHero);

    public LordState ReadState() => LordFactsReader.ReadState(Hero.OneToOneConversationHero);

    public LordMemory? OpenMemory() => LordMeetingsBehavior.Current?.OpenMemory(Hero.OneToOneConversationHero);

    public string? TakeOutcome() => LordMeetingsBehavior.Current?.TakeOutcome();
}

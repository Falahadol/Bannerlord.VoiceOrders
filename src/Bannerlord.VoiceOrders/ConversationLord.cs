using Bannerlord.VoiceOrders.Core.Dialogue;
using TaleWorlds.CampaignSystem;

namespace Bannerlord.VoiceOrders;

internal sealed class ConversationLord : IConversationLord
{
    public object? Partner => Conversation.IsInProgress ? ConversationPartner.Current : null;

    public ITalkMenu? FindMenu() => TalkMenu.Find(() => Conversation.FocusedScreen);

    public LordFacts ReadFacts() =>
        Hero.OneToOneConversationHero switch
        {
            null => TraderFactsReader.Read(ConversationPartner.Trader!, ConversationPartner.Caravan),
            { IsMerchant: true } merchant => TraderFactsReader.Read(merchant),
            var lord => LordFactsReader.Read(lord)
        };

    public LordState ReadState() =>
        Hero.OneToOneConversationHero is { } hero ? LordFactsReader.ReadState(hero) : TraderFactsReader.ReadState(ConversationPartner.Caravan);

    public LordMemory? OpenMemory() => Hero.OneToOneConversationHero is { } hero ? LordMeetings.Current?.OpenMemory(hero) : null;

    public string? TakeOutcome() => LordMeetings.Current?.TakeOutcome();
}

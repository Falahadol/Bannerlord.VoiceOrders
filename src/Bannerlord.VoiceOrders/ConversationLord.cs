using System.Collections.Generic;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Events;
using TaleWorlds.CampaignSystem;

namespace Bannerlord.VoiceOrders;

internal sealed class ConversationLord : IConversationLord
{
    public object? Partner => Conversation.IsInProgress ? ConversationPartner.Current : null;

    public ITalkMenu? FindMenu() => TalkMenu.Find(() => Conversation.FocusedScreen);

    public LordFacts ReadFacts() =>
        Hero.OneToOneConversationHero switch
        {
            null => CommonerFactsReader.Read(ConversationPartner.Agent!, ConversationPartner.Party),
            { IsLord: true } lord => LordFactsReader.Read(lord),
            var commoner => CommonerFactsReader.Read(commoner)
        };

    public IReadOnlyList<string> ReadNames() => NamesInTalk.Of(Hero.OneToOneConversationHero);

    public LordState ReadState() =>
        Hero.OneToOneConversationHero is { } hero ? LordFactsReader.ReadState(hero) : CommonerFactsReader.ReadState(ConversationPartner.Party);

    public LordMemory? OpenMemory() => Hero.OneToOneConversationHero is { } hero ? LordMeetings.Current?.OpenMemory(hero) : null;

    public string? TakeOutcome() => LordMeetings.Current?.TakeOutcome();

    public void OnReplied(string reply)
    {
        if (Hero.OneToOneConversationHero is { } hero)
        {
            HuntCampaign.Current?.OnReplied(hero, reply);
        }
    }
}

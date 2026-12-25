using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace Bannerlord.VoiceOrders;

internal static class ConversationPartner
{
    public static object? Current => (object?)Hero.OneToOneConversationHero ?? Agent;

    public static IAgent? Agent => Campaign.Current.ConversationManager.OneToOneConversationAgent;

    public static MobileParty? Party => MobileParty.ConversationParty;
}

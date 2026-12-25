using System;
using FluentAssertions;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class ConversationPartnerTests : IDisposable
{
    private readonly GameConversation _conversation = new();

    public void Dispose() => _conversation.Dispose();

    [Theory]
    [InlineData(Occupation.Lord, true, true)]
    [InlineData(Occupation.Merchant, true, true)]
    [InlineData(Occupation.GoodsTrader, false, true)]
    [InlineData(Occupation.Weaponsmith, false, true)]
    [InlineData(Occupation.Armorer, false, true)]
    [InlineData(Occupation.HorseTrader, false, true)]
    [InlineData(Occupation.GangLeader, true, false)]
    [InlineData(Occupation.Villager, false, false)]
    [InlineData(Occupation.CaravanGuard, false, false)]
    public void Lords_and_traders_can_talk_freely(Occupation occupation, bool isHero, bool canTalk)
    {
        _conversation.TalkTo(occupation, isHero);

        ConversationPartner.CanTalkFreely.Should().Be(canTalk);
    }

    [Fact]
    public void Caravan_can_talk_freely()
    {
        var caravan = Internals.CreateWithoutEngine<MobileParty>().With("IsCaravan", true);

        _conversation.TalkTo(Occupation.CaravanGuard, false, caravan);

        ConversationPartner.CanTalkFreely.Should().BeTrue();
        ConversationPartner.Current.Should().NotBeNull("the talk has to be told apart from the next one");
    }
}

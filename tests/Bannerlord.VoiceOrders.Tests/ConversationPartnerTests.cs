using System;
using System.Linq;
using FluentAssertions;
using TaleWorlds.CampaignSystem;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class ConversationPartnerTests : IDisposable
{
    private readonly GameConversation _conversation = new();

    public void Dispose() => _conversation.Dispose();

    [Theory]
    [InlineData(Occupation.Lord, true)]
    [InlineData(Occupation.GangLeader, true)]
    [InlineData(Occupation.Villager, false)]
    [InlineData(Occupation.Bandit, false)]
    public void Everyone_is_told_apart_from_the_next_one(Occupation occupation, bool isHero)
    {
        _conversation.TalkTo(occupation, isHero);
        var first = ConversationPartner.Current;
        first.Should().NotBeNull();

        _conversation.TalkTo(occupation, isHero);

        ConversationPartner.Current.Should().NotBeNull().And.NotBeSameAs(first);
    }

    [Fact]
    public void Everyone_met_in_the_game_knows_their_trade()
    {
        var withoutTrade = new[] { Occupation.NotAssigned, Occupation.Lord, Occupation.BannerBearer, Occupation.Special, Occupation.NumberOfOccupations };

        Enum.GetValues(typeof(Occupation)).Cast<Occupation>().Where(occupation => OccupationName.Of(occupation) is null).Should().BeEquivalentTo(withoutTrade);
    }
}

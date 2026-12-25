using System;
using FluentAssertions;
using TaleWorlds.CampaignSystem.ViewModelCollection.Conversation;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class FarewellPagesTests : IDisposable
{
    private const string Farewell = "player_is_leaving_neutral_or_friendly";
    private const string Question = "lord_ask_ruling_philosophy";

    private readonly GameConversation _conversation = new();
    private readonly FarewellPages _pages;
    private TimeSpan _now;
    private bool _isLordSpeaking;

    public FarewellPagesTests() => _pages = new FarewellPages(() => _now, () => _isLordSpeaking);

    public void Dispose() => _conversation.Dispose();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Last_words_after_a_farewell_close_by_themselves(bool isOnMap)
    {
        if (isOnMap)
        {
            _conversation.ShowOnMap();
        }

        Choose(1);

        Wait(2);
        _conversation.PagesTurned.Should().Be(0, "there must be time to read the last words");
        Wait(2);
        _conversation.PagesTurned.Should().Be(1);
    }

    [Fact]
    public void Lord_is_not_interrupted()
    {
        Choose(1);
        _isLordSpeaking = true;
        Wait(10);
        _conversation.PagesTurned.Should().Be(0);

        _isLordSpeaking = false;
        Wait(1);

        _conversation.PagesTurned.Should().Be(1);
    }

    [Fact]
    public void Other_answers_wait_for_the_player()
    {
        Choose(0);
        Wait(20);

        _conversation.PagesTurned.Should().Be(0);
    }

    [Fact]
    public void Farewell_is_forgotten_with_the_conversation()
    {
        Choose(1);
        _conversation.End();
        Wait(1);
        _conversation.Resume();

        Wait(20);

        _conversation.PagesTurned.Should().Be(0, "the first words of the next conversation are not a farewell");
    }

    [Fact]
    public void Nothing_is_clicked_under_another_window()
    {
        Choose(1);
        Wait(1);
        _conversation.CoverWithAnotherLayer();

        Wait(20);

        _conversation.PagesTurned.Should().Be(0);
    }

    private void Choose(int index)
    {
        _conversation.OfferIds(Question, Farewell);
        _conversation.Offer(_conversation.Item("Что вы думаете о политике?"), _conversation.Item("Мне пора идти."));
        _pages.Tick();
        _conversation.ShowReplyTo(index);
        _pages.Tick();
    }

    private void Wait(int seconds)
    {
        for (var second = 0; second < seconds; second++)
        {
            _now += TimeSpan.FromSeconds(1);
            _pages.Tick();
        }
    }
}

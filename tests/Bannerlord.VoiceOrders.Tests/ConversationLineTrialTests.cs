using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Tests;
using FluentAssertions;
using TaleWorlds.CampaignSystem.ViewModelCollection.Conversation;
using TaleWorlds.Library;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class ConversationLineTrialTests : IDisposable
{
    private const string GameLine = "Что вам угодно?";

    private readonly GameConversation _conversation = new();
    private readonly FakeTalkKey _key = new();
    private readonly List<string> _messages = new();
    private readonly ConversationLineTrial _trial;

    public ConversationLineTrialTests()
    {
        InformationManager.DisplayMessageInternal += OnMessage;
        _trial = new ConversationLineTrial(_key);
        _conversation.Offer(_conversation.Item("Есть работа?"), _conversation.Item("Прощай."));
        _conversation.Screen.DialogText = GameLine;
    }

    public void Dispose()
    {
        InformationManager.DisplayMessageInternal -= OnMessage;
        _conversation.Dispose();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Key_replaces_the_line_and_brings_it_back(bool isOnMap)
    {
        if (isOnMap)
        {
            _conversation.ShowOnMap();
        }

        var shown = Enumerable.Range(0, 3).Select(_ =>
        {
            Press();
            return _conversation.Screen.DialogText;
        });

        shown.Should().Equal(ConversationLineTrial.ShortLine, ConversationLineTrial.LongLine, GameLine);
    }

    [Fact]
    public void Window_is_told_about_the_new_line()
    {
        var updates = new List<object>();
        _conversation.Screen.PropertyChangedWithValue += (_, change) => updates.Add(change.Value);

        Press();

        updates.Should().Equal(new object[] { ConversationLineTrial.ShortLine }, "the window redraws a line only after this notification");
    }

    [Fact]
    public void Answers_stay_open_and_can_be_chosen()
    {
        var menu = ConversationMenu.Find(() => Conversation.FocusedScreen)!;

        Press();

        menu.IsOpen.Should().BeTrue("a voice answer in progress must survive the new line");
        menu.Choose(1);
        _conversation.Clicked.Should().Equal("Прощай.");
    }

    [Fact]
    public void Held_key_replaces_the_line_once()
    {
        Press();
        _key.Hold();
        _trial.Tick();

        _conversation.Screen.DialogText.Should().Be(ConversationLineTrial.ShortLine);
    }

    [Theory]
    [InlineData("no answers")]
    [InlineData("covered")]
    [InlineData("barter")]
    [InlineData("persuasion")]
    public void Line_stays_when_the_player_cannot_answer(string reason)
    {
        switch (reason)
        {
            case "no answers":
                _conversation.Offer();
                break;
            case "covered":
                _conversation.CoverWithAnotherLayer();
                break;
            case "barter":
                _conversation.ShowOnMap(isBarterActive: true);
                break;
            default:
                _conversation.Screen.AnswerList[0].With(
                    "_persuasionItem", Internals.CreateWithoutEngine<PersuasionOptionVM>().With("_isPersuasionResultReady", true));
                break;
        }

        Press();

        _conversation.Screen.DialogText.Should().Be(GameLine);
        _messages.Should().Equal("Voice Orders: trial, there is no line to change now");
    }

    [Fact]
    public void Key_does_nothing_outside_of_a_conversation()
    {
        _conversation.End();

        Press();

        _conversation.Screen.DialogText.Should().Be(GameLine);
        _messages.Should().BeEmpty();
    }

    private void Press()
    {
        _key.Press();
        _trial.Tick();
        _key.Release();
        _trial.Tick();
    }

    private void OnMessage(InformationMessage message) => _messages.Add(message.Information);
}

using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;
using FluentAssertions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class LordTalkTests
{
    private const string FirstLine = "Что вам угодно?";

    private static readonly TalkOption Bye = Option("player_is_leaving_neutral_or_friendly", "Мне пора.");
    private static readonly TalkOption Door = Option("main_option_discussions_3", "Я хочу кое-что обсудить.");
    private static readonly TalkOption Barter = Option("hero_barter", "У меня есть предложение.");
    private static readonly TalkOption Fire = Option("player_want_to_fire_mercenary", "Я расторгаю договор.");
    private static readonly TalkOption Surrender = Option("player_is_leaving_surrender", "Не нападайте! Мы сдаёмся.");

    private readonly List<string> _messages = new();
    private readonly List<string> _outcomes = new();
    private readonly LordTalk _talk;

    public LordTalkTests() => _talk = new LordTalk(_messages.Add, _outcomes.Add);

    [Theory]
    [InlineData("Да.", "решено: «Я расторгаю договор.»")]
    [InlineData("Нет.", "игрок не подтвердил: «Я расторгаю договор.»")]
    [InlineData("А что взамен?", "игрок не подтвердил: «Я расторгаю договор.»")]
    public void Answer_to_the_lords_question_leaves_an_outcome(string phrase, string outcome)
    {
        var menu = new FakeTalkMenu(Bye, Fire);
        Decide(menu, Fire);
        _outcomes.Should().BeEmpty();

        _talk.TryAnswerQuestion(phrase);

        _outcomes.Should().Equal(outcome);
    }

    [Fact]
    public void Reply_without_an_action_replaces_only_the_line()
    {
        var menu = new FakeTalkMenu(Bye);

        Decide(menu, null);

        menu.LordLine.Should().Be("Ответ лорда.");
        menu.Chosen.Should().BeEmpty();
    }

    [Fact]
    public void Harmless_action_is_chosen_at_once()
    {
        var menu = new FakeTalkMenu(Bye);

        Decide(menu, Bye);

        menu.Chosen.Should().Equal(Bye);
        menu.LordLine.Should().Be(FirstLine);
    }

    [Theory]
    [InlineData("main_option_discussions_2")]
    [InlineData("player_is_leaving_surrender")]
    [InlineData("player_prisoner_talk_let_go")]
    [InlineData("talk_lord_defeat_to_lord_release")]
    [InlineData("talk_lord_defeat_to_lord_release_noncom")]
    [InlineData("player_want_to_fire_mercenary")]
    [InlineData("player_wants_to_sponsor_call_to_war_proposals")]
    [InlineData("adg:12")]
    public void Immediate_action_waits_for_agreement(string id)
    {
        var option = Option(id, "Плачу 40 000 динаров.");
        var menu = new FakeTalkMenu(option);

        Decide(menu, option);

        menu.Chosen.Should().BeEmpty();
        menu.LordLine.Should().Contain("Плачу 40 000 динаров.").And.EndWith("Решено?");
        _talk.TryAnswerQuestion("Да, решено.").Should().BeTrue();
        menu.Chosen.Should().Equal(option);
    }

    [Theory]
    [InlineData("Нет.", true)]
    [InlineData("Да?", false)]
    [InlineData("Да нет, я пошутил.", false)]
    [InlineData("Да, но сначала поговорим о мире.", false)]
    [InlineData("Где мои ключи?", false)]
    [InlineData("", false)]
    public void Anything_but_a_clear_yes_cancels(string phrase, bool isWholeAnswer)
    {
        var menu = new FakeTalkMenu(Surrender);
        Decide(menu, Surrender);

        _talk.TryAnswerQuestion(phrase).Should().Be(isWholeAnswer, "the rest may be a new request");

        menu.Chosen.Should().BeEmpty();
        menu.LordLine.Should().Be(FirstLine);
        _talk.TryAnswerQuestion("Да.").Should().BeFalse("a late yes must not revive the cancelled action");
    }

    [Fact]
    public void Agreement_does_not_reach_another_menu()
    {
        var menu = new FakeTalkMenu(Surrender);
        Decide(menu, Surrender);
        menu.IsOpen = false;

        _talk.TryAnswerQuestion("Да.");

        menu.Chosen.Should().BeEmpty();
    }

    [Fact]
    public void Action_behind_the_door_is_chosen_when_the_room_opens()
    {
        var (hub, barter) = Hub(Barter);
        Decide(hub, barter);
        _talk.Tick(hub);
        hub.Chosen.Should().Equal(Door);

        var room = new FakeTalkMenu(Bye, Barter);
        _talk.Tick(null);
        _talk.Tick(room);
        _talk.Tick(new FakeTalkMenu(Barter));

        room.Chosen.Should().Equal(Barter);
    }

    [Fact]
    public void Action_behind_the_door_is_agreed_before_the_door_opens()
    {
        var (hub, fire) = Hub(Fire);

        Decide(hub, fire);
        hub.Chosen.Should().BeEmpty();
        _talk.TryAnswerQuestion("Да.");

        hub.Chosen.Should().Equal(Door);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Changed_room_stops_the_action(bool isGone)
    {
        var (hub, barter) = Hub(Barter);
        Decide(hub, barter);
        var room = new FakeTalkMenu(isGone ? Bye : new TalkOption(Barter.Id, new AnswerOption(Barter.Answer.Text, false, "Слишком рано.")));

        _talk.Tick(room);

        room.Chosen.Should().BeEmpty();
        _messages.Last().Should().Contain(isGone ? "is not offered any more" : "Слишком рано.");
    }

    [Fact]
    public void Late_decision_is_dropped()
    {
        var menu = new FakeTalkMenu(Bye) { IsOpen = false };

        Decide(menu, Bye);
        Decide(menu, null);

        menu.Chosen.Should().BeEmpty();
        menu.LordLine.Should().Be(FirstLine);
    }

    private static TalkOption Option(string id, string text) => new(id, new AnswerOption(text, true, ""));

    private static (FakeTalkMenu Hub, TalkOption Hidden) Hub(TalkOption inRoom)
    {
        var options = DiscussionDoor.Open(new[] { Door, Bye }, Door, new[] { inRoom });
        return (new FakeTalkMenu(options.ToArray()), options.Single(option => option.Id == inRoom.Id));
    }

    private void Decide(FakeTalkMenu menu, TalkOption? action)
    {
        var actions = new TalkActions(menu.Options);
        var number = action is null ? 0 : actions.Available.ToList().IndexOf(action) + 1;
        var json = new JObject { ["asks"] = "просьба", ["action"] = number, ["reply"] = "Ответ лорда.", ["mood"] = 0 };
        _talk.Follow(TalkDecision.Parse(json.ToString(), actions), menu);
    }
}

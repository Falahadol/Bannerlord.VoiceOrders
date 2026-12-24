using System;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Settings;
using FluentAssertions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class TalkDecisionTests
{
    private readonly TalkOption _door = Option("main_option_discussions_3", "Я хочу кое-что обсудить.");
    private readonly TalkActions _actions;

    public TalkDecisionTests()
    {
        var visible = new[] { Option("hero_give_issue", "Есть работа?"), _door, Option("main_option_discussions_1", "Я хочу вступить в вашу армию.", "Армия полна.") };
        var room = new[] { Option("hero_barter", "У меня есть <b>предложение</b>."), Option("hero_special_request", "Неважно.") };
        _actions = new TalkActions(DiscussionDoor.Open(visible, _door, room));
    }

    [Fact]
    public void Model_sees_the_room_instead_of_the_door()
    {
        _actions.Describe().Should().Be(
            "Действия:\n1. Есть работа?\n2. У меня есть предложение.\nСейчас нельзя:\n- Я хочу вступить в вашу армию. (Армия полна.)");
    }

    [Fact]
    public void Number_skips_unavailable_actions()
    {
        var action = Parse("давай меняться", 2, "", 1).Action!;

        action.Id.Should().Be("hero_barter");
        action.Door.Should().BeSameAs(_door);
    }

    [Fact]
    public void Schema_offers_only_available_numbers_and_asks_for_the_request_first()
    {
        var schema = TalkDecision.SchemaFor(_actions, MicrophoneMode.PushToTalk);

        schema.SelectToken("properties.action.enum")!.Values<int>().Should().Equal(0, 1, 2);
        schema.SelectToken("properties.mood.enum")!.Values<int>().Should().Equal(-2, -1, 0, 1, 2);
        ((JObject)schema["properties"]!).Properties().Select(property => property.Name).Should().Equal("asks", "action", "reply", "mood");
    }

    [Fact]
    public void Always_open_microphone_makes_the_model_name_the_listener_first()
    {
        var schema = TalkDecision.SchemaFor(_actions, MicrophoneMode.Keyword);

        ((JObject)schema["properties"]!).Properties().Select(property => property.Name).Should().Equal("toLord", "asks", "action", "reply", "mood");
        schema["required"]!.Values<string>().Should().Contain("toLord");
        TalkDecision.Parse("""{"toLord":false,"asks":"","action":0,"reply":"","mood":0}""", _actions).IsToLord.Should().BeFalse();
        TalkDecision.Parse("""{"toLord":true,"asks":"","action":0,"reply":"Да.","mood":0}""", _actions).IsToLord.Should().BeTrue();
    }

    [Theory]
    [InlineData("", 1, "", 0)]
    [InlineData(" ", 1, "", 0)]
    [InlineData("работу", 3, "", 0)]
    [InlineData("работу", -1, "", 0)]
    [InlineData("", 0, " <b></b> ", 0)]
    [InlineData("", 0, "Здравствуйте.", 3)]
    public void Unusable_answer_is_rejected(string asks, int action, string reply, int mood)
    {
        FluentActions.Invoking(() => Parse(asks, action, reply, mood)).Should().Throw<JsonException>();
    }

    [Theory]
    [InlineData("{\"asks\":\"\",\"action\":0,\"reply\":\"Здравст")]
    [InlineData("{\"asks\":\"\",\"action\":0,\"mood\":0}")]
    [InlineData("{\"asks\":\"\",\"action\":\"0\",\"reply\":\"Да.\",\"mood\":0}")]
    public void Broken_answer_is_rejected(string json)
    {
        FluentActions.Invoking(() => TalkDecision.Parse(json, _actions)).Should().Throw<JsonException>("the interpreter reports only this kind");
    }

    [Fact]
    public void Reply_loses_markup_and_ends_with_a_whole_sentence()
    {
        var sentence = new string('а', 199) + ".";

        Parse("", 0, "<img src=\"x\"> Добрый\n день.", 0).Reply.Should().Be("Добрый день.");
        Parse("", 0, $"{sentence} {sentence}", 0).Reply.Should().Be(sentence);
        Parse("", 0, string.Join(" ", Enumerable.Repeat("слово", 100)), 0).Reply.Should().EndWith("слово…").And.Subject.Length.Should().BeLessOrEqualTo(300);
    }

    private static TalkOption Option(string id, string text, string obstacle = "") => new(id, new AnswerOption(text, obstacle.Length == 0, obstacle));

    private TalkDecision Parse(string asks, int action, string reply, int mood) =>
        TalkDecision.Parse(new JObject { ["asks"] = asks, ["action"] = action, ["reply"] = reply, ["mood"] = mood }.ToString(), _actions);
}

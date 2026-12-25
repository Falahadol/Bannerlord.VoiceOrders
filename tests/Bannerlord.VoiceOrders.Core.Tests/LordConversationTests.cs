using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Settings;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class LordConversationTests
{
    private const string FirstLine = "Что вам угодно?";

    private static readonly TalkOption Work = Option("hero_give_issue", "Есть работа?");
    private static readonly TalkOption Surrender = Option("player_is_leaving_surrender", "Мы сдаёмся.");
    private static readonly LordFacts Facts = new() { Name = "Дертерт" };
    private static readonly LordState State = new() { Relation = 12 };

    private readonly ConcurrentQueue<(TalkQuestion Question, CancellationToken Cancellation, TaskCompletionSource<Interpretation<TalkDecision>> Answer)> _requests = new();
    private readonly List<string> _messages = new();
    private readonly FakeTalkMenu _menu = new(Work, Surrender);
    private LordConversation _conversation;

    public LordConversationTests() => _conversation = new LordConversation(Interpret, _messages.Add, MicrophoneMode.PushToTalk);

    [Fact]
    public void Lord_thinks_and_then_replies()
    {
        Say("Как дела?");
        _menu.LordLine.Should().Be("Обдумывает ваши слова…");

        Answer(0, "Терпимо.");

        _menu.LordLine.Should().Be("Терпимо.");
        _menu.Chosen.Should().BeEmpty();
    }

    [Fact]
    public void Lord_remembers_what_was_said()
    {
        Say("Как дела?");
        Answer(0, "Терпимо.");

        var next = Say("А почему?");

        next.Describe().Should().Contain($"Беседа до этого:\nТы: {FirstLine}\nИгрок: Как дела?\nТы: Терпимо.\n");
    }

    [Fact]
    public void Changing_parts_follow_the_conversation()
    {
        var question = Say("Как дела?").Describe();

        var parts = new[] { "О тебе: Дертерт", "Беседа до этого:", "Справка на этот миг:", "1. Есть работа?", "Фраза игрока: «Как дела?»" };
        parts.Select(part => question.IndexOf(part, StringComparison.Ordinal)).Should().BeInAscendingOrder("the server rereads everything after the first change").And.NotContain(-1);
        question.Should().EndWith(parts.Last());
    }

    [Fact]
    public void Failure_brings_the_line_back()
    {
        Say("Как дела?");

        Complete(Interpretation<TalkDecision>.Failed("Как дела?", "Qwen did not answer within 20 s"));

        _menu.LordLine.Should().Be(FirstLine);
        _messages.Should().Equal("heard \"Как дела?\"", "Qwen did not answer within 20 s");
    }

    [Fact]
    public void Chosen_answer_drops_the_request()
    {
        Say("Как дела?");
        _requests.TryPeek(out var request);
        _menu.Choose(Work);
        _menu.LordLine = "Есть одно дело.";

        _conversation.Tick(null);

        _conversation.IsThinking.Should().BeFalse();
        request.Cancellation.IsCancellationRequested.Should().BeTrue();
        _menu.LordLine.Should().Be("Есть одно дело.", "the game has already said something new");
    }

    [Fact]
    public void New_phrase_replaces_the_unanswered_one()
    {
        Say("Как дела?");
        var second = Say("Что нового?");
        _menu.LordLine.Should().Be("Обдумывает ваши слова…", "the lord is still thinking");

        _requests.TryDequeue(out _);
        Answer(0, "Ничего.");

        second.Phrase.Should().Be("Что нового?");
        _menu.LordLine.Should().Be("Ничего.");
    }

    [Fact]
    public void Model_may_only_ask_about_surrender_and_the_next_phrase_decides()
    {
        Say("Ладно, твоя взяла.");
        Answer(2, "");
        _menu.Chosen.Should().BeEmpty();

        _conversation.Say("Да.", _menu, Facts, State);

        _menu.Chosen.Should().Equal(Surrender);
        _requests.Should().BeEmpty("agreement needs no model");
    }

    [Theory]
    [InlineData("Второе.")]
    [InlineData("Мы сдаемся")]
    public void Named_answer_is_chosen_as_before(string phrase)
    {
        _conversation.Say(phrase, _menu, Facts, State);

        _menu.Chosen.Should().Equal(Surrender);
        _requests.Should().BeEmpty();
    }

    [Fact]
    public void Line_comes_back_after_another_layer_covered_the_conversation()
    {
        Say("Как дела?");
        _menu.IsOpen = false;

        _conversation.Tick(null);

        _menu.LordLine.Should().Be(FirstLine, "the game shows the same line again");
    }

    [Fact]
    public void Words_to_someone_else_leave_no_trace()
    {
        KeepMicrophoneOn();
        Say("Мам, я потом поем.");
        Ignore();

        _menu.LordLine.Should().Be(FirstLine);
        _messages.Should().BeEmpty();
        Say("Как дела?").Describe().Should().NotContain("поем");
    }

    [Fact]
    public void Words_to_someone_else_do_not_lose_the_question_to_the_lord()
    {
        KeepMicrophoneOn();
        Say("Как дела?");
        _requests.TryPeek(out var question);
        Say("Поставь чайник.");
        question.Cancellation.IsCancellationRequested.Should().BeTrue();
        _requests.TryDequeue(out _);

        _requests.TryPeek(out var chat);
        chat.Answer.SetResult(NotToLord(chat.Question));
        SpinWait.SpinUntil(
            () =>
            {
                _conversation.Tick(_menu);
                return _requests.Count == 2;
            },
            TimeSpan.FromSeconds(10)).Should().BeTrue();
        _requests.TryDequeue(out _);
        Answer(0, "Терпимо.");

        _menu.LordLine.Should().Be("Терпимо.");
        _messages.Should().Equal("heard \"Как дела?\"");
    }

    [Fact]
    public void Words_to_someone_else_do_not_cancel_the_lords_question()
    {
        KeepMicrophoneOn();
        Say("Ладно, твоя взяла.");
        Answer(2, "");
        var asked = _menu.LordLine;

        Say("Поставь чайник.");
        Ignore();
        _menu.LordLine.Should().Be(asked);
        _conversation.Say("Да.", _menu, Facts, State);

        _menu.Chosen.Should().Equal(Surrender);
    }

    [Fact]
    public void Talk_to_the_lord_takes_his_question_back()
    {
        KeepMicrophoneOn();
        Say("Ладно, твоя взяла.");
        Answer(2, "");

        Say("Подожди, а что со мной будет?");
        Answer(0, "Плен.");
        _conversation.Say("Да.", _menu, Facts, State);

        _menu.Chosen.Should().BeEmpty();
        _menu.LordLine.Should().Be("Обдумывает ваши слова…", "the question is no longer asked");
    }

    [Fact]
    public void Same_request_said_again_is_an_agreement()
    {
        KeepMicrophoneOn();
        Say("Ладно, твоя взяла.");
        Answer(2, "");
        _menu.Chosen.Should().BeEmpty();

        Say("Твоя взяла, говорю.");
        Answer(2, "");

        _menu.Chosen.Should().Equal(Surrender);
    }

    [Theory]
    [InlineData("Спасибо.")]
    [InlineData("Ага, понял вас.")]
    public void Thanks_need_no_reply(string thanks)
    {
        KeepMicrophoneOn();

        _conversation.Say(thanks, _menu, Facts, State);

        _conversation.IsThinking.Should().BeFalse();
        _menu.LordLine.Should().Be(FirstLine);
        _menu.Chosen.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Спасибо.")]
    [InlineData("Назад.")]
    public void Thanks_leave_the_inner_menu(string phrase)
    {
        var back = Option("hero_special_request", "А знаете, неважно.");
        var room = new FakeTalkMenu(Option("hero_barter", "У меня есть предложение."), back);

        _conversation.Say(phrase, room, Facts, State);

        room.Chosen.Should().Equal(back);
    }

    [Fact]
    public void Voice_of_the_character_is_not_taken_for_the_player()
    {
        KeepMicrophoneOn();

        _conversation.Say("Это ещё одно.", _menu, Facts, State, null, true);
        _conversation.IsThinking.Should().BeFalse();

        _conversation.Say("Второе.", _menu, Facts, State, null, true);
        _menu.Chosen.Should().Equal(new[] { Surrender }, "the player may name an answer without waiting for the end of the line");
    }

    [Theory]
    [InlineData(MicrophoneMode.PushToTalk, "коротко удивись", "Микрофон включён всегда")]
    [InlineData(MicrophoneMode.Keyword, "Микрофон включён всегда", "коротко удивись")]
    public async Task Request_carries_the_prompt_and_the_schema(MicrophoneMode microphone, string expectedRule, string otherRule)
    {
        var server = new StubServer();
        const string path = "/v1/chat/completions";
        var content = new JObject { ["asks"] = "есть работа", ["action"] = 1, ["reply"] = "", ["mood"] = 0 }.ToString();
        var body = new JObject { ["choices"] = new JArray(new JObject { ["message"] = new JObject { ["content"] = content } }) }.ToString();
        server.Answer(path, _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) }));
        var http = new HttpClient(server);
        var url = new Uri("http://models.test/");
        var interpreter = new SpeechInterpreter(new WhisperClient(http, url), new QwenClient(http, url), TimeSpan.FromSeconds(30));
        var question = new TalkQuestion("О тебе: Дертерт.", "", "", "", "", new TalkActions(_menu.Options), "Есть работа?", microphone);

        var result = await interpreter.InterpretTalkAsync(question, CancellationToken.None);

        result.Meaning!.Action.Should().Be(Work);
        var request = JObject.Parse(server.LastRequestTo(path));
        request.SelectToken("messages[0].content")!.Value<string>().Should().Contain("kind, asks, action, reply, mood").And.Contain(expectedRule).And.NotContain(otherRule);
        request.SelectToken("messages[1].content")!.Value<string>().Should().Be(question.Describe());
        request.SelectTokens("response_format.json_schema.schema.anyOf[*].properties.action.enum").SelectMany(numbers => numbers.Values<int>()).Should().Equal(0, 0, 1, 2);
    }

    private static Interpretation<TalkDecision> NotToLord(TalkQuestion question) => Interpretation<TalkDecision>.Understood(
        question.Phrase,
        TalkDecision.Parse("""{"toLord":false,"asks":"","action":0,"reply":"","mood":0}""", question.Actions));

    [Theory]
    [InlineData("Кто назначил за меня награду?")]
    [InlineData("За мной охотятся, ты знаешь, кто их послал?")]
    [InlineData("Кому нужна моя голова?")]
    [InlineData("Кто за мной послал охотников?")]
    [InlineData("Кто меня заказал?")]
    public void Question_about_the_bounty_is_never_left_to_the_model(string phrase)
    {
        foreach (var id in new[] { "vo_rumour_ask", "vo_feud_start" })
        {
            var option = Option(id, "Кто-то платит.");
            var menu = new FakeTalkMenu(Work, option);

            _conversation.Say(phrase, menu, Facts, State);

            menu.Chosen.Should().Equal(option);
        }

        _requests.Should().BeEmpty("the model would invent the customer");
    }

    [Theory]
    [InlineData("Голова у меня болит")]
    [InlineData("Есть у вас хорошие охотники?")]
    [InlineData("Кто за тебя заплатит?")]
    [InlineData("Ты охотишься в этих лесах?")]
    public void Other_talk_is_not_about_the_bounty(string phrase) => TalkWords.AsksAboutOwnBounty(phrase).Should().BeFalse();

    private static TalkOption Option(string id, string text) => new(id, new AnswerOption(text, true, ""));

    private Task<Interpretation<TalkDecision>> Interpret(TalkQuestion question, CancellationToken cancellation)
    {
        var answer = new TaskCompletionSource<Interpretation<TalkDecision>>();
        _requests.Enqueue((question, cancellation, answer));
        return answer.Task;
    }

    private void KeepMicrophoneOn() => _conversation = new LordConversation(Interpret, _messages.Add, MicrophoneMode.Keyword);

    private void Ignore()
    {
        _requests.TryPeek(out var request).Should().BeTrue();
        Complete(NotToLord(request.Question));
    }

    private TalkQuestion Say(string phrase)
    {
        var expected = _requests.Count + 1;
        _conversation.Say(phrase, _menu, Facts, State);
        SpinWait.SpinUntil(() => _requests.Count == expected, TimeSpan.FromSeconds(10)).Should().BeTrue();
        return _requests.Last().Question;
    }

    private void Answer(int action, string reply)
    {
        _requests.TryPeek(out var request).Should().BeTrue();
        var json = new JObject { ["asks"] = action > 0 ? "просьба" : "", ["action"] = action, ["reply"] = reply, ["mood"] = 0 };
        Complete(Interpretation<TalkDecision>.Understood(request.Question.Phrase, TalkDecision.Parse(json.ToString(), request.Question.Actions)));
    }

    private void Complete(Interpretation<TalkDecision> interpretation)
    {
        _requests.TryDequeue(out var request).Should().BeTrue();
        request.Answer.SetResult(interpretation);
        SpinWait.SpinUntil(
            () =>
            {
                _conversation.Tick(_menu);
                return !_conversation.IsThinking;
            },
            TimeSpan.FromSeconds(10)).Should().BeTrue();
    }
}

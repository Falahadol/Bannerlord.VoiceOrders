using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Plans;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class SpeechInterpreterTests
{
    private const string WhisperPath = "/inference";
    private const string QwenPath = "/v1/chat/completions";
    private static readonly Utterance Speech = new(new byte[SpeechFormat.BytesPerSecond]);

    private readonly StubServer _server = new();
    private BattleReport? _report;
    private string _partnerLine = "";

    [Fact]
    public async Task Simple_order_needs_no_model()
    {
        Hears(" Первая группа, стоять.\n");
        _server.Answer(QwenPath, _ => throw new HttpRequestException("connection refused"));

        var result = await InterpretAsync();

        result.Problem.Should().BeNull();
        result.Phrase.Should().Be("Первая группа, стоять.");
        result.Meaning!.Describe().Should().Be("Group1: StandYourGround");
    }

    [Fact]
    public async Task Turns_speech_into_a_plan()
    {
        Hears(" Конница, атакуйте врага\n");
        Completes("""{"groups":[{"formations":["Cavalry"],"steps":[{"order":"Charge"}]}]}""");

        var result = await InterpretAsync();

        result.Problem.Should().BeNull();
        result.Phrase.Should().Be("Конница, атакуйте врага");
        result.Meaning!.Describe().Should().Be("Cavalry: Charge");
    }

    [Fact]
    public async Task Model_gets_the_report_before_the_order_and_unchanged_rules()
    {
        Hears("Те, кто справа, в атаку");
        Completes("""{"groups":[{"formations":["Group1"],"steps":[{"order":"Charge"}]}]}""");
        await InterpretAsync();
        var plain = JObject.Parse(_server.LastRequestTo(QwenPath));

        var field = new FakeBattlefield();
        field.Own.Add(new FakeTroop(FormationKind.Infantry, 50, 0) { Number = 1 });
        _report = BattleReport.Of(field, new Viewpoint(new FieldVector(0, 0), FakeTroop.North));
        await InterpretAsync();
        var informed = JObject.Parse(_server.LastRequestTo(QwenPath));

        plain.SelectToken("messages[1].content")!.Value<string>().Should().Be("Те, кто справа, в атаку");
        informed.SelectToken("messages[1].content")!.Value<string>().Should().Be("Отряды:\n1 — пехота, 50 чел., справа 50 м, стоит\n\nПриказ: Те, кто справа, в атаку");
        informed["messages"]![1]!["content"] = plain.SelectToken("messages[1].content");
        JToken.DeepEquals(informed, plain).Should().BeTrue("the server reads the rules again if anything before the report changes");
    }

    [Theory]
    [InlineData(" \n")]
    [InlineData(" Продолжение следует...\n")]
    [InlineData("Субтитры создавал DimaTorzok")]
    public async Task Does_not_ask_the_model_when_nothing_was_said(string transcript)
    {
        Hears(transcript);

        (await InterpretAsync()).Problem.Should().Be("no speech was heard");
        (await ChooseAsync("Ничего, продолжай.")).Problem.Should().Be("no speech was heard");
    }

    [Fact]
    public async Task Names_the_server_that_is_unavailable()
    {
        Hears("Огонь по врагу");
        _server.Answer(QwenPath, _ => throw new HttpRequestException("send failed", new WebException("connection refused")));

        var result = await InterpretAsync();

        result.Phrase.Should().Be("Огонь по врагу");
        result.Problem.Should().Be("Qwen failed: connection refused");
    }

    [Fact]
    public async Task Reports_an_error_status()
    {
        _server.Answer(WhisperPath, _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)));

        (await InterpretAsync()).Problem.Should().StartWith("Whisper failed: ").And.Contain("500");
    }

    [Fact]
    public async Task Gives_up_on_a_server_that_hangs()
    {
        _server.Answer(WhisperPath, async cancellation =>
        {
            await Task.Delay(Timeout.Infinite, cancellation);
            throw new InvalidOperationException();
        });

        (await InterpretAsync(TimeSpan.FromMilliseconds(200))).Problem.Should().Be("Whisper did not answer within 0.2 s");
    }

    [Theory]
    [InlineData("{\"groups\":[{\"formations\":[\"Cav")]
    [InlineData("{\"groups\":[{\"formations\":[\"Dragons\"],\"steps\":[]}]}")]
    public async Task Reports_a_broken_plan(string plan)
    {
        Hears("Огонь по врагу");
        Completes(plan);

        (await InterpretAsync()).Problem.Should().StartWith("Qwen gave an unreadable answer: ");
    }

    [Fact]
    public async Task Number_of_an_answer_needs_no_model()
    {
        Hears("Второй.");
        _server.Answer(QwenPath, _ => throw new HttpRequestException("connection refused"));

        var result = await ChooseAsync("Да.", "Нет.", "Мне пора идти.");

        result.Problem.Should().BeNull();
        result.Meaning!.Index.Should().Be(1);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, 0)]
    [InlineData(3, 2)]
    public async Task Turns_speech_into_one_of_the_answers(int option, int? expected)
    {
        Hears("Ладно, пойду");
        Completes($$"""{"option":{{option}}}""");

        var result = await ChooseAsync("Да.", "Нет.", "Мне пора идти.");

        result.Problem.Should().BeNull();
        result.Phrase.Should().Be("Ладно, пойду");
        result.Meaning!.Index.Should().Be(expected);
    }

    [Theory]
    [InlineData("{\"option\":3}")]
    [InlineData("{\"option\":-1}")]
    [InlineData("{\"option\":\"1\"}")]
    [InlineData("{\"option\":null}")]
    [InlineData("{}")]
    [InlineData("{\"opt")]
    public async Task Reports_a_choice_that_is_not_on_the_list(string choice)
    {
        Hears("Да");
        Completes(choice);

        var result = await ChooseAsync("Да.", "Нет.");

        result.Meaning.Should().BeNull();
        result.Problem.Should().StartWith("Qwen gave an unreadable answer: ");
    }

    [Theory]
    [InlineData("temperature")]
    [InlineData("temperature_inc")]
    public async Task Asks_whisper_for_a_single_steady_attempt(string field)
    {
        Hears("");

        await InterpretAsync();

        _server.LastRequestTo(WhisperPath).Should().MatchRegex($@"name={field}\r\n\r\n0\r\n");
    }

    [Fact]
    public async Task Offers_only_the_listed_answers_to_choose_from()
    {
        Hears("ладно, бывай");
        Completes("""{"option":2}""");

        await ChooseAsync("Есть ли работа?", "Мне пора идти.");

        var request = JObject.Parse(_server.LastRequestTo(QwenPath));
        request.SelectToken("messages[1].content")!.Value<string>().Should().Be("Варианты:\n1. Есть ли работа?\n2. Мне пора идти.\n\nФраза игрока: «ладно, бывай»");
        request.SelectToken("response_format.json_schema.schema.properties.option.enum")!.Values<int>().Should().Equal(0, 1, 2);
    }

    [Fact]
    public async Task Tells_what_the_partner_has_just_said()
    {
        _partnerLine = "Торговля идёт как обычно.";
        Hears("ну, тогда окей");
        Completes("""{"option":1}""");

        await ChooseAsync("Спасибо за информацию.");

        JObject.Parse(_server.LastRequestTo(QwenPath)).SelectToken("messages[1].content")!.Value<string>().Should().Be(
            "Персонаж сказал: «Торговля идёт как обычно.»\n\nВарианты:\n1. Спасибо за информацию.\n\nФраза игрока: «ну, тогда окей»");
    }

    private void Hears(string text) => Answers(WhisperPath, new JObject { ["text"] = text });

    private void Completes(string content) =>
        Answers(QwenPath, new JObject { ["choices"] = new JArray(new JObject { ["message"] = new JObject { ["content"] = content } }) });

    private void Answers(string path, JObject body) =>
        _server.Answer(path, _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body.ToString()) }));

    private Task<Interpretation<VoicePlan>> InterpretAsync(TimeSpan? timeout = null) =>
        Interpreter(timeout ?? TimeSpan.FromSeconds(30)).InterpretOrderAsync(Speech, _report, CancellationToken.None);

    private Task<Interpretation<AnswerChoice>> ChooseAsync(params string[] answers) =>
        Interpreter(TimeSpan.FromSeconds(30)).InterpretAnswerAsync(Speech, new AnswerQuestion(_partnerLine, answers), CancellationToken.None);

    private SpeechInterpreter Interpreter(TimeSpan timeout)
    {
        var http = new HttpClient(_server);
        var url = new Uri("http://models.test/");
        return new SpeechInterpreter(new WhisperClient(http, url), new QwenClient(http, url), timeout);
    }
}

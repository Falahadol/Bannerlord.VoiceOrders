using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Settings;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class ModelWarmUpTests
{
    private const string WhisperPath = "/inference";
    private const string QwenPath = "/v1/chat/completions";
    private static readonly Utterance Speech = new(new byte[SpeechFormat.BytesPerSecond]);

    private readonly StubServer _server = new();
    private readonly List<string> _requests = new();
    private readonly SpeechInterpreter _interpreter;
    private TimeSpan _now = TimeSpan.FromHours(1);

    public ModelWarmUpTests()
    {
        Answer(WhisperPath, new JObject { ["text"] = "Огонь по врагу" });
        Answer(QwenPath, new JObject { ["choices"] = new JArray(new JObject { ["message"] = new JObject { ["content"] = "{" } }) });
        _interpreter = Interpreter(_server);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Both_models_are_asked_with_the_usual_instructions(bool isForOrders)
    {
        await WarmUp(isForOrders);

        _requests.Should().BeEquivalentTo(WhisperPath, QwenPath);
        var warmUp = QwenRequest();
        warmUp["max_tokens"]!.Value<int>().Should().Be(1);
        await Speak(isForOrders);
        var usual = QwenRequest();
        foreach (var part in new[] { "messages[0]", "chat_template_kwargs" })
        {
            JToken.DeepEquals(warmUp.SelectToken(part), usual.SelectToken(part)).Should().BeTrue("the server keeps what it has already read of the same prompt");
        }
    }

    [Fact]
    public async Task Warm_models_are_not_asked_again_until_they_cool_down()
    {
        await WarmUp(false);
        _now += TimeSpan.FromSeconds(50);
        await WarmUp(false);
        _requests.Should().HaveCount(2);

        _now += TimeSpan.FromSeconds(20);
        await WarmUp(false);

        _requests.Should().HaveCount(4);
    }

    [Fact]
    public async Task Speech_keeps_the_models_warm()
    {
        await Speak(false);
        _requests.Clear();

        await WarmUp(false);

        _requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Another_kind_of_talk_needs_its_own_instructions()
    {
        await WarmUp(true);
        _requests.Clear();

        await WarmUp(false);

        _requests.Should().Equal(QwenPath);
    }

    [Fact]
    public async Task Talk_with_a_lord_displaces_the_instructions_for_orders()
    {
        await WarmUp(true);
        await _interpreter.InterpretTalkAsync(new TalkQuestion("", "", "", "", "", new TalkActions([]), "Как дела?", MicrophoneMode.Keyword), CancellationToken.None);
        _requests.Clear();

        await WarmUp(true);

        _requests.Should().Equal(QwenPath);
    }

    [Theory]
    [InlineData(MicrophoneMode.PushToTalk)]
    [InlineData(MicrophoneMode.Keyword)]
    public async Task Talk_begins_with_what_the_warm_up_has_already_read(MicrophoneMode microphone)
    {
        await _interpreter.WarmUpForTalkAsync(TalkQuestion.DescribeBeginning("Тебя зовут Дертерт.", "Прошлая встреча: вчера."), microphone);
        var warmUp = QwenRequest();
        await _interpreter.InterpretTalkAsync(new TalkQuestion("Тебя зовут Дертерт.", "Прошлая встреча: вчера.", "Ты: Привет.", "", "", new TalkActions([]), "Как дела?", microphone), CancellationToken.None);
        var usual = QwenRequest();

        usual["messages"]![0]!["content"]!.Value<string>().Should().Be(warmUp["messages"]![0]!["content"]!.Value<string>());
        usual["messages"]![1]!["content"]!.Value<string>().Should().StartWith(warmUp["messages"]![1]!["content"]!.Value<string>());
    }

    [Fact]
    public async Task Another_lord_needs_another_warm_up()
    {
        await _interpreter.WarmUpForTalkAsync("Тебя зовут Дертерт.", MicrophoneMode.PushToTalk);
        _requests.Clear();
        await _interpreter.WarmUpForTalkAsync("Тебя зовут Раганвад.", MicrophoneMode.PushToTalk);

        _requests.Should().Equal(QwenPath);
    }

    [Fact]
    public async Task Unavailable_servers_are_passed_over_and_asked_again_next_time()
    {
        _server.Answer(WhisperPath, _ => Refuse(WhisperPath));
        _server.Answer(QwenPath, _ => Refuse(QwenPath));

        await WarmUp(true);
        await WarmUp(true);

        _requests.Should().BeEquivalentTo(WhisperPath, QwenPath, WhisperPath, QwenPath);
    }

    [Theory]
    [InlineData(WhisperPath)]
    [InlineData(QwenPath)]
    public async Task Real_speech_does_not_wait_for_the_warm_up(string path)
    {
        var isCalledOff = new TaskCompletionSource<bool>();
        _server.Answer(path, async cancellation =>
        {
            Record(path);
            cancellation.Register(() => isCalledOff.TrySetResult(true));
            await Task.Delay(Timeout.Infinite, cancellation);
            throw new InvalidOperationException();
        });
        var warmUp = WarmUp(true);
        (await Eventually.IsTrue(() => _requests.Contains(path))).Should().BeTrue();
        warmUp.IsCompleted.Should().BeFalse();
        Answer(path, path == WhisperPath
            ? new JObject { ["text"] = "Огонь по врагу" }
            : new JObject { ["choices"] = new JArray(new JObject { ["message"] = new JObject { ["content"] = "{" } }) });

        await Speak(true);

        (await Eventually.IsTrue(() => isCalledOff.Task.IsCompleted)).Should().BeTrue();
        await warmUp;
    }

    [Fact]
    public async Task Connection_is_opened_away_from_the_game_thread()
    {
        var connection = new WatchedConnection(_server);
        var interpreter = Interpreter(connection);
        var warmUp = Task.CompletedTask;
        var game = new Thread(() => warmUp = interpreter.WarmUpForOrdersAsync());
        game.Start();
        game.Join();
        await warmUp;

        connection.Openers.Should().HaveCount(2).And.NotContain(game, "a slow connection must not stop the game");
    }

    private SpeechInterpreter Interpreter(HttpMessageHandler connection)
    {
        var http = new HttpClient(connection);
        var url = new Uri("http://models.test/");
        return new SpeechInterpreter(new WhisperClient(http, url), new QwenClient(http, url), TimeSpan.FromSeconds(30), () => _now);
    }

    private Task WarmUp(bool isForOrders) => isForOrders ? _interpreter.WarmUpForOrdersAsync() : _interpreter.WarmUpForAnswersAsync();

    private Task Speak(bool isOrder) =>
        isOrder
            ? _interpreter.InterpretOrderAsync(Speech, null, CancellationToken.None)
            : _interpreter.InterpretAnswerAsync(Speech, new AnswerQuestion("", new[] { "Да.", "Нет." }), CancellationToken.None);

    private JObject QwenRequest() => JObject.Parse(_server.LastRequestTo(QwenPath));

    private Task<HttpResponseMessage> Refuse(string path)
    {
        Record(path);
        throw new HttpRequestException("send failed", new WebException("connection refused"));
    }

    private void Answer(string path, JObject body) =>
        _server.Answer(path, _ =>
        {
            Record(path);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body.ToString()) });
        });

    private void Record(string path)
    {
        lock (_requests)
        {
            _requests.Add(path);
        }
    }

    private sealed class WatchedConnection : DelegatingHandler
    {
        public WatchedConnection(HttpMessageHandler server)
            : base(server)
        {
        }

        public ConcurrentBag<Thread> Openers { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
        {
            Openers.Add(Thread.CurrentThread);
            return base.SendAsync(request, cancellation);
        }
    }
}

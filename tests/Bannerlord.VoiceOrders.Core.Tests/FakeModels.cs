using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Speech;
using Newtonsoft.Json.Linq;

namespace Bannerlord.VoiceOrders.Core.Tests;

internal sealed class FakeModels
{
    private const string WhisperPath = "/inference";
    private const string QwenPath = "/v1/chat/completions";

    private readonly StubServer _server = new();
    private readonly ConcurrentQueue<Func<Task<string>>> _transcripts = new();
    private readonly ConcurrentQueue<Task<string>> _qwenAnswers = new();
    private int _qwenRequests;

    public FakeModels(Func<TimeSpan>? now = null)
    {
        _server.Answer(WhisperPath, async _ => Json(new JObject { ["text"] = await NextTranscript() }));
        _server.Answer(QwenPath, async cancellation =>
        {
            Interlocked.Increment(ref _qwenRequests);
            var answer = _qwenAnswers.TryDequeue(out var next) ? await UnlessCancelled(next, cancellation) : QwenAnswer;
            var message = new JObject { ["content"] = answer ?? throw new HttpRequestException("send failed", new WebException("out of memory")) };
            return Json(new JObject { ["choices"] = new JArray(new JObject { ["message"] = message }) });
        });
        var http = new HttpClient(new WarmServer(_server));
        var url = new Uri("http://models.test/");
        Interpreter = new SpeechInterpreter(new WhisperClient(http, url), new QwenClient(http, url), TimeSpan.FromSeconds(30), now ?? (() => TimeSpan.Zero));
    }

    public SpeechInterpreter Interpreter { get; }

    public string? QwenAnswer { get; set; }

    public int QwenRequests => Volatile.Read(ref _qwenRequests);

    public int UnusedTranscripts => _transcripts.Count;

    public string LastQwenRequest => _server.LastRequestTo(QwenPath);

    public string LastQuestion => JObject.Parse(LastQwenRequest).SelectToken("messages[1].content")!.Value<string>()!;

    public void QwenSays(params string[] answers) => Array.ForEach(answers, answer => QwenSays(Task.FromResult(answer)));

    public void QwenSays(Task<string> answer) => _qwenAnswers.Enqueue(answer);

    public void QwenHangs() => QwenSays(new TaskCompletionSource<string>().Task);

    public void Hears(string transcript) => Hears(() => Task.FromResult(transcript));

    public void Hears(Func<Task<string>> transcript) => _transcripts.Enqueue(transcript);

    public void WhisperFails() => Hears(() => throw new HttpRequestException("send failed", new WebException("connection refused")));

    private static async Task<string> UnlessCancelled(Task<string> answer, CancellationToken cancellation)
    {
        await Task.WhenAny(answer, Task.Delay(Timeout.Infinite, cancellation));
        cancellation.ThrowIfCancellationRequested();
        return await answer;
    }

    private Task<string> NextTranscript() =>
        _transcripts.TryDequeue(out var transcript) ? transcript() : throw new InvalidOperationException("Whisper got speech that nobody said.");

    private static HttpResponseMessage Json(JObject body) => new(HttpStatusCode.OK) { Content = new StringContent(body.ToString()) };
}

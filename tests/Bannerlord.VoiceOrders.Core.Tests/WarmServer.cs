using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;

namespace Bannerlord.VoiceOrders.Core.Tests;

internal sealed class WarmServer : DelegatingHandler
{
    private const string WarmUpAnswer = """{ "text": "", "choices": [ { "message": { "content": "{" } } ] }""";
    private static readonly string Silence = new('\0', SpeechFormat.BytesPerSecond);

    public WarmServer(HttpMessageHandler server)
        : base(server)
    {
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
    {
        var body = await request.Content.ReadAsStringAsync();
        return IsWarmUp(body)
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(WarmUpAnswer) }
            : await base.SendAsync(request, cancellation);
    }

    private static bool IsWarmUp(string body) =>
        body.Contains("\"max_tokens\":1,") || (body.Contains(Silence) && body.Length < 2 * Silence.Length);
}

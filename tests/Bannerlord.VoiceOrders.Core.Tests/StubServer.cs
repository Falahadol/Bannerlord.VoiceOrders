using System;
using System.Collections.Concurrent;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Bannerlord.VoiceOrders.Core.Tests;

internal sealed class StubServer : HttpMessageHandler
{
    private readonly ConcurrentDictionary<string, Func<CancellationToken, Task<HttpResponseMessage>>> _answers = new();
    private readonly ConcurrentDictionary<string, string> _requests = new();

    public StubServer Answer(string path, Func<CancellationToken, Task<HttpResponseMessage>> answer)
    {
        _answers[path] = answer;
        return this;
    }

    public string LastRequestTo(string path) => _requests[path];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
    {
        var path = request.RequestUri.AbsolutePath;
        _requests[path] = await request.Content.ReadAsStringAsync();
        return await _answers[path](cancellation);
    }
}

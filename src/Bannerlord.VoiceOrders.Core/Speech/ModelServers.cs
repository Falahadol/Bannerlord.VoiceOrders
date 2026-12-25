using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace Bannerlord.VoiceOrders.Core.Speech;

public sealed class ModelServers
{
    private readonly IReadOnlyList<Uri> _urls;
    private readonly Func<Task<string?>> _runScript;
    private readonly Action<string> _report;
    private readonly ConcurrentQueue<string> _messages = new();

    public ModelServers(IReadOnlyList<Uri> urls, Func<Task<string?>> runScript, Action<string> report)
    {
        _urls = urls;
        _runScript = runScript;
        _report = report;
    }

    public Task StartMissing() => Task.Run(async () =>
    {
        try
        {
            var areListening = await Task.WhenAll(_urls.Select(IsListening));
            if (areListening.All(isListening => isListening))
            {
                return;
            }

            _messages.Enqueue("speech models are starting");
            _messages.Enqueue(await _runScript() is { } problem ? $"speech models did not start, {problem}" : "speech models are ready");
        }
        catch (Exception exception)
        {
            _messages.Enqueue($"speech models did not start, {exception.Message}");
        }
    });

    public void Tick()
    {
        while (_messages.TryDequeue(out var message))
        {
            _report(message);
        }
    }

    private static async Task<bool> IsListening(Uri url)
    {
        using var client = new TcpClient();
        try
        {
            await client.ConnectAsync(url.Host, url.Port);
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }
}

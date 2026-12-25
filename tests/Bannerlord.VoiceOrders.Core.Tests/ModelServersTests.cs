using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class ModelServersTests : IDisposable
{
    private readonly TcpListener _whisper = new(IPAddress.Loopback, 0);
    private readonly TcpListener _qwen = new(IPAddress.Loopback, 0);
    private readonly List<string> _messages = new();
    private int _runs;

    public ModelServersTests()
    {
        _whisper.Start();
        _qwen.Start();
    }

    public void Dispose()
    {
        _whisper.Stop();
        _qwen.Stop();
    }

    [Fact]
    public async Task Running_servers_are_left_alone()
    {
        await Start(null);

        _runs.Should().Be(0);
        _messages.Should().BeEmpty();
    }

    [Fact]
    public async Task One_missing_server_is_enough_to_run_the_script()
    {
        await Start(null, isQwenMissing: true);

        _runs.Should().Be(1);
        _messages.Should().Equal("speech models are starting", "speech models are ready");
    }

    [Fact]
    public async Task Problem_of_the_script_is_told()
    {
        await Start("file not found: start.ps1", isQwenMissing: true);

        _messages.Should().Equal("speech models are starting", "speech models did not start, file not found: start.ps1");
    }

    [Fact]
    public async Task Messages_wait_for_the_game_thread()
    {
        var servers = Create(null, isQwenMissing: true);

        await servers.StartMissing();

        _messages.Should().BeEmpty("the game shows messages only from its own thread");
        servers.Tick();
        _messages.Should().HaveCount(2);
    }

    private async Task Start(string? problem, bool isQwenMissing = false)
    {
        var servers = Create(problem, isQwenMissing);
        await servers.StartMissing();
        servers.Tick();
    }

    private ModelServers Create(string? problem, bool isQwenMissing)
    {
        var urls = new[] { UrlOf(_whisper), UrlOf(_qwen) };
        if (isQwenMissing)
        {
            _qwen.Stop();
        }

        return new ModelServers(
            urls,
            () =>
            {
                _runs++;
                return Task.FromResult(problem);
            },
            _messages.Add);
    }

    private static Uri UrlOf(TcpListener listener) => new($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}");
}

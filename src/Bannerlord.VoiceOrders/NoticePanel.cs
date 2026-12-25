using System.Collections.Concurrent;
using System.Diagnostics;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.ScreenSystem;

namespace Bannerlord.VoiceOrders;

internal sealed class NoticePanel : GlobalLayer
{
    private const string Movie = "VoiceOrdersNotices";
    private const int OrderUnderTheMessageLog = 15200;

    private readonly ConcurrentQueue<string> _messages = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly NoticesVM _state = new();

    public void Add(string message) => _messages.Enqueue(message);

    public void Tick()
    {
        if (Layer is null)
        {
            var layer = new GauntletLayer(Movie, OrderUnderTheMessageLog);
            layer.LoadMovie(Movie, _state);
            Layer = layer;
            ScreenManager.AddGlobalLayer(this, false);
        }

        while (_messages.TryDequeue(out var message))
        {
            _state.Add(message, _clock.Elapsed);
        }

        _state.Expire(_clock.Elapsed);
    }
}

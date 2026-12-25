using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal sealed class ModelWarmth
{
    private static readonly TimeSpan CoolsDownIn = TimeSpan.FromMinutes(1);

    private readonly object _sync = new();
    private readonly Func<TimeSpan> _now;
    private readonly TimeSpan _timeout;
    private string? _purpose;
    private TimeSpan _usedAt;
    private CancellationTokenSource? _warmingUp;

    public ModelWarmth(Func<TimeSpan> now, TimeSpan timeout)
    {
        _now = now;
        _timeout = timeout;
    }

    public void Use(string purpose)
    {
        lock (_sync)
        {
            StartUsing(purpose);
        }
    }

    public async Task WarmUpAsync(string purpose, Func<CancellationToken, Task> ask)
    {
        using var deadline = new CancellationTokenSource();
        lock (_sync)
        {
            if (_purpose == purpose && _now() - _usedAt < CoolsDownIn)
            {
                return;
            }

            StartUsing(purpose);
            _warmingUp = deadline;
        }

        deadline.CancelAfter(_timeout);
        var isWarm = await IsAnsweredAsync(ask, deadline.Token).ConfigureAwait(false);
        lock (_sync)
        {
            if (_warmingUp == deadline)
            {
                _warmingUp = null;
                _purpose = isWarm ? purpose : null;
            }
        }
    }

    private static async Task<bool> IsAnsweredAsync(Func<CancellationToken, Task> ask, CancellationToken cancellation)
    {
        try
        {
            await Task.Run(() => ask(cancellation), cancellation).ConfigureAwait(false);
            return true;
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or JsonException)
        {
            return false;
        }
    }

    private void StartUsing(string purpose)
    {
        _warmingUp?.Cancel();
        _warmingUp = null;
        _purpose = purpose;
        _usedAt = _now();
    }
}

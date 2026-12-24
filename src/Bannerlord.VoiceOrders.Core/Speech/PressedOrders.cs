using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

public sealed class PressedOrders
{
    private readonly SpeechInterpreter _interpreter;
    private readonly Func<TimeSpan> _now;
    private OrderBeginning? _beginning;

    public PressedOrders(SpeechInterpreter interpreter)
        : this(interpreter, StartClock())
    {
    }

    public PressedOrders(SpeechInterpreter interpreter, Func<TimeSpan> now)
    {
        _interpreter = interpreter;
        _now = now;
    }

    public Task<Interpretation<VoicePlan>?> HearAsync(Utterance utterance, BattleReport? report, CancellationToken cancellation)
    {
        var endedAt = _now();
        var beginning = _beginning?.IsContinuedAt(endedAt - utterance.Duration) == true ? _beginning : null;
        string? order = null;
        var interpretation = Task.Run(InterpretAsync, cancellation);
        _beginning = OrderBeginning.Of(() => order, interpretation, endedAt);
        return interpretation;

        async Task<Interpretation<VoicePlan>?> InterpretAsync() =>
            await _interpreter.InterpretOrderAsync(utterance, async phrase => order = await CompleteAsync(phrase).ConfigureAwait(false), report, cancellation).ConfigureAwait(false);

        async Task<string> CompleteAsync(string phrase) =>
            beginning is not null && await beginning.Words.ConfigureAwait(false) is { } words ? OrderBeginning.Continue(words, phrase) : phrase;
    }

    private static Func<TimeSpan> StartClock()
    {
        var clock = Stopwatch.StartNew();
        return () => clock.Elapsed;
    }
}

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
    private Press? _lastPress;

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
        var startedAt = endedAt - utterance.Duration;
        var earlier = _lastPress?.IsContinuedAt(startedAt) == true ? _lastPress : null;
        string? order = null;
        var interpretation = Task.Run(InterpretAsync, cancellation);
        _lastPress = new Press(OrderBeginning.Of(() => order, interpretation, endedAt), () => order is not null, earlier);
        return interpretation;

        async Task<Interpretation<VoicePlan>?> InterpretAsync() =>
            await _interpreter.InterpretOrderAsync(utterance, async phrase => order = await CompleteAsync(phrase).ConfigureAwait(false), report, cancellation).ConfigureAwait(false);

        async Task<string> CompleteAsync(string phrase) =>
            earlier is not null && await earlier.FindBeginningAsync(startedAt).ConfigureAwait(false) is { } words ? OrderBeginning.Continue(words, phrase) : phrase;
    }

    private static Func<TimeSpan> StartClock()
    {
        var clock = Stopwatch.StartNew();
        return () => clock.Elapsed;
    }

    private sealed class Press
    {
        private readonly OrderBeginning _beginning;
        private readonly Func<bool> _wasSpeechHeard;
        private readonly Press? _earlier;

        public Press(OrderBeginning beginning, Func<bool> wasSpeechHeard, Press? earlier)
        {
            _beginning = beginning;
            _wasSpeechHeard = wasSpeechHeard;
            _earlier = earlier;
        }

        public bool IsContinuedAt(TimeSpan startedAt) => _beginning.IsContinuedAt(startedAt);

        public async Task<string?> FindBeginningAsync(TimeSpan continuedAt)
        {
            if (!IsContinuedAt(continuedAt))
            {
                return null;
            }

            var words = await _beginning.Words.ConfigureAwait(false);
            return _wasSpeechHeard() || _earlier is null ? words : await _earlier.FindBeginningAsync(continuedAt).ConfigureAwait(false);
        }
    }
}

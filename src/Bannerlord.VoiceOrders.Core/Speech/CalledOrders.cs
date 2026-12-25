using System;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

public sealed class CalledOrders
{
    public static readonly TimeSpan LongestPauseAfterKeyword = TimeSpan.FromSeconds(5);

    public static readonly TimeSpan LongestFragmentVoice = TimeSpan.FromMilliseconds(220);

    private readonly SpeechInterpreter _interpreter;
    private readonly Keyword _keyword;
    private readonly ProblemReports _problems = new();
    private Task _lastSearch = Task.CompletedTask;
    private OrderBeginning? _beginning;

    public CalledOrders(SpeechInterpreter interpreter, Keyword keyword)
    {
        _interpreter = interpreter;
        _keyword = keyword;
    }

    public Task<Interpretation<VoicePlan>?> HearAsync(SpokenPhrase phrase, BattleReport? report, CancellationToken cancellation)
    {
        var previous = _lastSearch;
        var search = Task.Run(() => FindOrderAsync(previous, phrase, report, cancellation), cancellation);
        _lastSearch = search;
        return search.Unwrap();
    }

    private async Task<Task<Interpretation<VoicePlan>?>> FindOrderAsync(Task previous, SpokenPhrase phrase, BattleReport? report, CancellationToken cancellation)
    {
        await Task.WhenAny(previous).ConfigureAwait(false);
        var transcript = await _interpreter.TranscribeAsync(phrase.Speech, cancellation).ConfigureAwait(false);
        if (_problems.IsRepeated(transcript.Problem))
        {
            return Nothing;
        }

        return TranscribedIn(transcript.WhisperTime, transcript.Meaning switch
        {
            null => Answer(Interpretation<VoicePlan>.Failed(transcript.Phrase, transcript.Problem!)),
            "" => Nothing,
            var text => FindOrder(text, phrase, report, cancellation)
        });
    }

    private static async Task<Interpretation<VoicePlan>?> TranscribedIn(TimeSpan? whisperTime, Task<Interpretation<VoicePlan>?> interpretation) =>
        (await interpretation.ConfigureAwait(false))?.WithWhisperTime(whisperTime);

    private static bool IsFragment(string text, SpokenPhrase phrase) =>
        phrase.VoiceDuration <= LongestFragmentVoice && SimpleOrders.Find(text) is null && !SimpleOrders.NamesOnlyTroops(text);

    private Task<Interpretation<VoicePlan>?> FindOrder(string text, SpokenPhrase phrase, BattleReport? report, CancellationToken cancellation)
    {
        var called = _keyword.FindOrder(text);
        if (called is null && IsFragment(text, phrase))
        {
            return Nothing;
        }

        var beginning = _beginning;
        _beginning = null;
        switch (called)
        {
            case "":
                _beginning = OrderBeginning.Keyword(phrase.EndedAt);
                return Answer(Interpretation<VoicePlan>.Unfinished(text, OrderBeginning.Hint));
            case { } order:
                return Remember(() => order, _interpreter.InterpretOrderAsync(text, order, report, cancellation)!, phrase);
            default:
                return beginning?.IsContinuedAt(phrase.StartedAt) == true ? Continue(beginning, text, phrase, report, cancellation) : Nothing;
        }
    }

    private Task<Interpretation<VoicePlan>?> Continue(OrderBeginning beginning, string text, SpokenPhrase phrase, BattleReport? report, CancellationToken cancellation)
    {
        var order = "";
        return Remember(() => order, InterpretAsync(), phrase);

        async Task<Interpretation<VoicePlan>?> InterpretAsync()
        {
            if (await beginning.Words.ConfigureAwait(false) is not { } words)
            {
                return null;
            }

            order = OrderBeginning.Continue(words, text);
            var interpretation = await _interpreter.InterpretOrderAsync(text, order, report, cancellation).ConfigureAwait(false);
            return words.Length > 0 && interpretation.Meaning is { Groups.Count: 0 } ? null : interpretation;
        }
    }

    private Task<Interpretation<VoicePlan>?> Remember(Func<string> order, Task<Interpretation<VoicePlan>?> interpretation, SpokenPhrase phrase)
    {
        _beginning = OrderBeginning.Of(order, interpretation, phrase.EndedAt);
        return interpretation;
    }

    private static Task<Interpretation<VoicePlan>?> Nothing { get; } = Task.FromResult<Interpretation<VoicePlan>?>(null);

    private static Task<Interpretation<VoicePlan>?> Answer(Interpretation<VoicePlan> interpretation) => Task.FromResult<Interpretation<VoicePlan>?>(interpretation);
}

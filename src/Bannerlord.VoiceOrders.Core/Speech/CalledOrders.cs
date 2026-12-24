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
    private TimeSpan? _calledAt;

    public CalledOrders(SpeechInterpreter interpreter, Keyword keyword)
    {
        _interpreter = interpreter;
        _keyword = keyword;
    }

    public Task<Interpretation<VoicePlan>?> HearAsync(SpokenPhrase phrase, BattleReport? report, CancellationToken cancellation)
    {
        var previous = _lastSearch;
        var search = Task.Run(() => FindOrderAsync(previous, phrase, cancellation), cancellation);
        _lastSearch = search;
        return InterpretAsync(search, report, cancellation);
    }

    private async Task<Interpretation<VoicePlan>?> InterpretAsync(Task<Interpretation<string>?> search, BattleReport? report, CancellationToken cancellation)
    {
        if (await search.ConfigureAwait(false) is not { } found)
        {
            return null;
        }

        return found switch
        {
            { Meaning: { } order } => await _interpreter.InterpretOrderAsync(found.Phrase, order, report, cancellation).ConfigureAwait(false),
            { IsUnfinished: true } => Interpretation<VoicePlan>.Unfinished(found.Phrase, found.Problem!),
            _ => Interpretation<VoicePlan>.Failed(found.Phrase, found.Problem!)
        };
    }

    private async Task<Interpretation<string>?> FindOrderAsync(Task previous, SpokenPhrase phrase, CancellationToken cancellation)
    {
        await Task.WhenAny(previous).ConfigureAwait(false);
        var transcript = await _interpreter.TranscribeAsync(phrase.Speech, cancellation).ConfigureAwait(false);
        if (_problems.IsRepeated(transcript.Problem))
        {
            return null;
        }

        return transcript.Meaning switch
        {
            null => transcript,
            "" => null,
            var text => FindOrder(text, phrase)
        };
    }

    private static bool IsFragment(string text, SpokenPhrase phrase) =>
        phrase.VoiceDuration <= LongestFragmentVoice && SimpleOrders.Find(text) is null;

    private Interpretation<string>? FindOrder(string text, SpokenPhrase phrase)
    {
        var called = _keyword.FindOrder(text);
        if (called is null && IsFragment(text, phrase))
        {
            return null;
        }

        var isAwaited = phrase.StartedAt - _calledAt <= LongestPauseAfterKeyword;
        _calledAt = null;
        switch (called)
        {
            case "":
                _calledAt = phrase.EndedAt;
                return Interpretation<string>.Unfinished(text, "say the order");
            case { } order:
                return Interpretation<string>.Understood(text, order);
            default:
                return isAwaited ? Interpretation<string>.Understood(text, text) : null;
        }
    }
}

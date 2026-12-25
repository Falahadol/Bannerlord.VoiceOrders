using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Plans;
using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Speech;

public sealed class SpeechInterpreter
{
    private const string Orders = "orders";
    private const string Answers = "answers";
    private const string Talk = "talk";
    private const string Speech = "speech";

    private static readonly TimeSpan TroopChoiceTimeout = TimeSpan.FromSeconds(1.5);
    private static readonly Utterance Silence = new(new byte[SpeechFormat.BytesPerSecond]);

    private readonly WhisperClient _whisper;
    private readonly QwenClient _qwen;
    private readonly TimeSpan _timeout;
    private readonly Func<TimeSpan> _now;
    private readonly ModelWarmth _whisperWarmth;
    private readonly ModelWarmth _qwenWarmth;
    private readonly ConditionalWeakTable<Utterance, Task<Interpretation<string>>> _startedEarly = new();

    public SpeechInterpreter(WhisperClient whisper, QwenClient qwen, TimeSpan timeout)
        : this(whisper, qwen, timeout, StartClock())
    {
    }

    public SpeechInterpreter(WhisperClient whisper, QwenClient qwen, TimeSpan timeout, Func<TimeSpan> now)
    {
        _whisper = whisper;
        _qwen = qwen;
        _timeout = timeout;
        _now = now;
        _whisperWarmth = new ModelWarmth(now, timeout);
        _qwenWarmth = new ModelWarmth(now, timeout);
    }

    public Task WarmUpForOrdersAsync() => Task.WhenAll(WarmUpWhisperAsync(), _qwenWarmth.WarmUpAsync(Orders, _qwen.WarmUpForPlansAsync));

    public Task WarmUpForAnswersAsync() => Task.WhenAll(WarmUpWhisperAsync(), _qwenWarmth.WarmUpAsync(Answers, _qwen.WarmUpForChoicesAsync));

    public Task<Interpretation<VoicePlan>> InterpretOrderAsync(Utterance utterance, BattleReport? report, CancellationToken cancellation) =>
        InterpretOrderAsync(utterance, Task.FromResult, report, cancellation);

    public Task<Interpretation<VoicePlan>> InterpretOrderAsync(Utterance utterance, Func<string, Task<string>> complete, BattleReport? report, CancellationToken cancellation) =>
        InterpretAsync(
            utterance,
            async (phrase, deadline) => await PlanAsync(phrase, await complete(phrase).ConfigureAwait(false), report, deadline, cancellation).ConfigureAwait(false),
            cancellation);

    public Task<Interpretation<AnswerChoice>> InterpretAnswerAsync(Utterance utterance, IReadOnlyList<string> answers, CancellationToken cancellation) =>
        InterpretAsync(utterance, (phrase, deadline) => AskQwenAsync(phrase, () => ChooseAsync(answers, phrase, deadline), cancellation), cancellation);

    public void StartTranscribing(Utterance utterance) =>
        _startedEarly.Add(utterance, Task.Run(() => TranscribeWithinDeadlineAsync(utterance, CancellationToken.None)));

    public async Task<Interpretation<string>> TranscribeAsync(Utterance utterance, CancellationToken cancellation)
    {
        if (!_startedEarly.TryGetValue(utterance, out var started))
        {
            return await TranscribeWithinDeadlineAsync(utterance, cancellation).ConfigureAwait(false);
        }

        await Task.WhenAny(started, Task.Delay(Timeout.Infinite, cancellation)).ConfigureAwait(false);
        cancellation.ThrowIfCancellationRequested();
        return await started.ConfigureAwait(false);
    }

    private async Task<Interpretation<string>> TranscribeWithinDeadlineAsync(Utterance utterance, CancellationToken cancellation)
    {
        using var deadline = StartDeadline(cancellation);
        return await TranscribeAsync(utterance, deadline.Token, cancellation).ConfigureAwait(false);
    }

    public async Task<Interpretation<VoicePlan>> InterpretOrderAsync(string phrase, string order, BattleReport? report, CancellationToken cancellation)
    {
        using var deadline = StartDeadline(cancellation);
        return await PlanAsync(phrase, order, report, deadline.Token, cancellation).ConfigureAwait(false);
    }

    public async Task<Interpretation<AnswerChoice>> InterpretAnswerAsync(string phrase, string answer, IReadOnlyList<string> answers, CancellationToken cancellation)
    {
        using var deadline = StartDeadline(cancellation);
        return await AskQwenAsync(phrase, () => ChooseAsync(answers, answer, deadline.Token), cancellation).ConfigureAwait(false);
    }

    public async Task<Interpretation<TalkDecision>> InterpretTalkAsync(TalkQuestion question, CancellationToken cancellation)
    {
        using var deadline = StartDeadline(cancellation);
        return await AskQwenAsync(question.Phrase, () => UseQwen(Talk, () => _qwen.TalkAsync(question, deadline.Token)), cancellation).ConfigureAwait(false);
    }

    private async Task<Interpretation<VoicePlan>> PlanAsync(string phrase, string order, BattleReport? report, CancellationToken deadline, CancellationToken cancellation)
    {
        if (SimpleOrders.NamesOnlyTroops(order))
        {
            return Interpretation<VoicePlan>.Unfinished(phrase, OrderBeginning.Hint);
        }

        if (SimpleOrders.Find(order) is { } plan)
        {
            return Interpretation<VoicePlan>.Understood(phrase, plan);
        }

        string? answer = null;
        var interpretation = await AskQwenAsync(phrase, AskForPlanAsync, cancellation).ConfigureAwait(false);
        if (interpretation.Meaning is { } understood)
        {
            interpretation = interpretation.WithTroopChoices(await ChooseTroopsAsync(understood, report, deadline, cancellation).ConfigureAwait(false));
        }

        return (interpretation.Meaning is { AwaitsOrder: true } ? Interpretation<VoicePlan>.Unfinished(phrase, OrderBeginning.Hint).WithQwenTime(interpretation.QwenTime) : interpretation).WithModelAnswer(answer);

        async Task<VoicePlan> AskForPlanAsync()
        {
            answer = await UseQwen(Orders, () => _qwen.CompleteAsync(order, report, deadline)).ConfigureAwait(false);
            return QwenClient.ReadPlan(answer, order, report);
        }
    }

    private async Task<IReadOnlyList<Interpretation<IReadOnlyList<FormationKind>>>> ChooseTroopsAsync(VoicePlan plan, BattleReport? report, CancellationToken deadline, CancellationToken cancellation)
    {
        var choices = new List<Interpretation<IReadOnlyList<FormationKind>>>();
        foreach (var group in plan.Groups)
        {
            InventedNumbers.ReplaceWithKind(group, report);
            if (TroopQuestion.About(group, report) is not { } question)
            {
                continue;
            }

            using var choiceDeadline = StartDeadline(deadline, TroopChoiceTimeout);
            var ask = () => UseQwen(Orders, () => _qwen.ChooseTroopAsync(question, choiceDeadline.Token));
            var choice = await AskQwenAsync(question.To, ask, cancellation, TroopChoiceTimeout).ConfigureAwait(false);
            if (choice.Meaning is { } chosen)
            {
                group.Name(chosen);
            }

            choices.Add(choice);
        }

        return choices;
    }

    private Task<AnswerChoice> ChooseAsync(IReadOnlyList<string> answers, string phrase, CancellationToken deadline) =>
        NumberedAnswers.Find(answers, phrase) is { } choice ? Task.FromResult(choice) : UseQwen(Answers, () => _qwen.ChooseAsync(answers, phrase, deadline));

    private Task<T> UseQwen<T>(string purpose, Func<Task<T>> ask)
    {
        _qwenWarmth.Use(purpose);
        return ask();
    }

    private Task WarmUpWhisperAsync() => _whisperWarmth.WarmUpAsync(Speech, cancellation => _whisper.TranscribeAsync(Silence, cancellation));

    private static Func<TimeSpan> StartClock()
    {
        var clock = Stopwatch.StartNew();
        return () => clock.Elapsed;
    }

    private async Task<Interpretation<T>> InterpretAsync<T>(Utterance utterance, Func<string, CancellationToken, Task<Interpretation<T>>> understand, CancellationToken cancellation)
        where T : class
    {
        using var deadline = StartDeadline(cancellation);
        var transcript = await TranscribeAsync(utterance, deadline.Token, cancellation).ConfigureAwait(false);
        return transcript.Meaning switch
        {
            null => Interpretation<T>.Failed(transcript.Phrase, transcript.Problem!).WithWhisperTime(transcript.WhisperTime),
            "" => Interpretation<T>.Failed("", "no speech was heard").WithWhisperTime(transcript.WhisperTime),
            var phrase => (await understand(phrase, deadline.Token).ConfigureAwait(false)).WithWhisperTime(transcript.WhisperTime)
        };
    }

    private async Task<Interpretation<string>> TranscribeAsync(Utterance utterance, CancellationToken deadline, CancellationToken cancellation)
    {
        _whisperWarmth.Use(Speech);
        var startedAt = _now();
        var transcript = await AskAsync("Whisper", "", _whisper.TranscribeAsync(utterance, deadline), cancellation).ConfigureAwait(false);
        return transcript.WithWhisperTime(_now() - startedAt);
    }

    private async Task<Interpretation<T>> AskQwenAsync<T>(string phrase, Func<Task<T>> ask, CancellationToken cancellation, TimeSpan? timeout = null)
        where T : class
    {
        var startedAt = _now();
        var interpretation = await AskAsync("Qwen", phrase, ask(), cancellation, timeout).ConfigureAwait(false);
        return interpretation.WithQwenTime(_now() - startedAt);
    }

    private async Task<Interpretation<T>> AskAsync<T>(string server, string phrase, Task<T> answer, CancellationToken cancellation, TimeSpan? timeout = null)
        where T : class
    {
        try
        {
            return Interpretation<T>.Understood(phrase, await answer.ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            return Interpretation<T>.Failed(phrase, $"{server} did not answer within {(timeout ?? _timeout).TotalSeconds:0.#} s");
        }
        catch (HttpRequestException exception)
        {
            return Interpretation<T>.Failed(phrase, $"{server} failed: {exception.GetBaseException().Message}");
        }
        catch (JsonException exception)
        {
            return Interpretation<T>.Failed(phrase, $"{server} gave an unreadable answer: {exception.Message}");
        }
    }

    private CancellationTokenSource StartDeadline(CancellationToken cancellation) => StartDeadline(cancellation, _timeout);

    private static CancellationTokenSource StartDeadline(CancellationToken cancellation, TimeSpan timeout)
    {
        var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(timeout);
        return deadline;
    }
}

using System;
using System.Collections.Generic;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

public sealed class Interpretation<T>
    where T : class
{
    private Interpretation(string phrase, T? meaning, string? problem, bool isUnfinished = false)
    {
        Phrase = phrase;
        Meaning = meaning;
        Problem = problem;
        IsUnfinished = isUnfinished;
    }

    public string Phrase { get; }

    public T? Meaning { get; }

    public string? Problem { get; }

    public bool IsUnfinished { get; }

    public bool IsTalk { get; private set; }

    public string? ModelAnswer { get; private set; }

    public TimeSpan? WhisperTime { get; private set; }

    public TimeSpan? QwenTime { get; private set; }

    public IReadOnlyList<Interpretation<IReadOnlyList<FormationKind>>> TroopChoices { get; private set; } = [];

    public Interpretation<VoicePlan>? RestoredOrders { get; private set; }

    public IReadOnlyList<string> Replacements { get; private set; } = [];

    public static Interpretation<T> Understood(string phrase, T meaning) => new(phrase, meaning, null);

    public static Interpretation<T> Failed(string phrase, string problem) => new(phrase, null, problem);

    public static Interpretation<T> Unfinished(string phrase, string hint) => new(phrase, null, hint, true);

    internal Interpretation<T> AsTalk() => With(copy => copy.IsTalk = true);

    internal Interpretation<T> WithModelAnswer(string? answer) => With(copy => copy.ModelAnswer = answer);

    internal Interpretation<T> WithWhisperTime(TimeSpan? time) => With(copy => copy.WhisperTime = time);

    internal Interpretation<T> WithQwenTime(TimeSpan? time) => With(copy => copy.QwenTime = time);

    internal Interpretation<T> WithRestoredOrders(Interpretation<VoicePlan>? orders) => With(copy => copy.RestoredOrders = orders);

    internal Interpretation<T> WithReplacements(IReadOnlyList<string> replacements) => With(copy => copy.Replacements = replacements);

    internal Interpretation<T> WithTroopChoices(IReadOnlyList<Interpretation<IReadOnlyList<FormationKind>>> choices) => With(copy => copy.TroopChoices = choices);

    private Interpretation<T> With(Action<Interpretation<T>> change)
    {
        var copy = (Interpretation<T>)MemberwiseClone();
        change(copy);
        return copy;
    }
}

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

    public static Interpretation<T> Understood(string phrase, T meaning) => new(phrase, meaning, null);

    public static Interpretation<T> Failed(string phrase, string problem) => new(phrase, null, problem);

    public static Interpretation<T> Unfinished(string phrase, string hint) => new(phrase, null, hint, true);
}

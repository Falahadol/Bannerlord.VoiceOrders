namespace Bannerlord.VoiceOrders.Core.Speech;

public sealed class Interpretation<T>
    where T : class
{
    private Interpretation(string phrase, T? meaning, string? problem)
    {
        Phrase = phrase;
        Meaning = meaning;
        Problem = problem;
    }

    public string Phrase { get; }

    public T? Meaning { get; }

    public string? Problem { get; }

    public static Interpretation<T> Understood(string phrase, T meaning) => new(phrase, meaning, null);

    public static Interpretation<T> Failed(string phrase, string problem) => new(phrase, null, problem);
}

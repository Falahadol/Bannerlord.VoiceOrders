namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class AnswerOption
{
    public AnswerOption(string text, bool isAvailable, string hint)
    {
        Text = PlainText.From(text);
        IsAvailable = isAvailable;
        Hint = PlainText.From(hint);
    }

    public string Text { get; }

    public bool IsAvailable { get; }

    public string Hint { get; }
}

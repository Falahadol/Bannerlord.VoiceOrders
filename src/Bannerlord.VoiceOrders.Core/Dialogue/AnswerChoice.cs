namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class AnswerChoice
{
    private AnswerChoice(int? index) => Index = index;

    public static AnswerChoice None { get; } = new(null);

    public int? Index { get; }

    public static AnswerChoice Of(int index) => new(index);
}

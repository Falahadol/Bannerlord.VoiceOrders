using System.Text.RegularExpressions;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class AnswerOption
{
    private static readonly Regex Markup = new("<[^>]*>", RegexOptions.CultureInvariant);
    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.CultureInvariant);

    public AnswerOption(string text, bool isAvailable, string hint)
    {
        Text = ToPlain(text);
        IsAvailable = isAvailable;
        Hint = ToPlain(hint);
    }

    public string Text { get; }

    public bool IsAvailable { get; }

    public string Hint { get; }

    private static string ToPlain(string text) => Whitespace.Replace(Markup.Replace(text, ""), " ").Trim();
}

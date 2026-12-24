namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class NewsItem
{
    public NewsItem(string text, int daysAgo, NewsCircle circle)
    {
        Text = PlainText.From(text);
        DaysAgo = daysAgo;
        Circle = circle;
    }

    public string Text { get; }

    public int DaysAgo { get; }

    public NewsCircle Circle { get; }
}

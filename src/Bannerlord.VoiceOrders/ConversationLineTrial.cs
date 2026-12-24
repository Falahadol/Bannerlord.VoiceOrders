using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Dialogue;

namespace Bannerlord.VoiceOrders;

internal sealed class ConversationLineTrial
{
    public const string ShortLine = "Проба. Эти слова написал мод, а не игра.";

    public const string LongLine =
        "Проба длинного ответа. Я слышал о вас, путник: говорят, вы держите слово и платите своим людям вовремя. "
        + "Но война — дело дорогое, а мой сеньор не любит чужаков. Если хотите служить ему, ступайте к нему сами. "
        + "А если пришли торговать, называйте цену, и мы посмотрим, стоит ли она моего времени.";

    private readonly ITalkKey _key;
    private readonly TrialLines _lines = new(ShortLine, LongLine);

    public ConversationLineTrial(ITalkKey key) => _key = key;

    public void Tick()
    {
        if (!_key.IsPressed || !Conversation.IsInProgress)
        {
            return;
        }

        if (Conversation.FocusedScreen is { } screen && ConversationMenu.IsShownOn(screen))
        {
            screen.DialogText = _lines.Replace(screen.DialogText);
            GameLog.Show("trial, the line has been changed");
        }
        else
        {
            GameLog.Show("trial, there is no line to change now");
        }
    }
}

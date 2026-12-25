namespace Bannerlord.VoiceOrders.Core.Dialogue;

internal static class PastDay
{
    public static string Name(int daysAgo) => daysAgo switch
    {
        <= 0 => "сегодня",
        1 => "вчера",
        _ => $"{daysAgo} дн. назад"
    };
}

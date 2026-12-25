using System;

namespace Bannerlord.VoiceOrders;

internal static class GameLog
{
    public static event Action<string>? Shown;

    public static void Show(string message) => Shown?.Invoke(message);
}

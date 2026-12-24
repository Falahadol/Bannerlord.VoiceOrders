using TaleWorlds.Library;

namespace Bannerlord.VoiceOrders;

internal static class GameLog
{
    public static void Show(string message) =>
        InformationManager.DisplayMessage(new InformationMessage($"Voice Orders: {message}"));
}

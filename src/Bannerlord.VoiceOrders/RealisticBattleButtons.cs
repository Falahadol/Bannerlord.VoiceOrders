using TaleWorlds.ScreenSystem;

namespace Bannerlord.VoiceOrders;

internal static class RealisticBattleButtons
{
    private const string LayerName = "RBMChangelogBadge";

    public static void Hide()
    {
        if (ScreenManager.TopScreen is { IsFinalized: false } screen && screen.FindLayer<ScreenLayer>(LayerName) is { } buttons)
        {
            screen.RemoveLayer(buttons);
        }
    }
}

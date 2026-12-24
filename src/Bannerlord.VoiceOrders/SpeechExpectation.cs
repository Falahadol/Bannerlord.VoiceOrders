using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders;

internal static class SpeechExpectation
{
    public static ExpectedSpeech Current
    {
        get
        {
            if (Conversation.IsInProgress)
            {
                return ConversationMenu.IsShownOn(Conversation.FocusedScreen) ? ExpectedSpeech.Answer : ExpectedSpeech.Nothing;
            }

            return !IsGamePaused && Mission.Current?.GetMissionBehavior<VoiceOrdersMissionBehavior>() is { CanPlayerGiveOrders: true }
                ? ExpectedSpeech.Order
                : ExpectedSpeech.Nothing;
        }
    }

    public static bool IsPlaceToSpeak => Conversation.FocusedScreen is not null || Current == ExpectedSpeech.Order;

    private static bool IsGamePaused => MBCommon.IsPaused || GameStateManager.Current is { ActiveStateDisabledByUser: true };
}

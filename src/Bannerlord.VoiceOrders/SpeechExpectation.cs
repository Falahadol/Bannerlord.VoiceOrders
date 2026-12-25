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
                var screen = Conversation.FocusedScreen;
                return ConversationMenu.IsShownOn(screen) ? ExpectedSpeech.Answer
                    : ConversationPage.IsShownOn(screen) ? ExpectedSpeech.Continuation
                    : ExpectedSpeech.Nothing;
            }

            return !IsGamePaused && Mission.Current?.GetMissionBehavior<VoiceOrdersMissionBehavior>() is { CanPlayerGiveOrders: true }
                ? ExpectedSpeech.Order
                : ExpectedSpeech.Nothing;
        }
    }

    public static bool IsPlaceToSpeak => Conversation.FocusedScreen is not null || Current == ExpectedSpeech.Order;

    private static bool IsGamePaused => MBCommon.IsPaused || GameStateManager.Current is { ActiveStateDisabledByUser: true };
}

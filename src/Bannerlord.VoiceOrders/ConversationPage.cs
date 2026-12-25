using System;
using Bannerlord.VoiceOrders.Core.Dialogue;
using TaleWorlds.CampaignSystem.ViewModelCollection.Conversation;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders;

internal sealed class ConversationPage : ITalkPage
{
    private readonly Func<MissionConversationVM?> _findScreen;
    private readonly MissionConversationVM _screen;
    private readonly string _line;
    private bool _isTurned;

    private ConversationPage(Func<MissionConversationVM?> findScreen, MissionConversationVM screen)
    {
        _findScreen = findScreen;
        _screen = screen;
        _line = screen.DialogText;
    }

    public bool IsOpen => !_isTurned && _findScreen() is { } screen && screen == _screen && IsShownOn(screen) && screen.DialogText == _line;

    public static bool IsShownOn(MissionConversationVM? screen) =>
        screen is { AnswerList.Count: 0, SelectedAnOptionOrLinkThisFrame: false } && Mission.Current?.Mode != MissionMode.Barter;

    public static ConversationPage? Find(Func<MissionConversationVM?> findScreen)
    {
        var screen = findScreen();
        return IsShownOn(screen) ? new ConversationPage(findScreen, screen!) : null;
    }

    public void Turn()
    {
        _isTurned = true;
        _screen.ExecuteContinue();
    }
}

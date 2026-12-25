using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;
using TaleWorlds.CampaignSystem;

namespace Bannerlord.VoiceOrders;

internal sealed class FarewellPages
{
    private static readonly TimeSpan TimeToRead = TimeSpan.FromSeconds(3);

    private readonly Func<TimeSpan> _readClock;
    private readonly Func<bool> _isCharacterSpeaking;
    private IReadOnlyList<string> _offeredIds = Array.Empty<string>();
    private ConversationPage? _page;
    private TimeSpan _shownAt;

    public FarewellPages(Func<TimeSpan> readClock, Func<bool> isCharacterSpeaking)
    {
        _readClock = readClock;
        _isCharacterSpeaking = isCharacterSpeaking;
    }

    public void Tick()
    {
        if (!Conversation.IsInProgress)
        {
            _offeredIds = Array.Empty<string>();
            _page = null;
            return;
        }

        var manager = Campaign.Current.ConversationManager;
        if (ConversationMenu.IsShownOn(Conversation.FocusedScreen))
        {
            _offeredIds = manager.CurOptions.Select(option => option.Id).ToList();
            _page = null;
            return;
        }

        if (!TalkExits.IsFarewell(_offeredIds.ElementAtOrDefault(manager.LastSelectedButtonIndex)))
        {
            return;
        }

        var now = _readClock();
        if (_page is not { IsOpen: true })
        {
            _page = ConversationPage.Find(() => Conversation.FocusedScreen);
            _shownAt = now;
        }

        if (_page is { } page && now - _shownAt >= TimeToRead && !_isCharacterSpeaking())
        {
            page.Turn();
        }
    }
}

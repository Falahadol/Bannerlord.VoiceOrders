using System;
using Bannerlord.VoiceOrders.Core.Dialogue;
using TaleWorlds.CampaignSystem;

namespace Bannerlord.VoiceOrders;

internal sealed class LordVoice
{
    private readonly LordConversation _conversation;
    private TalkMenu? _menu;

    public LordVoice(TalkInterpreter interpret) => _conversation = new LordConversation(interpret, GameLog.Show);

    public bool CanTalk => _menu is { IsOpen: true };

    public void Say(string phrase)
    {
        if (_menu is not { IsOpen: true } menu)
        {
            throw new InvalidOperationException("There is no lord to talk to.");
        }

        _conversation.Say(phrase, menu, LordFactsReader.Read(Hero.OneToOneConversationHero));
    }

    public void Tick()
    {
        if (!Conversation.IsInProgress)
        {
            Close();
            return;
        }

        if (_menu is not { IsOpen: true })
        {
            _menu = TalkMenu.Find(() => Conversation.FocusedScreen);
        }

        _conversation.Tick(_menu);
    }

    public void Close()
    {
        _menu = null;
        _conversation.Forget();
    }
}

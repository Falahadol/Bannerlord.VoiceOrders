using System;
using System.Collections.Generic;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Speech;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders;

internal sealed class HandsFreeVoice : IVoice
{
    private readonly HandsFreeListening _listening;
    private readonly CalledOrders _orders;
    private readonly HandsFreeAnswers _answers;
    private readonly SpokenTalk _talk;
    private ConversationMenu? _menu;

    public HandsFreeVoice(HandsFreeListening listening, SpeechInterpreter interpreter, Keyword keyword)
    {
        _listening = listening;
        _orders = new CalledOrders(interpreter, keyword);
        _answers = new HandsFreeAnswers(interpreter, keyword, GameLog.Show);
        _talk = SpokenTalk.HandsFree(new ConversationLord(), interpreter, keyword, GameLog.Show);
    }

    public void Tick()
    {
        var expected = SpeechExpectation.Current;
        var now = _listening.Now;
        var phrases = _listening.Listen(expected != ExpectedSpeech.Nothing);

        if (expected == ExpectedSpeech.Order)
        {
            HearOrders(phrases);
            phrases = Array.Empty<SpokenPhrase>();
        }

        _talk.Tick(now);
        if (_talk.CanTalk)
        {
            TellTheLord(phrases);
            _menu = null;
            phrases = Array.Empty<SpokenPhrase>();
        }
        else if (_menu is not { IsOpen: true })
        {
            _menu = ConversationMenu.Find(() => Conversation.FocusedScreen);
        }

        _answers.Tick(_menu, now, phrases);
    }

    public void Close()
    {
        _listening.Close();
        _answers.Forget();
        _talk.Forget();
    }

    private void TellTheLord(IEnumerable<SpokenPhrase> phrases)
    {
        foreach (var phrase in phrases)
        {
            _talk.Hear(phrase.Speech, phrase.StartedAt);
        }
    }

    private void HearOrders(IReadOnlyList<SpokenPhrase> phrases)
    {
        var battle = Mission.Current.GetMissionBehavior<VoiceOrdersMissionBehavior>();
        foreach (var phrase in phrases)
        {
            battle.Hear(cancellation => _orders.HearAsync(phrase, cancellation));
        }
    }
}

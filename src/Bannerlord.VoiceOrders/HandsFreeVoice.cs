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
    private ConversationMenu? _menu;

    public HandsFreeVoice(HandsFreeListening listening, SpeechInterpreter interpreter, Keyword keyword)
    {
        _listening = listening;
        _orders = new CalledOrders(interpreter, keyword);
        _answers = new HandsFreeAnswers(interpreter, keyword, GameLog.Show);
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

        if (_menu is not { IsOpen: true })
        {
            _menu = ConversationMenu.Find(() => Conversation.FocusedScreen);
        }

        _answers.Tick(_menu, now, phrases);
    }

    public void Close()
    {
        _listening.Close();
        _answers.Forget();
    }

    private void HearOrders(IReadOnlyList<SpokenPhrase> phrases)
    {
        var battle = Mission.Current.GetMissionBehavior<VoiceOrdersMissionBehavior>();
        foreach (var phrase in phrases)
        {
            battle.Hear((report, cancellation) => _orders.HearAsync(phrase, report, cancellation));
        }
    }
}

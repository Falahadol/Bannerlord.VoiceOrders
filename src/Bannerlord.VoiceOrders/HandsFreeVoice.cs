using System;
using System.Collections.Generic;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Speech;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders;

internal sealed class HandsFreeVoice : IVoice
{
    private readonly MicrophoneSwitch _microphone;
    private readonly CalledOrders _orders;
    private readonly HandsFreeAnswers _answers;
    private ConversationMenu? _menu;

    public HandsFreeVoice(MicrophoneSwitch microphone, SpeechInterpreter interpreter, Keyword keyword)
    {
        _microphone = microphone;
        _orders = new CalledOrders(interpreter, keyword);
        _answers = new HandsFreeAnswers(interpreter, keyword, GameLog.Show);
    }

    public void Tick()
    {
        var expected = SpeechExpectation.Current;
        var now = _microphone.Now;
        var phrases = _microphone.Listen(expected != ExpectedSpeech.Nothing);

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
        _microphone.Close();
        _answers.Forget();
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

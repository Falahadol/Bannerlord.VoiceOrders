using System;
using System.Diagnostics;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Journal;

namespace Bannerlord.VoiceOrders;

internal sealed class ConversationVoice : IVoice
{
    private readonly PushToTalk _talk;
    private readonly SpokenAnswer _answer;
    private readonly SpokenTalk _lordTalk;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private ConversationMenu? _menuInQuestion;
    private TimeSpan? _addressedLordAt;

    public ConversationVoice(PushToTalk talk, AnswerInterpreter interpret, SpokenTalk lordTalk)
    {
        _talk = talk;
        _answer = new SpokenAnswer(interpret, GameLog.Show);
        _lordTalk = lordTalk;
    }

    public void Tick()
    {
        var now = _clock.Elapsed;
        _lordTalk.Tick(now);
        if (Conversation.IsInProgress)
        {
            Listen(now);
        }
        else
        {
            StopListening();
        }

        _answer.Tick();
    }

    public void Close()
    {
        StopListening();
        _answer.Forget();
        _lordTalk.Forget();
    }

    private void Listen(TimeSpan now)
    {
        if (_talk.Listen(true) is { } utterance)
        {
            if (_addressedLordAt is { } startedAt)
            {
                _lordTalk.Hear(utterance, new SpeechTiming(startedAt, now, () => _clock.Elapsed));
            }
            else if (_menuInQuestion is { } menu)
            {
                _answer.Hear(utterance, menu);
            }
        }

        if (_talk.IsKeyPressed)
        {
            _addressedLordAt = _lordTalk.CanTalk ? now : null;
            _menuInQuestion = _lordTalk.CanTalk ? null : ConversationMenu.Find(() => Conversation.FocusedScreen);
            if (_addressedLordAt is null && _menuInQuestion is null)
            {
                GameLog.Show("there is nothing to answer now");
            }
        }
    }

    private void StopListening()
    {
        _menuInQuestion = null;
        _addressedLordAt = null;
        _talk.Close();
    }
}

using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Journal;

namespace Bannerlord.VoiceOrders;

internal sealed class ConversationVoice : IVoice
{
    private readonly PushToTalk _talk;
    private readonly Func<Task> _warmUpForAnswers;
    private readonly SpokenAnswer _answer;
    private readonly SpokenTalk _lordTalk;
    private readonly SpokenPages _pages;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private ConversationMenu? _menuInQuestion;
    private ConversationPage? _page;
    private TimeSpan _pressedAt;
    private TimeSpan? _addressedLordAt;

    public ConversationVoice(PushToTalk talk, AnswerInterpreter interpret, Func<Task> warmUpForAnswers, SpokenTalk lordTalk, SpokenPages pages)
    {
        _talk = talk;
        _warmUpForAnswers = warmUpForAnswers;
        _answer = new SpokenAnswer(interpret, GameLog.Show);
        _lordTalk = lordTalk;
        _pages = pages;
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
        _pages.Tick();
        AnswerWhatWasSaidOnPages(now);
    }

    public void Close()
    {
        StopListening();
        _answer.Forget();
        _lordTalk.Forget();
        _pages.Forget();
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
            else if (_page is { } page)
            {
                _pages.Hear(utterance, new SpeechTiming(_pressedAt, now, () => _clock.Elapsed), page);
            }
        }

        if (_talk.IsKeyPressed)
        {
            _addressedLordAt = _lordTalk.CanTalk ? now : null;
            _menuInQuestion = _lordTalk.CanTalk ? null : ConversationMenu.Find(() => Conversation.FocusedScreen);
            _page = _addressedLordAt is null && _menuInQuestion is null ? ConversationPage.Find(() => Conversation.FocusedScreen) : null;
            _pressedAt = now;
            if (_menuInQuestion is not null)
            {
                _ = _warmUpForAnswers();
            }

            if (_addressedLordAt is null && _menuInQuestion is null && _page is null)
            {
                GameLog.Show("there is nothing to answer now");
            }
        }
    }

    private void AnswerWhatWasSaidOnPages(TimeSpan now)
    {
        if (!Conversation.IsInProgress)
        {
            _pages.Forget();
        }
        else if (_lordTalk.CanTalk)
        {
            while (_pages.TakeUnanswered() is { } speech)
            {
                _lordTalk.Hear(speech, new SpeechTiming(now, now, () => _clock.Elapsed));
            }
        }
        else if (!_answer.IsWaiting && ConversationMenu.Find(() => Conversation.FocusedScreen) is { } menu && _pages.TakeUnanswered() is { } speech)
        {
            _answer.Hear(speech, menu);
        }
    }

    private void StopListening()
    {
        _menuInQuestion = null;
        _addressedLordAt = null;
        _page = null;
        _talk.Close();
    }
}

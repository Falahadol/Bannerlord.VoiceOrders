using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Journal;
using Bannerlord.VoiceOrders.Core.Settings;
using Bannerlord.VoiceOrders.Core.Speech;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders;

internal sealed class HandsFreeVoice : IVoice
{
    private readonly MicrophoneSwitch _microphone;
    private readonly ConditionalWeakTable<VoiceOrdersMissionBehavior, CalledOrders> _orders = new();
    private readonly SpeechInterpreter _interpreter;
    private readonly Keyword _keyword;
    private readonly MicrophoneMode _mode;
    private readonly HandsFreeAnswers _answers;
    private readonly SpokenTalk _lordTalk;
    private readonly SpokenPages _pages;
    private readonly Func<bool> _isCharacterSpeaking;
    private readonly EchoGuard _echo = new();
    private ConversationMenu? _menu;
    private ConversationPage? _page;
    private TimeSpan _pageShownAt;

    public HandsFreeVoice(MicrophoneSwitch microphone, SpeechInterpreter interpreter, Keyword keyword, MicrophoneMode mode, SpokenTalk lordTalk, SpokenPages pages, Func<bool> isCharacterSpeaking)
    {
        _microphone = microphone;
        _interpreter = interpreter;
        _keyword = keyword;
        _mode = mode;
        _answers = new HandsFreeAnswers(interpreter, keyword, GameLog.Show);
        _lordTalk = lordTalk;
        _pages = pages;
        _isCharacterSpeaking = isCharacterSpeaking;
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

        phrases = _echo.Mark(phrases, _isCharacterSpeaking(), now);
        TurnPages(phrases, now);
        _lordTalk.Tick(now);
        if (_lordTalk.CanTalk)
        {
            TellTheLord(TakeSaidOnPages(now).Concat(phrases));
            _menu = null;
            phrases = Array.Empty<SpokenPhrase>();
        }
        else if (_menu is not { IsOpen: true })
        {
            _menu = ConversationMenu.Find(() => Conversation.FocusedScreen);
        }

        _answers.Tick(_menu, now, _menu is null ? phrases : TakeSaidOnPages(now).Concat(phrases).ToList());
    }

    public void Close()
    {
        _microphone.Close();
        _answers.Forget();
        _lordTalk.Forget();
        _pages.Forget();
    }

    private void TellTheLord(IEnumerable<SpokenPhrase> phrases)
    {
        foreach (var phrase in phrases)
        {
            _lordTalk.Hear(phrase.Speech, SpeechTiming.Of(phrase, () => _microphone.Now), phrase.MayBeEcho);
        }
    }

    private IEnumerable<SpokenPhrase> TakeSaidOnPages(TimeSpan now)
    {
        while (_pages.TakeUnanswered() is { } speech)
        {
            yield return new SpokenPhrase(speech, now, now, speech.Duration);
        }
    }

    private void TurnPages(IEnumerable<SpokenPhrase> phrases, TimeSpan now)
    {
        if (!Conversation.IsInProgress)
        {
            _pages.Forget();
        }

        _pages.Tick();
        if (_page is not { IsOpen: true })
        {
            _page = ConversationPage.Find(() => Conversation.FocusedScreen);
            _pageShownAt = now;
        }

        if (_page is { } page)
        {
            foreach (var phrase in phrases)
            {
                _pages.Hear(phrase.Speech, SpeechTiming.Of(phrase, () => _microphone.Now), phrase.StartedAt >= _pageShownAt ? page : null, phrase.MayBeEcho);
            }
        }
    }

    private void HearOrders(IReadOnlyList<SpokenPhrase> phrases)
    {
        var battle = Mission.Current.GetMissionBehavior<VoiceOrdersMissionBehavior>();
        var orders = _orders.GetValue(battle, _ => new CalledOrders(_interpreter, _keyword, _mode));
        foreach (var phrase in phrases)
        {
            battle.Hear(SpeechTiming.Of(phrase, () => _microphone.Now), (report, cancellation) => orders.HearAsync(phrase, report, cancellation));
        }
    }
}

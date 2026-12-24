using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Dialogue;

namespace Bannerlord.VoiceOrders;

internal sealed class ConversationVoice : IVoice
{
    private readonly PushToTalk _talk;
    private readonly SpokenAnswer _answer;
    private ConversationMenu? _menuInQuestion;

    public ConversationVoice(PushToTalk talk, AnswerInterpreter interpret)
    {
        _talk = talk;
        _answer = new SpokenAnswer(interpret, GameLog.Show);
    }

    public void Tick()
    {
        if (Conversation.IsInProgress)
        {
            Listen();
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
    }

    private void Listen()
    {
        if (_talk.Listen(true) is { } utterance && _menuInQuestion is { } menu)
        {
            _answer.Hear(utterance, menu);
        }

        if (_talk.IsKeyPressed)
        {
            _menuInQuestion = ConversationMenu.Find(() => Conversation.FocusedScreen);
            if (_menuInQuestion is null)
            {
                GameLog.Show("there is nothing to answer now");
            }
        }
    }

    private void StopListening()
    {
        _menuInQuestion = null;
        _talk.Close();
    }
}

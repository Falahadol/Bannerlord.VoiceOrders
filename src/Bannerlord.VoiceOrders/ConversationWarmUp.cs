using System;
using System.Threading.Tasks;

namespace Bannerlord.VoiceOrders;

internal sealed class ConversationWarmUp
{
    private readonly Func<Task> _warmUp;
    private bool _wasInProgress;

    public ConversationWarmUp(Func<Task> warmUp) => _warmUp = warmUp;

    public void Tick()
    {
        var isInProgress = Conversation.IsInProgress;
        if (isInProgress && !_wasInProgress)
        {
            _ = _warmUp();
        }

        _wasInProgress = isInProgress;
    }
}

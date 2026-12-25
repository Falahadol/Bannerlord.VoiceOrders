namespace Bannerlord.VoiceOrders.Core.Dialogue;

public interface ITalkPage
{
    bool IsOpen { get; }

    void Turn();
}

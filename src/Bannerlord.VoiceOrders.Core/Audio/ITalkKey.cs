namespace Bannerlord.VoiceOrders.Core.Audio;

public interface ITalkKey
{
    bool IsPressed { get; }

    bool IsDown { get; }
}

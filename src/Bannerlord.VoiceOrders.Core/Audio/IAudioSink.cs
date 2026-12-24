namespace Bannerlord.VoiceOrders.Core.Audio;

public interface IAudioSink
{
    void Append(byte[] data, int count);
}

using Bannerlord.VoiceOrders.Core.Audio;

namespace Bannerlord.VoiceOrders.Core.Tests;

internal sealed class FakeTalkKey : ITalkKey
{
    public bool IsPressed { get; private set; }

    public bool IsDown { get; private set; }

    public void Press() => (IsPressed, IsDown) = (true, true);

    public void Hold() => (IsPressed, IsDown) = (false, true);

    public void Release() => (IsPressed, IsDown) = (false, false);
}

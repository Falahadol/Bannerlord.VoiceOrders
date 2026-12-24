using Bannerlord.VoiceOrders.Core.Audio;
using TaleWorlds.InputSystem;

namespace Bannerlord.VoiceOrders;

internal sealed class KeyboardTalkKey : ITalkKey
{
    private readonly InputKey _key;

    public KeyboardTalkKey(InputKey key) => _key = key;

    public bool IsPressed => Input.IsKeyPressed(_key);

    public bool IsDown => Input.IsKeyDown(_key);
}

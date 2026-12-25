using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders.Sieges;

internal static class MachineState
{
    public static bool IsStanding(this UsableMachine machine) =>
        !machine.IsDisabled && !machine.IsDestroyed && machine.GameEntity.IsVisibleIncludeParents();
}

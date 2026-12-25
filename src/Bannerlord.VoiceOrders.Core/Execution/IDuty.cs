namespace Bannerlord.VoiceOrders.Core.Execution;

internal interface IDuty
{
    bool IsBegun { get; }

    bool HasLostTarget { get; }

    void Tick(float now);
}

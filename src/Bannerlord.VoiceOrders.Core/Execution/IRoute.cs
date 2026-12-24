namespace Bannerlord.VoiceOrders.Core.Execution;

internal interface IRoute
{
    bool IsTargetSettled { get; }

    Destination? Next();
}

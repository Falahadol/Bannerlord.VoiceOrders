namespace Bannerlord.VoiceOrders.Core.Execution;

internal interface IRoute
{
    bool IsTargetSettled { get; }

    bool IsBreakingThrough { get; }

    bool HasBrokenThrough { get; }

    Destination? Next();
}

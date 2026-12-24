namespace Bannerlord.VoiceOrders.Core.Plans;

internal static class OrderKindTraits
{
    public static bool ChangesPosition(this OrderKind order) =>
        order is OrderKind.Move
            or OrderKind.MoveTo
            or OrderKind.FollowMe
            or OrderKind.Charge
            or OrderKind.Advance
            or OrderKind.FallBack
            or OrderKind.StandYourGround
            or OrderKind.Retreat
            or OrderKind.AIControlOn;
}

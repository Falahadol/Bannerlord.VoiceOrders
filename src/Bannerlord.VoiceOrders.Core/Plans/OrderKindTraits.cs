namespace Bannerlord.VoiceOrders.Core.Plans;

public static class OrderKindTraits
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
            or OrderKind.AIControlOn
            or OrderKind.Circle
            or OrderKind.Protect
            or OrderKind.Surround
            or OrderKind.Skirmish
            or OrderKind.Melee
            or OrderKind.Split
        || order.ConcernsSiege();

    public static bool IsCharge(this OrderKind order) => order is OrderKind.Charge or OrderKind.Melee;

    public static bool IsArc(this OrderKind order) => order is OrderKind.ArrangementArc or OrderKind.ArrangementWideArc or OrderKind.ArrangementConvexArc;

    public static bool IsAboutVolleys(this OrderKind order) => order is OrderKind.TakeAim or OrderKind.Volley or OrderKind.FireInVolleys;

    public static bool ConcernsSiege(this OrderKind order) =>
        order is OrderKind.Man
            or OrderKind.Leave
            or OrderKind.Destroy
            or OrderKind.CloseGate
            or OrderKind.OpenGate
            or OrderKind.Guard;
}

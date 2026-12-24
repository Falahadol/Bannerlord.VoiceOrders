using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders.Tests;

internal sealed class RecordingOrderController : OrderController
{
    private RecordingOrderController()
        : base(null, null, null)
    {
    }

    public List<GameOrder> Received { get; private set; } = new();

    public Func<bool> IsIssuing { get; private set; } = () => false;

    public override void SetOrder(OrderType orderType) =>
        Record(new GameOrder(nameof(SetOrder), orderType), () => base.SetOrder(orderType));

    public override void SetOrderWithAgent(OrderType orderType, Agent agent) =>
        Record(new GameOrder(nameof(SetOrderWithAgent), orderType) { Agent = agent }, () => base.SetOrderWithAgent(orderType, agent));

    public override void SetOrderWithFormation(OrderType orderType, Formation orderFormation) =>
        Record(new GameOrder(nameof(SetOrderWithFormation), orderType) { Target = orderFormation }, () => base.SetOrderWithFormation(orderType, orderFormation));

    public override void SetOrderWithPosition(OrderType orderType, WorldPosition orderPosition) =>
        Record(new GameOrder(nameof(SetOrderWithPosition), orderType) { Points = new[] { orderPosition.AsVec2 } }, () => base.SetOrderWithPosition(orderType, orderPosition));

    public override void SetOrderWithTwoPositions(OrderType orderType, WorldPosition position1, WorldPosition position2) =>
        Record(
            new GameOrder(nameof(SetOrderWithTwoPositions), orderType) { Points = new[] { position1.AsVec2, position2.AsVec2 } },
            () => base.SetOrderWithTwoPositions(orderType, position1, position2));

    public override void SetOrderWithOrderableObject(IOrderable target)
    {
        Received.Add(new GameOrder(nameof(SetOrderWithOrderableObject), target.GetOrder(SelectedFormations[0].Team.Side))
        {
            Object = target,
            Formations = SelectedFormations.ToList(),
            IsVoiced = AreGesturesEnabled(),
            IsIssuing = IsIssuing()
        });
        var gestures = BackupAndDisableGesturesEnabled();
        base.SetOrderWithOrderableObject(target);
        RestoreGesturesEnabled(gestures);
    }

    private void Record(GameOrder order, Action letTheGameCheckTheOrder)
    {
        order.Formations = SelectedFormations.ToList();
        order.IsVoiced = BackupAndDisableGesturesEnabled();
        order.IsIssuing = IsIssuing();
        Received.Add(order);

        var selection = (MBList<Formation>)SelectedFormations;
        selection.Clear();
        letTheGameCheckTheOrder();
        selection.AddRange(order.Formations);
        RestoreGesturesEnabled(order.IsVoiced);
    }
}

internal sealed class GameOrder
{
    public GameOrder(string method, OrderType type)
    {
        Method = method;
        Type = type;
    }

    public string Method { get; }

    public OrderType Type { get; }

    public IReadOnlyList<Formation> Formations { get; set; } = Array.Empty<Formation>();

    public Agent? Agent { get; set; }

    public Formation? Target { get; set; }

    public IOrderable? Object { get; set; }

    public IReadOnlyList<Vec2> Points { get; set; } = Array.Empty<Vec2>();

    public bool IsVoiced { get; set; }

    public bool IsIssuing { get; set; }

    public override string ToString() => $"{Method}({Type})";
}

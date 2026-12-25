using System;
using System.Diagnostics;
using Bannerlord.VoiceOrders.Core.Sieges;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using Debug = TaleWorlds.Library.Debug;

namespace Bannerlord.VoiceOrders.Sieges;

internal sealed class SiegeWatchBehavior : MissionBehavior
{
    private const float LookPeriod = 1;

    private readonly Func<UsableMachine, bool> _isAbandonedByOrder;
    private readonly SiegeWatch _watch = new(Write);
    private readonly Stopwatch _stopwatch = new();
    private SiegeScout? _scout;
    private OrderController? _watchedOrders;
    private bool _isOver;
    private float _nextLookAt;
    private int _looks;
    private double _longestLook;

    public SiegeWatchBehavior(Func<UsableMachine, bool> isAbandonedByOrder) => _isAbandonedByOrder = isAbandonedByOrder;

    public override MissionBehaviorType BehaviorType => MissionBehaviorType.Other;

    private bool IsSiegeOn =>
        Mission.MissionTeamAIType == Mission.MissionTeamAITypeEnum.Siege
        && Mission.Mode != MissionMode.Deployment
        && Mission.PlayerTeam is not null;

    public override void OnMissionTick(float dt)
    {
        if (_isOver || !IsSiegeOn || Mission.CurrentTime < _nextLookAt)
        {
            return;
        }

        if (Mission.MissionEnded)
        {
            Finish();
            return;
        }

        _nextLookAt = Mission.CurrentTime + LookPeriod;
        try
        {
            Look();
        }
        catch (Exception failure)
        {
            Write($"stopped after a failure: {failure}");
            Finish();
        }
    }

    public override void OnRemoveBehavior()
    {
        Finish();
        base.OnRemoveBehavior();
    }

    private static void Write(string line) => Debug.Print($"Voice Orders siege: {line}");

    private void Look()
    {
        if (_scout is null)
        {
            _scout = new SiegeScout(Mission, _isAbandonedByOrder);
            Write($"watching {_scout.Description}");
        }

        WatchOrders(Mission.PlayerTeam.PlayerOrderController);
        var before = _stopwatch.Elapsed;
        _stopwatch.Start();
        _watch.Observe(_scout.Look());
        _stopwatch.Stop();
        _looks++;
        _longestLook = Math.Max(_longestLook, (_stopwatch.Elapsed - before).TotalMilliseconds);
    }

    private void Finish()
    {
        if (_isOver)
        {
            return;
        }

        _isOver = true;
        WatchOrders(null);
        if (_looks > 0)
        {
            _watch.Finish(Mission.CurrentTime);
            Write(FormattableString.Invariant(
                $"finished, {_looks} looks, {_stopwatch.Elapsed.TotalMilliseconds / _looks:F3} ms on average, {_longestLook:F3} ms at most"));
        }
    }

    private void WatchOrders(OrderController? orders)
    {
        if (orders == _watchedOrders)
        {
            return;
        }

        if (_watchedOrders is not null)
        {
            _watchedOrders.OnOrderIssued -= OnOrderIssued;
        }

        if (orders is not null)
        {
            orders.OnOrderIssued += OnOrderIssued;
        }

        _watchedOrders = orders;
    }

    private void OnOrderIssued(OrderType orderType, MBReadOnlyList<Formation> formations, OrderController orders, params object[] parameters) =>
        _scout?.NoteOrder(formations);
}

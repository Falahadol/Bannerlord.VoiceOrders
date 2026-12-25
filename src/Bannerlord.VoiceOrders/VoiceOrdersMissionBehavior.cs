using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Execution;
using Bannerlord.VoiceOrders.Core.Journal;
using Bannerlord.VoiceOrders.Core.Plans;
using Bannerlord.VoiceOrders.Core.Speech;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders;

internal sealed class VoiceOrdersMissionBehavior : MissionBehavior
{
    private readonly PushToTalk? _talk;
    private readonly SpeechInterpreter _interpreter;
    private readonly PressedOrders _pressedOrders;
    private readonly OrderJournal _journal;
    private readonly MissionBattlefield _battlefield;
    private readonly PlanExecutor _executor;
    private readonly CancellationTokenSource _missionEnd = new();
    private readonly Queue<SpokenOrder> _spokenOrders = new();
    private OrderController? _watchedOrders;

    public VoiceOrdersMissionBehavior(Mission mission, PushToTalk? talk, SpeechInterpreter interpreter, OrderJournal journal)
    {
        _battlefield = new MissionBattlefield(mission);
        _executor = new PlanExecutor(_battlefield, GameLog.Show);
        _talk = talk;
        _interpreter = interpreter;
        _pressedOrders = new PressedOrders(interpreter);
        _journal = journal;
    }

    public override MissionBehaviorType BehaviorType => MissionBehaviorType.Other;

    public bool CanPlayerGiveOrders =>
        Mission.MissionTeamAIType != Mission.MissionTeamAITypeEnum.NoTeamAI
        && Mission.Mode != MissionMode.Deployment
        && !Mission.MissionEnded
        && !Conversation.IsInProgress
        && Mission.PlayerTeam is { } team
        && (team.IsPlayerGeneral || team.IsPlayerSergeant)
        && Mission.MainAgent is { } player
        && player.IsActive();

    public override void AfterStart()
    {
        if (Mission.MissionTeamAIType != Mission.MissionTeamAITypeEnum.NoTeamAI)
        {
            _ = _interpreter.WarmUpForOrdersAsync();
        }
    }

    public override void OnMissionTick(float dt)
    {
        Listen();
        if (!CanPlayerGiveOrders)
        {
            _executor.CancelAll();
            _battlefield.StandDown();
            _spokenOrders.Clear();
            return;
        }

        WatchOrdersGivenByHand();
        ObeySpokenOrders();
        _executor.Tick(Mission.CurrentTime);
        _battlefield.Tick(Mission.CurrentTime);
        _journal.Write();
    }

    public void Hear(SpeechTiming timing, Func<BattleReport?, CancellationToken, Task<Interpretation<VoicePlan>?>> interpret) =>
        _spokenOrders.Enqueue(new SpokenOrder(timing, interpret(_battlefield.ReportToPlayer(), _missionEnd.Token), _battlefield.FindPointUnderCrosshair(), _battlefield.FindSiegeObjectUnderCrosshair()));

    public override void OnRemoveBehavior()
    {
        _missionEnd.Cancel();
        _missionEnd.Dispose();
        StopWatchingOrders();
        _talk?.Close();
        base.OnRemoveBehavior();
    }

    private void Listen()
    {
        if (_talk is not { } talk)
        {
            return;
        }

        if (talk.Listen(CanPlayerGiveOrders) is { } utterance)
        {
            Hear(SpeechTiming.EndingNow(utterance), (report, cancellation) => _pressedOrders.HearAsync(utterance, report, cancellation));
        }

        if (Mission.Mode == MissionMode.Deployment && talk.IsKeyPressed)
        {
            GameLog.Show("orders are accepted after the deployment");
        }
    }

    private void ObeySpokenOrders()
    {
        while (_spokenOrders.Count > 0 && _spokenOrders.Peek().Interpretation.IsCompleted)
        {
            Obey(_spokenOrders.Dequeue());
        }
    }

    private void Obey(SpokenOrder order)
    {
        if (order.Interpretation.Exception is { } failure)
        {
            GameLog.Show($"unexpected failure: {failure.GetBaseException().Message}");
            return;
        }

        if (order.Interpretation.Result is not { } interpretation)
        {
            return;
        }

        _journal.Heard(interpretation, order.Timing);
        if (interpretation.IsTalk)
        {
            return;
        }

        if (interpretation.Phrase.Length > 0)
        {
            GameLog.Show($"heard \"{interpretation.Phrase}\"");
        }

        if (interpretation.Meaning is not { } plan)
        {
            Refuse(interpretation, interpretation.Problem!);
            return;
        }

        if (plan.Groups.Count == 0)
        {
            Refuse(interpretation, "this is not an order");
            return;
        }

        GameLog.Show(plan.Describe());
        _executor.Start(
            plan,
            order.PointedAt,
            Mission.CurrentTime,
            order.PointedObject,
            reason => _journal.NotDone(interpretation, reason),
            troops => _journal.Given(interpretation, troops));
    }

    private void Refuse(Interpretation<VoicePlan> order, string reason)
    {
        GameLog.Show(reason);
        _journal.NotDone(order, reason);
    }

    private void WatchOrdersGivenByHand()
    {
        var orders = Mission.PlayerTeam.PlayerOrderController;
        if (orders == _watchedOrders)
        {
            return;
        }

        StopWatchingOrders();
        _watchedOrders = orders;
        _watchedOrders.OnOrderIssued += OnOrderIssued;
    }

    private void StopWatchingOrders()
    {
        if (_watchedOrders is not null)
        {
            _watchedOrders.OnOrderIssued -= OnOrderIssued;
            _watchedOrders = null;
        }
    }

    private void OnOrderIssued(OrderType orderType, MBReadOnlyList<Formation> formations, OrderController orders, params object[] parameters)
    {
        if (!_battlefield.IsIssuing)
        {
            var troops = _battlefield.Troops(formations);
            _executor.Cancel(troops);
            _battlefield.Notice(troops, orderType);
        }
    }

    private sealed class SpokenOrder
    {
        public SpokenOrder(SpeechTiming timing, Task<Interpretation<VoicePlan>?> interpretation, GroundPoint? pointedAt, ISiegeObject? pointedObject)
        {
            Timing = timing;
            Interpretation = interpretation;
            PointedAt = pointedAt;
            PointedObject = pointedObject;
        }

        public SpeechTiming Timing { get; }

        public Task<Interpretation<VoicePlan>?> Interpretation { get; }

        public GroundPoint? PointedAt { get; }

        public ISiegeObject? PointedObject { get; }
    }
}

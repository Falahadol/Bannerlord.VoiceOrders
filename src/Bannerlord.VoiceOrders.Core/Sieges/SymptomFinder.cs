using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;

namespace Bannerlord.VoiceOrders.Core.Sieges;

internal sealed class SymptomFinder
{
    private const int MinJammedMen = 5;
    private const int MinCrowd = 10;
    private const float FreeQueueShare = 0.4f;
    private const float NextLadderDistance = 40;
    private const float StandingRadius = 2;

    private readonly Dictionary<string, HashSet<int>> _knownClimbers = new();
    private readonly Dictionary<int, Stand> _stands = new();

    public IReadOnlyList<JamSymptom> Find(SiegeMoment moment)
    {
        var symptoms = moment.Passages.SelectMany(passage => FindAt(passage, moment))
            .Concat(moment.Engines.Select(engine => FindAt(engine, moment)).OfType<JamSymptom>())
            .ToList();
        var jammed = symptoms.SelectMany(symptom => symptom.Troops);
        var occupied = new HashSet<int>(moment.Passages.SelectMany(passage => passage.Troops)
            .Concat(moment.Engines.Where(engine => engine.Crew > 0).SelectMany(engine => engine.Troops))
            .Concat(jammed.Select(troop => troop.Number)));
        symptoms.AddRange(moment.Troops
            .Select(troop => FindIn(troop, HasStoodStill(troop), occupied.Contains(troop.Number), moment.IsOnlyInnerGateLeft))
            .OfType<JamSymptom>());
        return symptoms;
    }

    private static IReadOnlyList<SiegeTroop> Obliged(ICollection<int> numbers, SiegeMoment moment) =>
        moment.Troops.Where(troop => numbers.Contains(troop.Number) && !troop.MayStand).ToList();

    private static JamSymptom? FindAt(SiegeEngine engine, SiegeMoment moment)
    {
        var idle = Obliged(engine.Troops, moment).Where(troop => !troop.IsFighting).ToList();
        if (engine.IsAbandonedByOrder || engine.IsWorkDone || engine.Crew > 0 || idle.Count == 0)
        {
            return null;
        }

        var isRamAtGate = engine.HasArrived && !engine.IsTower;
        if (engine.IsEnemyNear && !isRamAtGate)
        {
            return null;
        }

        var cause = isRamAtGate ? JamCause.RamDoesNotStrike : engine.HasArrived ? JamCause.TowerRampClosed : JamCause.EngineStandsOnTheWay;
        return new JamSymptom(cause, engine.Name, engine.Position, idle, idle.Sum(troop => troop.Men), $"crew 0, enemy near {(engine.IsEnemyNear ? "yes" : "no")}");
    }

    private static JamSymptom? FindIn(SiegeTroop troop, bool isStanding, bool isOccupied, bool isOnlyInnerGateLeft)
    {
        if (troop.IsFighting)
        {
            return null;
        }

        if (isOnlyInnerGateLeft && troop is { Task: TroopTask.Attack, IsSentToLadder: true })
        {
            return Of(JamCause.LadderInsteadOfInnerGate, "outer gate open, inner gate closed, sent to a ladder");
        }

        if (troop is { Task: TroopTask.BreakGate, Gate: { } gate })
        {
            return isStanding
                ? Of(
                    JamCause.GateNotStruck,
                    FormattableString.Invariant($"told to break the gate {gate.Position.DistanceTo(troop.Position):F0} m away, its strength {gate.Strength:F0} does not fall, fighting {troop.MenFighting}, at machines {troop.MenAtMachines}"))
                : null;
        }

        var mustMove = troop.Task == TroopTask.Attack || (troop.Task == TroopTask.Go && !troop.HasArrived);
        return mustMove && isStanding && !isOccupied
            ? Of(JamCause.TroopStands, $"task {troop.Task}, inside {troop.MenInside}, fighting {troop.MenFighting}")
            : null;

        JamSymptom Of(JamCause cause, string signs) => new(cause, troop.Name, troop.Position, [troop], troop.Men, signs);
    }

    private IEnumerable<JamSymptom> FindAt(SiegePassage passage, SiegeMoment moment)
    {
        var hasNewClimber = HasNewClimber(passage);
        var troops = Obliged(passage.Troops, moment);
        if (troops.Count == 0)
        {
            yield break;
        }

        if (passage.IsUp && passage.MenQueued >= MinJammedMen && !hasNewClimber && !passage.IsTopFighting)
        {
            yield return new JamSymptom(
                passage.Climbers.Count > 0 ? JamCause.LadderTopBlocked : JamCause.LadderQueueStands,
                passage.Name,
                passage.Position,
                troops,
                passage.MenQueued + passage.MenAtFoot + passage.Climbers.Count,
                $"queue {passage.MenQueued}, at the foot {passage.MenAtFoot} (fighting {passage.MenAtFootFighting}), on the ladder {passage.Climbers.Count}, on the top {passage.MenAtTop}, nobody new on the ladder");
        }

        if (passage.IsUp && passage.MenQueued >= MinCrowd && FreeNeighbour(passage, moment) is { } free)
        {
            yield return new JamSymptom(
                JamCause.LadderCrowdedNextToFreeOne,
                passage.Name,
                passage.Position,
                troops,
                passage.MenQueued,
                $"queue {passage.MenQueued}, at {free.Name} {free.MenQueued}");
        }

        var idle = troops.Where(troop => !troop.IsFighting).ToList();
        if (passage is { IsUp: false, IsBeingRaised: false, MenWaitingBelow: >= MinJammedMen } && !moment.IsWayInsideOpen && idle.Count > 0)
        {
            yield return new JamSymptom(
                JamCause.LadderLiesOnGround,
                passage.Name,
                passage.Position,
                idle,
                passage.MenWaitingBelow,
                $"below {passage.MenWaitingBelow}, nobody raises it, no other way inside");
        }
    }

    private static SiegePassage? FreeNeighbour(SiegePassage crowded, SiegeMoment moment) =>
        moment.Passages.FirstOrDefault(other =>
            other != crowded
            && other.IsUp
            && other.MenQueued < crowded.MenQueued * FreeQueueShare
            && other.Position.DistanceTo(crowded.Position) <= NextLadderDistance);

    private bool HasNewClimber(SiegePassage passage)
    {
        if (!_knownClimbers.TryGetValue(passage.Name, out var known))
        {
            known = new HashSet<int>();
            _knownClimbers.Add(passage.Name, known);
        }

        var before = known.Count;
        known.UnionWith(passage.Climbers);
        return known.Count > before;
    }

    private bool HasStoodStill(SiegeTroop troop)
    {
        if (_stands.TryGetValue(troop.Number, out var stand)
            && stand.Task == troop.Task
            && stand.MenInside >= troop.MenInside
            && !(troop.Gate?.Strength < stand.GateStrength)
            && stand.Position.DistanceTo(troop.Position) <= StandingRadius)
        {
            return true;
        }

        _stands[troop.Number] = new Stand(troop);
        return false;
    }

    private sealed class Stand
    {
        public Stand(SiegeTroop troop)
        {
            Task = troop.Task;
            MenInside = troop.MenInside;
            Position = troop.Position;
            GateStrength = troop.Gate?.Strength;
        }

        public TroopTask Task { get; }

        public int MenInside { get; }

        public FieldVector Position { get; }

        public float? GateStrength { get; }
    }
}

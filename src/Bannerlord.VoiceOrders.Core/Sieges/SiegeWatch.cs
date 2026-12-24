using System;
using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Sieges;

public sealed class SiegeWatch
{
    private const float NoticedAfter = 5;
    private const float StandingTroopNoticedAfter = 10;

    private readonly Action<string> _write;
    private readonly SymptomFinder _finder = new();
    private readonly Dictionary<(string, JamCause), Jam> _jams = new();

    public SiegeWatch(Action<string> write) => _write = write;

    public void Observe(SiegeMoment moment)
    {
        var symptoms = _finder.Find(moment).ToDictionary(symptom => symptom.Key);
        foreach (var gone in _jams.Keys.Where(key => !symptoms.ContainsKey(key)).ToList())
        {
            Close(gone, moment.Time, ReasonOfEnd(_jams[gone], moment));
        }

        foreach (var symptom in symptoms.Values)
        {
            if (!_jams.TryGetValue(symptom.Key, out var jam))
            {
                jam = new Jam(moment.Time);
                _jams.Add(symptom.Key, jam);
            }

            Follow(jam, symptom, moment.Time);
        }
    }

    public void Finish(float now)
    {
        foreach (var key in _jams.Keys.ToList())
        {
            Close(key, now, "the battle is over");
        }
    }

    private static float PatienceFor(JamCause cause) => cause == JamCause.TroopStands ? StandingTroopNoticedAfter : NoticedAfter;

    private static string Describe(SiegeTroop troop) => troop.IsLedByAi ? $"{troop.Name} led by AI" : troop.Name;

    private static string ReasonOfEnd(Jam jam, SiegeMoment moment)
    {
        if (jam.Noticed is not { } symptom)
        {
            return "";
        }

        var troops = moment.Troops.Where(troop => symptom.Troops.Any(jammed => jammed.Number == troop.Number)).ToList();
        if (troops.Count == 0)
        {
            return "nobody is left";
        }

        if (troops.Any(troop => troop.OrderedAt > jam.Since))
        {
            return "after an order";
        }

        if (!Places(moment).Contains(symptom.Place))
        {
            return $"{symptom.Place} is gone";
        }

        var passage = moment.Passages.FirstOrDefault(place => place.Name == symptom.Place);
        if (passage is { IsUp: false } && symptom.Cause != JamCause.LadderLiesOnGround)
        {
            return $"{symptom.Place} has fallen";
        }

        return passage is { IsTopFighting: true } || troops.Any(troop => troop.IsFighting) ? "a fight started" : "by itself";
    }

    private static IEnumerable<string> Places(SiegeMoment moment) =>
        moment.Passages.Select(passage => passage.Name)
            .Concat(moment.Engines.Select(engine => engine.Name))
            .Concat(moment.Troops.Select(troop => troop.Name));

    private void Follow(Jam jam, JamSymptom symptom, float now)
    {
        if (jam.Noticed is not null)
        {
            return;
        }

        jam.Since = Math.Max(jam.Since, symptom.LastOrderedAt);
        if (now - jam.Since >= PatienceFor(symptom.Cause))
        {
            jam.Noticed = symptom;
            _write(FormattableString.Invariant(
                $"{now:F1} JAM {symptom.Cause} | {symptom.Place} ({symptom.Position.X:F0}, {symptom.Position.Y:F0}) | {symptom.Men} men | {string.Join(", ", symptom.Troops.Select(Describe))} | since {jam.Since:F1} s | {symptom.Signs}"));
        }
    }

    private void Close((string, JamCause) key, float now, string reason)
    {
        var jam = _jams[key];
        _jams.Remove(key);
        if (jam.Noticed is { } symptom)
        {
            _write(FormattableString.Invariant($"{now:F1} END {symptom.Cause} | {symptom.Place} | lasted {now - jam.Since:F0} s | {reason}"));
        }
    }

    private sealed class Jam
    {
        public Jam(float since) => Since = since;

        public float Since { get; set; }

        public JamSymptom? Noticed { get; set; }
    }
}

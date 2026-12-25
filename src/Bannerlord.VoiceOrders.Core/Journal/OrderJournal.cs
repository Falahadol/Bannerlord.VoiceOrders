using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Plans;
using Bannerlord.VoiceOrders.Core.Speech;

namespace Bannerlord.VoiceOrders.Core.Journal;

public sealed class OrderJournal
{
    private readonly Action<string> _writeNotDone;
    private readonly Action<string> _writeEvery;
    private readonly Func<DateTime> _now;
    private readonly List<Entry> _entries = new();

    public OrderJournal(Action<string> writeNotDone, Action<string> writeEvery, Func<DateTime> now)
    {
        _writeNotDone = writeNotDone;
        _writeEvery = writeEvery;
        _now = now;
    }

    public void Heard(Interpretation<VoicePlan> order, SpeechTiming timing) => EntryOf(order).Heard = JournalLine.Durations(timing, order.WhisperTime, order.QwenTime);

    public void Given(Interpretation<VoicePlan> order, string troops) => EntryOf(order).Given.Add(troops);

    public void NotDone(Interpretation<VoicePlan> order, string reason) => EntryOf(order).Reasons.Add(reason);

    public void Write()
    {
        foreach (var entry in _entries)
        {
            if (entry.Reasons.Count > 0 && entry.Order is { Phrase.Length: > 0, IsUnfinished: false })
            {
                _writeNotDone(DescribeNotDone(entry));
            }

            _writeEvery(entry.Heard is { } durations ? Describe(entry, durations) : DescribeLater(entry));
        }

        _entries.Clear();
    }

    private static string Understood(Interpretation<VoicePlan> order) =>
        order switch
        {
            { QwenTime: not null } => "Qwen",
            { Meaning: null, IsUnfinished: false } => "-",
            _ => "dictionary"
        };

    private static string Heard(Entry entry) => $"heard: {(entry.Order.Phrase.Length > 0 ? entry.Order.Phrase : "-")}";

    private static string Plan(Entry entry) => $"plan: {(entry.Order.Meaning is { Groups.Count: > 0 } plan ? plan.Describe() : "none")}";

    private static string NotDone(Entry entry) => $"not done: {string.Join("; ", entry.Reasons.Distinct().DefaultIfEmpty("-"))}";

    private static string[] Corrections(Entry entry) =>
        [.. RestoredOrders(entry.Order.RestoredOrders), .. entry.Order.Replacements.Select(replacement => $"no machine named: {replacement}"), .. TroopChoices(entry)];

    private static string[] RestoredOrders(Interpretation<VoicePlan>? restored) =>
        restored is null
            ? []
            : [$"asked for the order: {restored.Phrase} -> {(restored.Meaning is { } plan ? plan.Groups.Count > 0 ? plan.Describe() : "none" : restored.Problem)}, {JournalLine.Seconds(restored.QwenTime)}"];

    private static string[] TroopChoices(Entry entry) =>
        entry.Order.TroopChoices
            .Select(choice => $"which troop: {choice.Phrase} -> {(choice.Meaning is { } chosen ? string.Join(", ", chosen) : choice.Problem)}, {JournalLine.Seconds(choice.QwenTime)}")
            .ToArray();

    private string DescribeNotDone(Entry entry) =>
        JournalLine.Of(_now(), [Heard(entry), $"Qwen: {entry.Order.ModelAnswer ?? "-"}", .. Corrections(entry), Plan(entry), NotDone(entry)]);

    private string Describe(Entry entry, string durations) =>
        JournalLine.Of(
            _now(),
            [
                "order",
                Heard(entry),
                $"understood by: {Understood(entry.Order)}",
                .. Corrections(entry),
                Plan(entry),
                $"given to: {string.Join("; ", entry.Given.DefaultIfEmpty("-"))}",
                NotDone(entry),
                durations
            ]);

    private string DescribeLater(Entry entry) => JournalLine.Of(_now(), "later", Heard(entry), NotDone(entry));

    private Entry EntryOf(Interpretation<VoicePlan> order)
    {
        var entry = _entries.Find(known => known.Order == order);
        if (entry is null)
        {
            entry = new Entry(order);
            _entries.Add(entry);
        }

        return entry;
    }

    private sealed class Entry
    {
        public Entry(Interpretation<VoicePlan> order) => Order = order;

        public Interpretation<VoicePlan> Order { get; }

        public string? Heard { get; set; }

        public List<string> Given { get; } = new();

        public List<string> Reasons { get; } = new();
    }
}

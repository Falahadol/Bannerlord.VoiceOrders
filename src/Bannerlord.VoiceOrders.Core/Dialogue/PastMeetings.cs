using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Speech;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class PastMeetings
{
    private const int MaxLastLines = 4;
    private const int MaxFoundLines = 3;
    private const int MaxLineLength = 150;
    private const int MaxEventLength = 500;

    private readonly double _today;
    private readonly Meeting? _last;
    private readonly Meeting? _lastEvent;
    private readonly IReadOnlyList<TalkLine> _lastLines;
    private readonly IReadOnlyList<Memory> _earlier;

    public PastMeetings(IEnumerable<Meeting> meetings, double today)
    {
        _today = today;
        var ordered = meetings.OrderBy(meeting => meeting.Day).ToList();
        _last = ordered.LastOrDefault(meeting => !IsEvent(meeting));
        _lastEvent = ordered.LastOrDefault() is { } latest && IsEvent(latest) ? latest : null;
        _lastLines = _last?.Lines.Skip(_last.Lines.Count - MaxLastLines).ToList() ?? new List<TalkLine>();
        _earlier = ordered
            .SelectMany(meeting => meeting.Lines.Select(line => new Memory(meeting, line)))
            .Reverse()
            .GroupBy(memory => memory.Line.Text)
            .Select(same => same.First())
            .Where(memory => _lastLines.Concat(_lastEvent?.Lines ?? Array.Empty<TalkLine>()).All(line => line.Text != memory.Line.Text))
            .Reverse()
            .ToList();
    }

    public string DescribeLast() => string.Join("\n", DescribeLastTalk().Concat(DescribeLastEvent()));

    public string DescribeFound(string phrase)
    {
        var found = Find(SpokenWords.In(phrase)).ToList();
        return found.Count == 0
            ? ""
            : string.Join("\n", found.Select(memory => $"- {NameDay(memory.Meeting)}. {memory.Line.Describe(MaxLineLength)}").Prepend("Из прежних бесед с игроком:"));
    }

    private static bool IsEvent(Meeting meeting) => meeting.Lines.Count > 0 && meeting.Lines.All(line => line.Speaker == TalkSpeaker.Outcome);

    private IEnumerable<string> DescribeLastTalk() => _last is null
        ? Enumerable.Empty<string>()
        : _lastLines.Select(line => line.Describe(MaxLineLength)).Prepend($"Прошлая встреча с игроком, {NameDay(_last)}:");

    private IEnumerable<string> DescribeLastEvent() => _lastEvent is null
        ? Enumerable.Empty<string>()
        : _lastEvent.Lines.Select(line => PlainText.Shorten(line.Text, MaxEventLength)).Prepend($"Последнее, что было между вами, {NameDay(_lastEvent)}:");

    private IEnumerable<Memory> Find(IReadOnlyCollection<string> words)
    {
        var scores = new Dictionary<Memory, double>();
        foreach (var word in words)
        {
            var matching = _earlier.Where(memory => memory.Words.Any(remembered => SpokenWords.AreSame(remembered, word))).ToList();
            var rarity = Math.Log((_earlier.Count + 1.0) / Math.Max(matching.Count, 1));
            foreach (var memory in matching)
            {
                scores[memory] = (scores.TryGetValue(memory, out var score) ? score : 0) + rarity;
            }
        }

        var best = new HashSet<Memory>(scores.OrderByDescending(scored => scored.Value).Take(MaxFoundLines).Select(scored => scored.Key));
        return _earlier.Where(best.Contains);
    }

    private string NameDay(Meeting meeting) => PastDay.Name((int)(_today - meeting.Day));

    private sealed class Memory
    {
        public Memory(Meeting meeting, TalkLine line)
        {
            Meeting = meeting;
            Line = line;
            Words = SpokenWords.In(line.Text);
        }

        public Meeting Meeting { get; }

        public TalkLine Line { get; }

        public IReadOnlyCollection<string> Words { get; }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Plans;
using Bannerlord.VoiceOrders.Core.Speech;

namespace Bannerlord.VoiceOrders.Core.Journal;

public sealed class OrderJournal
{
    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.CultureInvariant);

    private readonly Action<string> _write;
    private readonly Func<DateTime> _now;
    private readonly List<(Interpretation<VoicePlan> Order, string Reason)> _failures = new();

    public OrderJournal(Action<string> write, Func<DateTime> now)
    {
        _write = write;
        _now = now;
    }

    public void NotDone(Interpretation<VoicePlan> order, string reason)
    {
        if (order.Phrase.Length > 0 && !order.IsUnfinished)
        {
            _failures.Add((order, reason));
        }
    }

    public void Write()
    {
        foreach (var failures in _failures.GroupBy(failure => failure.Order, failure => failure.Reason))
        {
            _write(Describe(failures.Key, failures.Distinct()));
        }

        _failures.Clear();
    }

    private string Describe(Interpretation<VoicePlan> order, IEnumerable<string> reasons)
    {
        var fields = new[]
        {
            _now().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            $"heard: {order.Phrase}",
            $"Qwen: {order.ModelAnswer ?? "-"}",
            $"plan: {(order.Meaning is { Groups.Count: > 0 } plan ? plan.Describe() : "none")}",
            $"not done: {string.Join("; ", reasons)}"
        };
        return string.Join("\t", fields.Select(field => Whitespace.Replace(field, " ").Trim()));
    }
}

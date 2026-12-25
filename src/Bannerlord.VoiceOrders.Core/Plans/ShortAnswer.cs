using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Bannerlord.VoiceOrders.Core.Plans;

internal static class ShortAnswer
{
    public static JObject Expand(JArray answer)
    {
        var groups = answer.Select(ExpandGroup).ToList();
        var ordered = groups.Where(group => group["steps"]!.HasValues).ToList();
        return new JObject
        {
            ["awaitsOrder"] = groups.Count > 0 && ordered.Count == 0,
            ["groups"] = new JArray(ordered)
        };
    }

    private static JObject ExpandGroup(JToken group) => new()
    {
        ["to"] = group.Field("to"),
        ["formations"] = group.Field("who"),
        ["except"] = group.OptionalField("except"),
        ["steps"] = new JArray(group.Field("do") is JArray steps ? steps.Select(ExpandStep) : throw Unusable(group, "has no list of orders"))
    };

    private static JObject ExpandStep(JToken step)
    {
        var order = step.Field("do");
        var expanded = new JObject
        {
            ["order"] = order,
            ["waitFor"] = ExpandWait(step.OptionalField("wait")),
            ["target"] = ExpandTarget(step.OptionalField("at")),
            ["against"] = step.OptionalField("from"),
            ["object"] = ExpandObject(step),
            ["distance"] = step.OptionalField("m")
        };
        if (order.ToString() is nameof(OrderKind.MoveTo) or nameof(OrderKind.Protect))
        {
            expanded["approach"] = step.OptionalField("side");
        }

        return expanded;
    }

    private static JObject? ExpandTarget(JToken? target)
    {
        if (target is null)
        {
            return null;
        }

        if (target.ToString() == nameof(TargetSide.Player))
        {
            return new JObject { ["side"] = nameof(TargetSide.Player), ["formation"] = nameof(FormationKind.All) };
        }

        var words = target.ToString().Split(' ');
        return words.Length == 2
            ? new JObject { ["side"] = words[0], ["formation"] = words[1] }
            : throw Unusable(target, "is not a side and a formation");
    }

    private static JObject? ExpandObject(JToken step) =>
        step.OptionalField("obj") is { } kind
            ? new JObject { ["kind"] = kind, ["side"] = step.OptionalField("side"), ["every"] = step.OptionalField("every") ?? false }
            : null;

    private static JObject? ExpandWait(JToken? wait)
    {
        if (wait is null)
        {
            return null;
        }

        if (wait.OptionalField(nameof(WaitEvent.Elapsed)) is { } seconds)
        {
            return new JObject { ["event"] = nameof(WaitEvent.Elapsed), ["seconds"] = seconds };
        }

        if (wait.OptionalField(nameof(WaitEvent.EnemyWithin)) is { } meters)
        {
            return new JObject { ["event"] = nameof(WaitEvent.EnemyWithin), ["meters"] = meters, ["formation"] = wait.OptionalField("of") };
        }

        if (wait.OptionalField(nameof(WaitEvent.PlayerStopped)) is not null)
        {
            return new JObject { ["event"] = nameof(WaitEvent.PlayerStopped) };
        }

        var awaited = new[] { nameof(WaitEvent.Arrived), nameof(WaitEvent.Engaged), nameof(WaitEvent.Attacked), nameof(WaitEvent.NoArrows) }.FirstOrDefault(name => wait.OptionalField(name) is not null)
            ?? throw Unusable(wait, "is nothing to wait for");
        return new JObject { ["event"] = awaited, ["formation"] = wait.Field(awaited), ["by"] = wait.OptionalField("by") };
    }

    private static JToken Field(this JToken record, string name) => record.OptionalField(name) ?? throw Unusable(record, $"has no '{name}'");

    private static JToken? OptionalField(this JToken record, string name)
    {
        var fields = record as JObject ?? throw Unusable(record, "is not a record");
        return fields[name] is { Type: not JTokenType.Null } value ? value : null;
    }

    private static JsonSerializationException Unusable(JToken part, string reason) => new($"'{part.ToString(Formatting.None)}' {reason}.");
}

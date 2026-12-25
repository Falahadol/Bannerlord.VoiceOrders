using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal sealed class TroopQuestion
{
    private readonly FormationKind _kind;
    private readonly BattleReport _report;
    private readonly IReadOnlyList<FormationKind> _choices;

    private TroopQuestion(string to, FormationKind kind, BattleReport report, IReadOnlyList<FormationKind> choices)
    {
        To = to;
        _kind = kind;
        _report = report;
        _choices = choices;
    }

    public string To { get; }

    public static TroopQuestion? About(GroupPlan group, BattleReport? report)
    {
        if (report is null || group is not { To: { } to, Formations: { Count: 1 } formations, Except.Count: 0, NamesNobody: false })
        {
            return null;
        }

        var kind = formations[0];
        var troops = report.OnlyOf(kind);
        var choices = FormationKindTraits.Groups.Where(choice => troops.Troops.Any(troop => troop.Number == choice.GroupNumber())).ToList();
        return choices.Count > 1 && HasMoreThanName(to) ? new TroopQuestion(to, kind, troops, choices) : null;
    }

    public string Describe() => BattleReportText.Before($"{To}.", _report);

    public JObject Schema() => new()
    {
        ["type"] = "array",
        ["minItems"] = 1,
        ["maxItems"] = 1,
        ["items"] = new JObject
        {
            ["type"] = "object",
            ["properties"] = new JObject
            {
                ["to"] = new JObject { ["const"] = To },
                ["who"] = new JObject
                {
                    ["type"] = "array",
                    ["minItems"] = 1,
                    ["maxItems"] = 1,
                    ["items"] = new JObject { ["enum"] = new JArray(_choices.Append(_kind).Select(choice => choice.ToString())) }
                },
                ["do"] = new JObject { ["type"] = "array", ["maxItems"] = 0 }
            },
            ["required"] = new JArray("to", "who", "do"),
            ["additionalProperties"] = false
        }
    };

    public IReadOnlyList<FormationKind> Read(string answer)
    {
        var named = JToken.Parse(answer).SelectToken("[0].who[0]")?.ToString();
        var chosen = _choices.Append(_kind).Where(choice => choice.ToString() == named).ToList();
        return chosen.Count > 0 ? chosen : throw new JsonSerializationException($"'{answer}' names none of the {_choices.Count} troops.");
    }

    private static bool HasMoreThanName(string to) => SpokenText.Normalize(to).Length > 0 && !LostNumbers.IsNameAlone(to);
}

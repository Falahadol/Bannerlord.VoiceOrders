using System.Collections.Generic;
using System.Runtime.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Bannerlord.VoiceOrders.Core.Plans;

public sealed class VoicePlan
{
    private static readonly JsonSerializerSettings SerializerSettings = new()
    {
        Converters = { new StringEnumConverter { AllowIntegerValues = false } }
    };

    [JsonProperty("groups", Required = Required.Always)]
    public IReadOnlyList<GroupPlan> Groups { get; private set; } = [];

    public static VoicePlan Parse(string json) =>
        JsonConvert.DeserializeObject<VoicePlan>(json, SerializerSettings)
        ?? throw new JsonSerializationException("The plan is empty.");

    internal static VoicePlan Of(IReadOnlyList<FormationKind> formations, OrderKind order, string said) =>
        new() { Groups = [GroupPlan.Of(formations, PlanStep.Of(order, said))] };
}

public sealed class GroupPlan
{
    [JsonProperty("to")]
    public string? To { get; private set; }

    [JsonIgnore]
    public bool NamesNobody { get; private set; }

    [JsonIgnore]
    public bool IsKindImplied { get; private set; }

    [JsonProperty("formations", Required = Required.Always)]
    public IReadOnlyList<FormationKind> Formations { get; private set; } = [];

    [JsonProperty("except", NullValueHandling = NullValueHandling.Ignore)]
    public IReadOnlyList<FormationKind> Except { get; private set; } = [];

    [JsonProperty("steps", Required = Required.Always)]
    public IReadOnlyList<PlanStep> Steps { get; private set; } = [];

    internal static GroupPlan Of(IReadOnlyList<FormationKind> formations, PlanStep step) => new() { Formations = formations, Steps = [step] };

    internal void Name(IReadOnlyList<FormationKind> formations) => Formations = formations;

    internal void NameByNumbers(IReadOnlyList<FormationKind> formations)
    {
        Formations = formations;
        IsKindImplied = true;
    }

    internal void NameEveryoneExcept(IReadOnlyList<FormationKind> excepted)
    {
        Formations = [FormationKind.All];
        Except = excepted;
    }

    internal void NameNobody()
    {
        NamesNobody = true;
        Except = [];
    }

    [OnDeserialized]
    private void ReadSpokenRetreat(StreamingContext context) => SpokenRetreat.ReadAsFallBack(Steps);
}

public sealed class PlanStep
{
    [JsonProperty("said")]
    public string Said { get; private set; } = "";

    [JsonProperty("order", Required = Required.Always)]
    public OrderKind Order { get; private set; }

    [JsonProperty("target")]
    public PlanTarget? Target { get; private set; }

    [JsonProperty("approach")]
    public Approach? Approach { get; private set; }

    [JsonProperty("distance")]
    [JsonConverter(typeof(StepDistanceConverter))]
    public StepDistance? Distance { get; private set; }

    [JsonProperty("waitFor")]
    public WaitCondition? WaitFor { get; private set; }

    [JsonIgnore]
    public bool IsMovement => Order is OrderKind.Move or OrderKind.MoveTo;

    internal static PlanStep Of(OrderKind order, string said) => new() { Order = order, Said = said };

    internal void FallBackInstead() => Order = OrderKind.FallBack;
}

public sealed class PlanTarget
{
    [JsonProperty("side", Required = Required.Always)]
    public TargetSide Side { get; private set; }

    [JsonProperty("formation", Required = Required.Always)]
    public FormationKind Formation { get; private set; }
}

public sealed class WaitCondition
{
    [JsonProperty("event", Required = Required.Always)]
    public WaitEvent Event { get; private set; }

    [JsonProperty("formation")]
    public FormationKind? Formation { get; private set; }

    [JsonProperty("meters")]
    public float? Meters { get; private set; }

    [JsonProperty("seconds")]
    public float? Seconds { get; private set; }
}

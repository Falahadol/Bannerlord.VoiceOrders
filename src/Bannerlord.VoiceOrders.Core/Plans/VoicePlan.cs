using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;

namespace Bannerlord.VoiceOrders.Core.Plans;

public sealed class VoicePlan
{
    private static readonly JsonSerializerSettings SerializerSettings = new()
    {
        Converters = { new StringEnumConverter { AllowIntegerValues = false } }
    };

    [JsonProperty("groups", Required = Required.Always)]
    public IReadOnlyList<GroupPlan> Groups { get; private set; } = [];

    [JsonProperty("awaitsOrder")]
    public bool AwaitsOrder { get; private set; }

    public static VoicePlan Parse(string json, string phrase = "")
    {
        var plan = Read(JToken.Parse(json)) ?? throw new JsonSerializationException("The plan is empty.");
        SpokenRetreat.ReadAsFallBack(plan.Groups, phrase);
        return plan;
    }

    private static VoicePlan? Read(JToken answer) =>
        (answer is JArray shortAnswer ? ShortAnswer.Expand(shortAnswer) : answer).ToObject<VoicePlan>(JsonSerializer.Create(SerializerSettings));

    internal static VoicePlan Of(IReadOnlyList<FormationKind> formations, OrderKind order, string said) =>
        Of(GroupPlan.Of(formations, PlanStep.Of(order, said)));

    internal static VoicePlan Of(GroupPlan group) => new() { Groups = [group] };

    internal static VoicePlan Of(IReadOnlyList<GroupPlan> groups) => new() { Groups = groups };
}

public sealed class GroupPlan
{
    [JsonProperty("to")]
    public string? To { get; private set; }

    [JsonIgnore]
    public bool NamesNobody { get; private set; }

    [JsonIgnore]
    public bool IsKindImplied { get; private set; }

    [JsonIgnore]
    public bool IsForEveryone => CrewOf is null && (Formations.Count == 0 || Formations.Contains(FormationKind.All));

    [JsonProperty("formations", NullValueHandling = NullValueHandling.Ignore)]
    public IReadOnlyList<FormationKind> Formations { get; private set; } = [];

    [JsonProperty("except", NullValueHandling = NullValueHandling.Ignore)]
    public IReadOnlyList<FormationKind> Except { get; private set; } = [];

    [JsonProperty("part")]
    public Half? Part { get; private set; }

    [JsonProperty("crewOf")]
    public PlanObject? CrewOf { get; private set; }

    [JsonProperty("steps", Required = Required.Always)]
    public IReadOnlyList<PlanStep> Steps { get; private set; } = [];

    internal static GroupPlan Of(IReadOnlyList<FormationKind> formations, params PlanStep[] steps) => new() { Formations = formations, Steps = steps };

    internal static GroupPlan OfHalf(IReadOnlyList<FormationKind> formations, Half part, params PlanStep[] steps)
    {
        var plan = Of(formations, steps);
        plan.Part = part;
        return plan;
    }

    internal static GroupPlan OfCrew(PlanObject siegeObject, PlanStep step)
    {
        var plan = Of([FormationKind.All], step);
        plan.CrewOf = siegeObject;
        return plan;
    }

    internal static GroupPlan OfEveryoneExcept(IReadOnlyList<FormationKind> excepted, params PlanStep[] steps)
    {
        var plan = Of([], steps);
        plan.NameEveryoneExcept(excepted);
        return plan;
    }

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

    internal void Follow(IReadOnlyList<PlanStep> steps) => Steps = steps;

    internal void NameHalf(Half part) => Part = part;

    internal void NameNobody()
    {
        NamesNobody = true;
        Except = [];
    }
}

public sealed class PlanStep
{
    [JsonProperty("said")]
    public string Said { get; private set; } = "";

    [JsonProperty("order", Required = Required.Always)]
    public OrderKind Order { get; private set; }

    [JsonProperty("target")]
    public PlanTarget? Target { get; private set; }

    [JsonProperty("against")]
    public FormationKind? Against { get; private set; }

    [JsonProperty("object")]
    public PlanObject? Object { get; private set; }

    [JsonProperty("approach")]
    public Approach? Approach { get; private set; }

    [JsonProperty("distance")]
    [JsonConverter(typeof(StepDistanceConverter))]
    public StepDistance? Distance { get; private set; }

    [JsonProperty("waitFor")]
    public WaitCondition? WaitFor { get; private set; }

    [JsonIgnore]
    public bool IsMovement => Order is OrderKind.Move or OrderKind.MoveTo || (Order is OrderKind.Advance or OrderKind.FallBack && Distance is { NeedsMissiles: false });

    internal static PlanStep Of(OrderKind order, string said, PlanObject? siegeObject = null) => new() { Order = order, Said = said, Object = siegeObject };

    internal static PlanStep Around(FormationKind enemy, Approach side) => new() { Order = OrderKind.MoveTo, Target = PlanTarget.OfEnemy(enemy), Approach = side };

    internal static PlanStep ChargeAt(FormationKind enemy) => new() { Order = OrderKind.Charge, Target = enemy == FormationKind.All ? null : PlanTarget.OfEnemy(enemy) };

    internal void FallBackInstead() => Order = OrderKind.FallBack;

    internal void ShootInstead(OrderKind manner) => Order = manner;

    internal void FollowMeInstead()
    {
        Order = OrderKind.FollowMe;
        Target = null;
        Approach = null;
        Distance = null;
    }

    internal void StandInstead()
    {
        Order = OrderKind.StandYourGround;
        Target = null;
    }

    internal void TakeAimInstead(PlanTarget? target)
    {
        Order = OrderKind.TakeAim;
        Target = target;
    }

    internal void FireAtWillInstead()
    {
        Order = OrderKind.FireAtWill;
        Target = null;
        Object = null;
    }

    internal void GuardInstead(PlanObject siegeObject)
    {
        Order = OrderKind.Guard;
        Target = null;
        Object = siegeObject;
    }

    internal void DestroyInstead() => Order = OrderKind.Destroy;

    internal void GoAgainst(FormationKind enemy) => Target = PlanTarget.OfEnemy(enemy);

    internal void WaitForArrivalOf(FormationKind formation) => WaitFor = WaitCondition.ArrivalOf(formation);

    internal void WaitForThe(WaitCondition condition) => WaitFor = condition;

    internal void WaitForPlayerToStop() => WaitFor = WaitCondition.PlayerStop;

    internal void ForgetTarget() => Target = null;

    internal void ForgetDistance() => Distance = null;
}

public sealed class PlanTarget
{
    [JsonProperty("side", Required = Required.Always)]
    public TargetSide Side { get; private set; }

    [JsonProperty("formation", Required = Required.Always)]
    public FormationKind Formation { get; private set; }

    internal static PlanTarget OfEnemy(FormationKind formation) => new() { Side = TargetSide.Enemy, Formation = formation };
}

public sealed class PlanObject
{
    [JsonProperty("kind", Required = Required.Always)]
    public SiegeObjectKind Kind { get; private set; }

    [JsonProperty("side")]
    public Flank? Side { get; private set; }

    [JsonProperty("every")]
    public bool Every { get; private set; }

    internal static PlanObject Of(SiegeObjectKind kind, Flank? side, bool every) => new() { Kind = kind, Side = side, Every = every };

    internal void ForgetSide() => Side = null;
}

public sealed class WaitCondition
{
    [JsonProperty("event", Required = Required.Always)]
    public WaitEvent Event { get; private set; }

    [JsonProperty("formation")]
    public FormationKind? Formation { get; private set; }

    [JsonProperty("by")]
    public FormationKind? By { get; private set; }

    [JsonProperty("meters")]
    public float? Meters { get; private set; }

    [JsonProperty("seconds")]
    public float? Seconds { get; private set; }

    internal static WaitCondition PlayerStop => new() { Event = WaitEvent.PlayerStopped };

    internal static WaitCondition ArrivalOf(FormationKind formation) => new() { Event = WaitEvent.Arrived, Formation = formation };
}

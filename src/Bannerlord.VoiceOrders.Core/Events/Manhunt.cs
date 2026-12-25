using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Bannerlord.VoiceOrders.Core.Events;

[JsonObject(MemberSerialization.OptIn)]
public sealed class Manhunt
{
    [JsonConstructor]
    public Manhunt(string customer, string target, int price, double startedOn)
    {
        Customer = customer;
        Target = target;
        Price = price;
        StartedOn = startedOn;
        StateSince = startedOn;
    }

    [JsonProperty("customer")]
    public string Customer { get; }

    [JsonProperty("target")]
    public string Target { get; }

    [JsonProperty("price")]
    public int Price { get; }

    [JsonProperty("startedOn")]
    public double StartedOn { get; }

    [JsonProperty("state")]
    [JsonConverter(typeof(StringEnumConverter))]
    public ManhuntState State { get; internal set; }

    [JsonProperty("stateSince")]
    public double StateSince { get; internal set; }

    [JsonProperty("captain")]
    public string? Captain { get; internal set; }

    [JsonProperty("isTargetWarned")]
    public bool IsTargetWarned { get; internal set; }

    [JsonProperty("nightsHeld")]
    public int NightsHeld { get; internal set; }

    public bool IsByPlayer => Customer == PlayerHunt.Player;

    public int Advance => Price / 2;

    public int Rest => Price - Advance;

    public int BuyOffPrice => Price * 6 / 5;
}

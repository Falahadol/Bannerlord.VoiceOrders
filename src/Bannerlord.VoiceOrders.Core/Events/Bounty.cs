using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Bannerlord.VoiceOrders.Core.Events;

[JsonObject(MemberSerialization.OptIn)]
public sealed class Bounty
{
    [JsonConstructor]
    public Bounty(string customer, int price, double startedOn)
    {
        Customer = customer;
        Price = price;
        StartedOn = startedOn;
    }

    [JsonProperty("customer")]
    public string Customer { get; }

    [JsonProperty("price")]
    public int Price { get; }

    [JsonProperty("startedOn")]
    public double StartedOn { get; }

    [JsonProperty("state")]
    [JsonConverter(typeof(StringEnumConverter))]
    public BountyState State { get; internal set; }

    [JsonProperty("stateSince")]
    public double StateSince { get; internal set; }

    [JsonProperty("captain")]
    public string? Captain { get; internal set; }

    [JsonProperty("squads")]
    public int Squads { get; internal set; }

    [JsonProperty("nextSquadOn")]
    public double NextSquadOn { get; internal set; }

    [JsonProperty("isRumourHeard")]
    public bool IsRumourHeard { get; internal set; }

    [JsonProperty("isCustomerKnown")]
    public bool IsCustomerKnown { get; internal set; }

    [JsonProperty("rider")]
    public string? Rider { get; internal set; }

    [JsonProperty("nextRiderOn")]
    public double NextRiderOn { get; internal set; }

    [JsonProperty("isHunterPersuadable")]
    public bool IsHunterPersuadable { get; internal set; }

    [JsonProperty("isApologyHeard")]
    public bool IsApologyHeard { get; internal set; }

    [JsonProperty("friend")]
    public string? Friend { get; internal set; }

    public int BuyOffPrice => Price * 6 / 5;
}

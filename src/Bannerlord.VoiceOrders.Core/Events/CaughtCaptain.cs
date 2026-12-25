using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Events;

[JsonObject(MemberSerialization.OptIn)]
public sealed class CaughtCaptain
{
    [JsonConstructor]
    public CaughtCaptain(string person, string customer, string target, int price)
    {
        Person = person;
        Customer = customer;
        Target = target;
        Price = price;
    }

    [JsonProperty("person")]
    public string Person { get; }

    [JsonProperty("customer")]
    public string Customer { get; }

    [JsonProperty("target")]
    public string Target { get; }

    [JsonProperty("price")]
    public int Price { get; }

    [JsonProperty("isBound")]
    public bool IsBound { get; internal set; }

    public bool IsSentAfterPlayer => Target == PlayerHunt.Player;
}

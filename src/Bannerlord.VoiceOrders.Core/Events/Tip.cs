using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Events;

[JsonObject(MemberSerialization.OptIn)]
public sealed class Tip
{
    [JsonConstructor]
    public Tip(string customer, string target)
    {
        Customer = customer;
        Target = target;
    }

    [JsonProperty("customer")]
    public string Customer { get; }

    [JsonProperty("target")]
    public string Target { get; }
}

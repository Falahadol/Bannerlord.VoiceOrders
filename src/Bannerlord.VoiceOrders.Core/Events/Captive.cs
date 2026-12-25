using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Events;

[JsonObject(MemberSerialization.OptIn)]
public sealed class Captive
{
    [JsonConstructor]
    public Captive(string person, string holder, double freeOn)
    {
        Person = person;
        Holder = holder;
        FreeOn = freeOn;
    }

    [JsonProperty("person")]
    public string Person { get; }

    [JsonProperty("holder")]
    public string Holder { get; }

    [JsonProperty("freeOn")]
    public double FreeOn { get; }
}

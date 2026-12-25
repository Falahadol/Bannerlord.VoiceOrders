using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Events;

[JsonObject(MemberSerialization.OptIn)]
public sealed class MapMark
{
    [JsonConstructor]
    public MapMark(string person, double until)
    {
        Person = person;
        Until = until;
    }

    [JsonProperty("person")]
    public string Person { get; }

    [JsonProperty("until")]
    public double Until { get; }
}

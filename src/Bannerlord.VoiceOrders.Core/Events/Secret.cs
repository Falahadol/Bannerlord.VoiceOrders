using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Bannerlord.VoiceOrders.Core.Events;

public enum SecretKind
{
    Warned,
    SoldOut,
    FakeDeath,
    PlayerDeath
}

[JsonObject(MemberSerialization.OptIn)]
public sealed class Secret
{
    [JsonConstructor]
    public Secret(SecretKind kind, string customer, string target, double day)
    {
        Kind = kind;
        Customer = customer;
        Target = target;
        Day = day;
    }

    [JsonProperty("kind")]
    [JsonConverter(typeof(StringEnumConverter))]
    public SecretKind Kind { get; }

    [JsonProperty("customer")]
    public string Customer { get; }

    [JsonProperty("target")]
    public string Target { get; }

    [JsonProperty("day")]
    public double Day { get; }
}

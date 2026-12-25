using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Bannerlord.VoiceOrders.Core.Events;

[JsonObject(MemberSerialization.OptIn)]
public sealed class Grudge
{
    public const int Heavy = 3;

    private const int LightDays = 30;
    private const int SeriousDays = 60;
    private const int HeavyDays = 84;

    [JsonConstructor]
    public Grudge(string holder, string offender, GrudgeCause cause, string about, int strength, double day)
    {
        Holder = holder;
        Offender = offender;
        Cause = cause;
        About = about;
        Strength = strength;
        Day = day;
    }

    [JsonProperty("holder")]
    public string Holder { get; }

    [JsonProperty("offender")]
    public string Offender { get; }

    [JsonProperty("cause")]
    [JsonConverter(typeof(StringEnumConverter))]
    public GrudgeCause Cause { get; }

    [JsonProperty("about")]
    public string About { get; }

    [JsonProperty("strength")]
    public int Strength { get; }

    [JsonProperty("day")]
    public double Day { get; }

    private int Lifetime => Strength switch
    {
        >= Heavy => HeavyDays,
        2 => SeriousDays,
        _ => LightDays
    };

    public bool IsAliveOn(double day) => day - Day <= Lifetime;

    public bool IsBetween(string holder, string offender) => Holder == holder && Offender == offender;

    public bool Concerns(string person) => Holder == person || Offender == person;
}

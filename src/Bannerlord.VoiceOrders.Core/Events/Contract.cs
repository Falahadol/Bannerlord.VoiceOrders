using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Bannerlord.VoiceOrders.Core.Events;

[JsonObject(MemberSerialization.OptIn)]
public sealed class Contract
{
    private const int Days = 30;
    private const int DaysToReport = 10;

    [JsonConstructor]
    public Contract(string customer, string target, int price, int advance, double takenOn)
    {
        Customer = customer;
        Target = target;
        Price = price;
        Advance = advance;
        TakenOn = takenOn;
    }

    [JsonProperty("customer")]
    public string Customer { get; }

    [JsonProperty("target")]
    public string Target { get; }

    [JsonProperty("price")]
    public int Price { get; }

    [JsonProperty("advance")]
    public int Advance { get; }

    [JsonProperty("takenOn")]
    public double TakenOn { get; }

    [JsonProperty("state")]
    [JsonConverter(typeof(StringEnumConverter))]
    public ContractState State { get; internal set; }

    [JsonProperty("nightsInCaptivity")]
    public int NightsInCaptivity { get; internal set; }

    [JsonProperty("isCustomerNamed")]
    public bool IsCustomerNamed { get; internal set; }

    [JsonProperty("resentment")]
    public int Resentment { get; internal set; }

    public double LastDay => TakenOn + Days;

    public bool IsWorkDone => State is not (ContractState.Searching or ContractState.Escaped);

    public bool IsOverOn(double day) => day > (IsWorkDone ? LastDay + DaysToReport : LastDay);
}

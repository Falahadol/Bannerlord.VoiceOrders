using System;
using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Events;

[JsonObject(MemberSerialization.OptIn)]
public sealed class Offer
{
    private const int MaxAttempts = 2;
    private const int StepPercent = 15;
    private const int Percent = 100;
    private const int AdvanceShare = 4;

    [JsonProperty("attempts")]
    private int _attempts;

    [JsonProperty("raises")]
    private int _raises;

    [JsonConstructor]
    public Offer(string customer, string target, int firstPrice, double day)
    {
        Customer = customer;
        Target = target;
        FirstPrice = firstPrice;
        Day = day;
    }

    [JsonProperty("customer")]
    public string Customer { get; }

    [JsonProperty("target")]
    public string Target { get; }

    [JsonProperty("firstPrice")]
    public int FirstPrice { get; }

    [JsonProperty("day")]
    public double Day { get; }

    [JsonProperty("hasAdvance")]
    public bool HasAdvance { get; private set; }

    public int Price => FirstPrice * (Percent + _raises * StepPercent) / Percent;

    public int Advance => HasAdvance ? Price / AdvanceShare : 0;

    public bool CanHaggle => _attempts < MaxAttempts && _raises == _attempts;

    public bool Haggle(double chance, Random random)
    {
        if (!CanHaggle)
        {
            return false;
        }

        _attempts++;
        if (random.NextDouble() >= chance)
        {
            return false;
        }

        _raises++;
        return true;
    }

    public void AgreeOnAdvance() => HasAdvance = true;
}

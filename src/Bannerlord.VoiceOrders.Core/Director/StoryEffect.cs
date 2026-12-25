using System;
using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Director;

[JsonObject(ItemRequired = Required.Always)]
public sealed class StoryEffect
{
    private const int Certain = 100;

    [JsonConstructor]
    public StoryEffect(StoryEffectKind kind, int amount, int? chance = null)
    {
        if (amount == 0 || (amount < 0 && kind is StoryEffectKind.Troops or StoryEffectKind.Bandits))
        {
            throw new JsonSerializationException($"{amount} is not a possible amount of {kind}.");
        }

        if (chance is < 1 or > Certain)
        {
            throw new JsonSerializationException($"The chance {chance} is not between 1 and {Certain}.");
        }

        Kind = kind;
        Amount = amount;
        Chance = chance ?? Certain;
    }

    [JsonProperty("kind")]
    public StoryEffectKind Kind { get; }

    [JsonProperty("amount")]
    public int Amount { get; }

    [JsonProperty("chance", Required = Required.DisallowNull)]
    public int Chance { get; }

    public string Describe(string person)
    {
        var change = Kind switch
        {
            StoryEffectKind.Relation => $"отношения ({person}) {Signed}",
            StoryEffectKind.Gold => $"деньги {Signed}",
            StoryEffectKind.Renown => $"известность {Signed}",
            StoryEffectKind.Influence => $"влияние {Signed}",
            StoryEffectKind.Troops => $"воины {Signed}",
            StoryEffectKind.Bandits => $"рядом появятся разбойники: {Amount}",
            _ => throw new InvalidOperationException($"unknown effect '{Kind}'")
        };
        return Chance == Certain ? change : $"{change} (шанс {Chance} %)";
    }

    public bool Happens(Random random) => random.Next(Certain) < Chance;

    private string Signed => Amount.ToString("+0;-0");
}

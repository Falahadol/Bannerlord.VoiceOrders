using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Director;

[JsonObject(ItemRequired = Required.Always)]
public sealed class StoryAnswer
{
    [JsonConstructor]
    public StoryAnswer(string meaning, IReadOnlyList<StoryEffect> effects)
    {
        Meaning = meaning;
        Effects = effects;
    }

    [JsonProperty("meaning")]
    public string Meaning { get; }

    [JsonProperty("effects")]
    public IReadOnlyList<StoryEffect> Effects { get; }

    public bool IsAffordable(int gold) => gold + Effects.Where(effect => effect.Kind == StoryEffectKind.Gold && effect.Amount < 0).Sum(effect => effect.Amount) >= 0;

    public string DescribeEffects(string person) =>
        Effects.Count == 0 ? "без последствий" : string.Join(", ", Effects.Select(effect => effect.Describe(person)));
}

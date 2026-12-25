using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Director;

[JsonObject(ItemRequired = Required.Always)]
public sealed class StoryRole
{
    [JsonConstructor]
    public StoryRole(StoryRank rank, int minRelation, int maxRelation, bool remembersTalk = false, IReadOnlyList<StorySide>? sides = null)
    {
        Rank = rank;
        MinRelation = minRelation;
        MaxRelation = maxRelation;
        RemembersTalk = remembersTalk;
        Sides = sides;
    }

    [JsonProperty("rank")]
    public StoryRank Rank { get; }

    [JsonProperty("minRelation")]
    public int MinRelation { get; }

    [JsonProperty("maxRelation")]
    public int MaxRelation { get; }

    [JsonProperty("remembersTalk", Required = Required.DisallowNull)]
    public bool RemembersTalk { get; }

    [JsonProperty("sides", Required = Required.DisallowNull)]
    public IReadOnlyList<StorySide>? Sides { get; }

    public bool Fits(StoryPerson person) =>
        (Rank == StoryRank.Any || Rank == person.Rank)
        && person.Relation >= MinRelation
        && person.Relation <= MaxRelation
        && (Sides is null || Sides.Contains(person.Side))
        && (!RemembersTalk || person.Memory.Length > 0);
}

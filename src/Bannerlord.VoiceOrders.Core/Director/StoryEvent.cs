using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Bannerlord.VoiceOrders.Core.Director;

[JsonObject(ItemRequired = Required.Always)]
public sealed class StoryEvent
{
    private const int MinAnswers = 2;
    private const int MaxAnswers = 4;

    private static readonly JsonSerializerSettings SerializerSettings = new()
    {
        MissingMemberHandling = MissingMemberHandling.Error,
        Converters = { new StringEnumConverter { AllowIntegerValues = false } }
    };

    [JsonConstructor]
    private StoryEvent(string plot, StoryRole person, int restDays, IReadOnlyList<StoryAnswer> answers)
    {
        if (answers.Count is < MinAnswers or > MaxAnswers)
        {
            throw new JsonSerializationException($"An event has from {MinAnswers} to {MaxAnswers} answers, not {answers.Count}.");
        }

        if (!answers.Any(answer => answer.IsAffordable(0)))
        {
            throw new JsonSerializationException("At least one answer has to be free, otherwise a poor player has no way out.");
        }

        Plot = plot;
        Person = person;
        RestDays = restDays;
        Answers = answers;
    }

    [JsonIgnore]
    public string Id { get; private set; } = "";

    [JsonProperty("plot")]
    public string Plot { get; }

    [JsonProperty("person")]
    public StoryRole Person { get; }

    [JsonProperty("restDays")]
    public int RestDays { get; }

    [JsonProperty("answers")]
    public IReadOnlyList<StoryAnswer> Answers { get; }

    [JsonIgnore]
    public bool NeedsRealm => Answers.Any(answer => answer.Effects.Any(effect => effect.Kind == StoryEffectKind.Influence));

    public static StoryEvent Parse(string id, string json)
    {
        var parsed = JsonConvert.DeserializeObject<StoryEvent>(json, SerializerSettings) ?? throw new JsonSerializationException("The event file is empty.");
        parsed.Id = id;
        return parsed;
    }
}

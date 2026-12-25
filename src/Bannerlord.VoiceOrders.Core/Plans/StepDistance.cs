using System;
using System.Globalization;
using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Plans;

public sealed class StepDistance
{
    public const string MissileRangeName = "MissileRange";

    private StepDistance(float? meters) => Meters = meters;

    public static StepDistance MissileRange { get; } = new(null);

    public static StepDistance FromMeters(float meters) => new(meters);

    public float? Meters { get; }

    public float Resolve(float missileRange) => Meters ?? missileRange;

    public bool NeedsMissiles => Meters is null;

    public override string ToString() =>
        Meters is { } meters ? meters.ToString("0.#", CultureInfo.InvariantCulture) + " m" : MissileRangeName;
}

internal sealed class StepDistanceConverter : JsonConverter<StepDistance>
{
    public override bool CanWrite => false;

    public override StepDistance? ReadJson(JsonReader reader, Type objectType, StepDistance? existingValue, bool hasExistingValue, JsonSerializer serializer) =>
        reader.TokenType switch
        {
            JsonToken.Null => null,
            JsonToken.Integer or JsonToken.Float => StepDistance.FromMeters(Convert.ToSingle(reader.Value)),
            JsonToken.String when (string?)reader.Value == StepDistance.MissileRangeName => StepDistance.MissileRange,
            _ => throw new JsonSerializationException($"Unknown distance '{reader.Value}'.")
        };

    public override void WriteJson(JsonWriter writer, StepDistance? value, JsonSerializer serializer) =>
        throw new NotSupportedException();
}

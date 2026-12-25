using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Bannerlord.VoiceOrders.Core.Settings;

[JsonObject(ItemRequired = Required.Always)]
public sealed class VoiceOrdersSettings
{
    private static readonly JsonSerializerSettings SerializerSettings = new()
    {
        MissingMemberHandling = MissingMemberHandling.Error,
        Converters = { new StringEnumConverter { AllowIntegerValues = false } }
    };

    [JsonConstructor]
    private VoiceOrdersSettings(MicrophoneMode microphoneMode, string pushToTalkKey, string keyword, Uri whisperUrl, Uri qwenUrl, string? startServersScript, int? directorIntervalDays)
    {
        MicrophoneMode = microphoneMode;
        PushToTalkKey = pushToTalkKey;
        Keyword = keyword;
        WhisperUrl = whisperUrl;
        QwenUrl = qwenUrl;
        StartServersScript = startServersScript;
        DirectorIntervalDays = directorIntervalDays is null or > 0
            ? directorIntervalDays
            : throw new JsonSerializationException($"directorIntervalDays has to be positive, not {directorIntervalDays}.");
    }

    [JsonProperty("microphoneMode")]
    public MicrophoneMode MicrophoneMode { get; }

    [JsonProperty("pushToTalkKey")]
    public string PushToTalkKey { get; }

    [JsonProperty("keyword")]
    public string Keyword { get; }

    [JsonProperty("whisperUrl")]
    public Uri WhisperUrl { get; }

    [JsonProperty("qwenUrl")]
    public Uri QwenUrl { get; }

    [JsonProperty("startServersScript", Required = Required.DisallowNull)]
    public string? StartServersScript { get; }

    [JsonProperty("directorIntervalDays", Required = Required.DisallowNull)]
    public int? DirectorIntervalDays { get; }

    public static VoiceOrdersSettings Parse(string json) =>
        JsonConvert.DeserializeObject<VoiceOrdersSettings>(json, SerializerSettings)
        ?? throw new JsonSerializationException("The settings file is empty.");
}

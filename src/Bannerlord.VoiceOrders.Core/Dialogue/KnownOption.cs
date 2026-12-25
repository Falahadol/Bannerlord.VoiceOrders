using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class KnownOption
{
    public static readonly KnownOption Unknown = new();

    [JsonProperty("meaning")]
    public string? Meaning { get; private set; }

    [JsonProperty("leads")]
    [JsonConverter(typeof(StringEnumConverter))]
    public OptionExit Leads { get; private set; }

    [JsonProperty("is")]
    public IReadOnlyList<string> Fitting { get; private set; } = Array.Empty<string>();

    [JsonProperty("not")]
    public IReadOnlyList<string> Misleading { get; private set; } = Array.Empty<string>();
}

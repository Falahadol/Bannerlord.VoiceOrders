using System.Collections.Generic;
using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class Meeting
{
    public Meeting(string id, double day, IReadOnlyList<TalkLine> lines)
    {
        Id = id;
        Day = day;
        Lines = lines;
    }

    [JsonProperty("id", Required = Required.Always)]
    public string Id { get; }

    [JsonProperty("day", Required = Required.Always)]
    public double Day { get; }

    [JsonProperty("lines", Required = Required.Always)]
    public IReadOnlyList<TalkLine> Lines { get; }
}

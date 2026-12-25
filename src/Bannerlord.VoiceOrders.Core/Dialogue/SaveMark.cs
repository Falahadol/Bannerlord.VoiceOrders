using System.Collections.Generic;
using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class SaveMark
{
    public SaveMark(double day, IReadOnlyList<string> meetings)
    {
        Day = day;
        Meetings = meetings;
    }

    [JsonProperty("day", Required = Required.Always)]
    public double Day { get; }

    [JsonProperty("meetings", Required = Required.Always)]
    public IReadOnlyList<string> Meetings { get; }
}

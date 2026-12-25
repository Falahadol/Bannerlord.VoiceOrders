using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class TalkLine
{
    public TalkLine(TalkSpeaker speaker, string text)
    {
        Speaker = speaker;
        Text = text;
    }

    [JsonProperty("speaker", Required = Required.Always)]
    [JsonConverter(typeof(StringEnumConverter))]
    public TalkSpeaker Speaker { get; }

    [JsonProperty("text", Required = Required.Always)]
    public string Text { get; }

    public string Describe(int maxLength) => $"{NameSpeaker()}: {PlainText.Shorten(Text, maxLength)}";

    private string NameSpeaker() => Speaker switch
    {
        TalkSpeaker.Lord => "Ты",
        TalkSpeaker.Player => "Игрок",
        TalkSpeaker.Outcome => "Итог",
        _ => throw new InvalidOperationException($"unknown speaker '{Speaker}'")
    };
}

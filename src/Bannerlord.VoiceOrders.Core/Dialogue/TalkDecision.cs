using System.Linq;
using Bannerlord.VoiceOrders.Core.Settings;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class TalkDecision
{
    private const string ToLordField = "toLord";
    private const string AsksField = "asks";
    private const string ActionField = "action";
    private const string ReplyField = "reply";
    private const string MoodField = "mood";
    private const int NoAction = 0;
    private const int GreatestMood = 2;
    private const int MaxAsksLength = 200;
    private const int MaxReplyLength = 300;

    private static readonly TalkDecision ToSomeoneElse = new(false, null, "", 0);

    private TalkDecision(bool isToLord, TalkOption? action, string reply, int mood)
    {
        IsToLord = isToLord;
        Action = action;
        Reply = reply;
        Mood = mood;
    }

    public bool IsToLord { get; }

    public TalkOption? Action { get; }

    public string Reply { get; }

    public int Mood { get; }

    public static JObject SchemaFor(TalkActions actions, MicrophoneMode microphone)
    {
        var fields = new JObject
        {
            [AsksField] = new JObject { ["type"] = "string", ["maxLength"] = MaxAsksLength },
            [ActionField] = OneOf(NoAction, actions.Available.Count),
            [ReplyField] = new JObject { ["type"] = "string", ["maxLength"] = MaxReplyLength },
            [MoodField] = OneOf(-GreatestMood, GreatestMood)
        };
        if (microphone == MicrophoneMode.Keyword)
        {
            fields.AddFirst(new JProperty(ToLordField, new JObject { ["type"] = "boolean" }));
        }

        return new JObject
        {
            ["type"] = "object",
            ["properties"] = fields,
            ["required"] = new JArray(fields.Properties().Select(field => field.Name)),
            ["additionalProperties"] = false
        };
    }

    public static TalkDecision Parse(string json, TalkActions actions)
    {
        var answer = JObject.Parse(json);
        if (answer[ToLordField] is JValue { Type: JTokenType.Boolean } toLord && !toLord.Value<bool>())
        {
            return ToSomeoneElse;
        }

        var asks = PlainText.From(ReadText(answer, AsksField));
        var action = ReadNumber(answer, ActionField, NoAction, actions.Available.Count);
        var reply = PlainText.Shorten(PlainText.From(ReadText(answer, ReplyField)), MaxReplyLength);
        var mood = ReadNumber(answer, MoodField, -GreatestMood, GreatestMood);

        if (action == NoAction)
        {
            return reply.Length > 0 ? new TalkDecision(true, null, reply, mood) : throw Unusable(json, "neither acts nor replies");
        }

        return asks.Length > 0
            ? new TalkDecision(true, actions.Available[action - 1], "", mood)
            : throw Unusable(json, "acts without the player's request");
    }

    private static JObject OneOf(int first, int last) => new()
    {
        ["type"] = "integer",
        ["enum"] = new JArray(Enumerable.Range(first, last - first + 1))
    };

    private static string ReadText(JObject answer, string field) =>
        answer[field] is JValue { Type: JTokenType.String } value ? value.Value<string>()! : throw Unusable(answer.ToString(Formatting.None), $"has no text in '{field}'");

    private static int ReadNumber(JObject answer, string field, int least, int greatest) =>
        answer[field] is JValue { Type: JTokenType.Integer } value && value.Value<long>() >= least && value.Value<long>() <= greatest
            ? value.Value<int>()
            : throw Unusable(answer.ToString(Formatting.None), $"has no number from {least} to {greatest} in '{field}'");

    private static JsonSerializationException Unusable(string answer, string reason) => new($"'{answer}' {reason}.");
}

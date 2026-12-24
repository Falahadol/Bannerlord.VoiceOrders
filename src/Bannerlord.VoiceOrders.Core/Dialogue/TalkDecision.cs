using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class TalkDecision
{
    private const string AsksField = "asks";
    private const string ActionField = "action";
    private const string ReplyField = "reply";
    private const string MoodField = "mood";
    private const int NoAction = 0;
    private const int GreatestMood = 2;
    private const int MaxAsksLength = 200;
    private const int MaxReplyLength = 300;

    private TalkDecision(TalkOption? action, string reply, int mood)
    {
        Action = action;
        Reply = reply;
        Mood = mood;
    }

    public TalkOption? Action { get; }

    public string Reply { get; }

    public int Mood { get; }

    public static JObject SchemaFor(TalkActions actions) => new()
    {
        ["type"] = "object",
        ["properties"] = new JObject
        {
            [AsksField] = new JObject { ["type"] = "string", ["maxLength"] = MaxAsksLength },
            [ActionField] = OneOf(NoAction, actions.Available.Count),
            [ReplyField] = new JObject { ["type"] = "string", ["maxLength"] = MaxReplyLength },
            [MoodField] = OneOf(-GreatestMood, GreatestMood)
        },
        ["required"] = new JArray(AsksField, ActionField, ReplyField, MoodField),
        ["additionalProperties"] = false
    };

    public static TalkDecision Parse(string json, TalkActions actions)
    {
        var answer = JObject.Parse(json);
        var asks = PlainText.From(ReadText(answer, AsksField));
        var action = ReadNumber(answer, ActionField, NoAction, actions.Available.Count);
        var reply = PlainText.Shorten(PlainText.From(ReadText(answer, ReplyField)), MaxReplyLength);
        var mood = ReadNumber(answer, MoodField, -GreatestMood, GreatestMood);

        if (action == NoAction)
        {
            return reply.Length > 0 ? new TalkDecision(null, reply, mood) : throw Unusable(json, "neither acts nor replies");
        }

        return asks.Length > 0
            ? new TalkDecision(actions.Available[action - 1], "", mood)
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

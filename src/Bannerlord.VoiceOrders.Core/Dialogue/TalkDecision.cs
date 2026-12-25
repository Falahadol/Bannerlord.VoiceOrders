using System.Linq;
using Bannerlord.VoiceOrders.Core.Settings;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class TalkDecision
{
    private const string ToLordField = "toLord";
    private const string KindField = "kind";
    private const string Request = "request";
    private const string AsksField = "asks";
    private const string ActionField = "action";
    private const string ReplyField = "reply";
    private const string MoodField = "mood";
    private const int NoAction = 0;
    private const int GreatestMood = 2;
    private const int MaxAsksLength = 200;
    private const int MinReplyLength = 2;
    private const int MaxReplyLength = 130;
    private const int ComfortableReplyLength = 100;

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

    public TalkDecision WithReply(string reply) => new(IsToLord, Action, reply, Mood);

    public static JObject SchemaFor(TalkActions actions, MicrophoneMode microphone)
    {
        var hearsOthers = microphone == MicrophoneMode.Keyword;
        var shapes = new JArray();
        if (hearsOthers)
        {
            shapes.Add(Shape(ToLord(false)));
        }

        shapes.Add(Turn(hearsOthers, new[] { "question", "talk" }, Text(0, 0), OneOf(NoAction, NoAction), Text(MinReplyLength, MaxReplyLength)));
        shapes.Add(Turn(hearsOthers, new[] { Request }, Text(1, MaxAsksLength), OneOf(NoAction, NoAction), Text(MinReplyLength, MaxReplyLength)));
        if (actions.Available.Count > 0)
        {
            shapes.Add(Turn(hearsOthers, new[] { Request }, Text(1, MaxAsksLength), OneOf(NoAction + 1, actions.Available.Count), Text(0, 0)));
        }

        return new JObject { ["anyOf"] = shapes };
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
        var reply = PlainText.KeepWholeSentences(PlainText.From(ReadText(answer, ReplyField)), ComfortableReplyLength);
        var mood = ReadNumber(answer, MoodField, -GreatestMood, GreatestMood);

        if (action == NoAction)
        {
            return reply.Length > 0 ? new TalkDecision(true, null, reply, mood) : throw Unusable(json, "neither acts nor replies");
        }

        return asks.Length > 0
            ? new TalkDecision(true, actions.Available[action - 1], "", mood)
            : throw Unusable(json, "acts without the player's request");
    }

    private static JObject Turn(bool hearsOthers, string[] kinds, JObject asks, JObject action, JObject reply)
    {
        var fields = new[] { new JProperty(KindField, new JObject { ["type"] = "string", ["enum"] = new JArray(kinds) }), new JProperty(AsksField, asks), new JProperty(ActionField, action), new JProperty(ReplyField, reply), new JProperty(MoodField, OneOf(-GreatestMood, GreatestMood)) };
        return Shape(hearsOthers ? fields.Prepend(ToLord(true)).ToArray() : fields);
    }

    private static JObject Shape(params JProperty[] fields) => new()
    {
        ["type"] = "object",
        ["properties"] = new JObject(fields.Cast<object>().ToArray()),
        ["required"] = new JArray(fields.Select(field => field.Name)),
        ["additionalProperties"] = false
    };

    private static JProperty ToLord(bool isToLord) => new(ToLordField, new JObject { ["type"] = "boolean", ["const"] = isToLord });

    private static JObject Text(int minLength, int maxLength) => new() { ["type"] = "string", ["minLength"] = minLength, ["maxLength"] = maxLength };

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

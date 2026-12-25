using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Director;
using Bannerlord.VoiceOrders.Core.Plans;
using Bannerlord.VoiceOrders.Core.Settings;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Bannerlord.VoiceOrders.Core.Speech;

public sealed class QwenClient
{
    private const int MaxPlanTokens = 700;
    private const int MaxChoiceTokens = 20;
    private const int MaxWarmUpTokens = 1;
    private const string ChoiceField = "option";
    private const int NoAnswer = 0;
    private const int MaxTalkTokens = 300;
    private const int MaxTroopTokens = 80;
    private const int MaxStoryTokens = 700;
    private const double LivelyTemperature = 0.8;

    private static readonly string SystemPrompt = ReadResource("system-prompt.txt");
    private static readonly string PlanSchema = ReadResource("plan-schema.json");
    private static readonly string PlanSchemaWithOrders = DemandOrders(PlanSchema);
    private static readonly string AnswerPrompt = ReadResource("answer-prompt.txt");
    private static readonly string StoryPrompt = ReadResource("story-prompt.txt");

    private static readonly Dictionary<MicrophoneMode, string> TalkPrompts = new()
    {
        [MicrophoneMode.PushToTalk] = ReadResource("talk-prompt.txt") + ReadResource("talk-prompt-talk-key.txt"),
        [MicrophoneMode.Keyword] = ReadResource("talk-prompt.txt") + ReadResource("talk-prompt-hands-free.txt")
    };

    private readonly HttpClient _http;
    private readonly Uri _endpoint;

    public QwenClient(HttpClient http, Uri serverUrl)
    {
        _http = http;
        _endpoint = new Uri(serverUrl, "/v1/chat/completions");
    }

    public static VoicePlan ReadPlan(string answer, string phrase, BattleReport? report)
    {
        var plan = VoicePlan.Parse(answer, phrase);
        plan = LostNumbers.Restore(plan);
        plan = InventedDetails.Remove(plan, phrase);
        plan = MistakenEnemy.ReplaceWithTheGate(plan, phrase, report);
        plan = FlankAttack.LeadAroundTheEnemy(plan);
        plan = GateAssault.BreakInsteadOfGuarding(plan, phrase);
        return SpokenTactics.Read(plan, phrase);
    }

    public async Task<AnswerChoice> ChooseAsync(AnswerQuestion menu, string phrase, CancellationToken cancellation)
    {
        var answers = menu.Answers;
        var said = menu.PartnerLine.Length > 0 ? $"Персонаж сказал: «{menu.PartnerLine}»\n\n" : "";
        var numbered = answers.Select((answer, index) => $"{index + 1}. {answer}");
        var question = $"{said}Варианты:\n{string.Join("\n", numbered)}\n\nФраза игрока: «{phrase}»";
        var content = await AskAsync(AnswerPrompt, question, "choice", ChoiceSchema(answers.Count), MaxChoiceTokens, cancellation).ConfigureAwait(false);
        var number = JObject.Parse(content)[ChoiceField] is JValue { Type: JTokenType.Integer } value ? value.Value<int>() : -1;
        if (number < NoAnswer || number > answers.Count)
        {
            throw new JsonSerializationException($"'{content}' names none of the {answers.Count} answers.");
        }

        return number == NoAnswer ? AnswerChoice.None : AnswerChoice.Of(number - 1);
    }

    public Task WarmUpForPlansAsync(CancellationToken cancellation) =>
        AskAsync(SystemPrompt, "", "plan", JObject.Parse(PlanSchema), MaxWarmUpTokens, cancellation);

    public Task WarmUpForChoicesAsync(CancellationToken cancellation) =>
        AskAsync(AnswerPrompt, "", "choice", ChoiceSchema(1), MaxWarmUpTokens, cancellation);

    public Task WarmUpForTalkAsync(string beginning, MicrophoneMode microphone, CancellationToken cancellation) =>
        AskAsync(TalkPrompts[microphone], beginning, "choice", ChoiceSchema(1), MaxWarmUpTokens, cancellation);

    public Task<string> CompleteAsync(string phrase, BattleReport? report, CancellationToken cancellation) =>
        AskAsync(SystemPrompt, BattleReportText.Before(phrase, report), "plan", JObject.Parse(PlanSchema), MaxPlanTokens, cancellation);

    internal Task<string> CompleteWithOrdersAsync(string phrase, BattleReport? report, CancellationToken cancellation) =>
        AskAsync(SystemPrompt, BattleReportText.Before(phrase, report), "plan", JObject.Parse(PlanSchemaWithOrders), MaxPlanTokens, cancellation);

    internal async Task<IReadOnlyList<FormationKind>> ChooseTroopAsync(TroopQuestion question, CancellationToken cancellation) =>
        question.Read(await AskAsync(SystemPrompt, question.Describe(), "plan", question.Schema(), MaxTroopTokens, cancellation).ConfigureAwait(false));

    public async Task<TalkDecision> TalkAsync(TalkQuestion question, CancellationToken cancellation)
    {
        var schema = TalkDecision.SchemaFor(question.Actions, question.Microphone);
        var decision = await DecideAsync(question.Describe(), 0).ConfigureAwait(false);
        if (decision.Reply.Length == 0)
        {
            return decision;
        }

        var fresh = SaidBefore.Remove(decision.Reply, question.Said);
        if (fresh.Length > 0)
        {
            return decision.WithReply(fresh);
        }

        var another = await DecideAsync($"{question.Describe()}\n\nТы уже говорил: «{decision.Reply}» Ответь совсем другими словами.", LivelyTemperature).ConfigureAwait(false);
        if (another.Reply.Length == 0)
        {
            return decision;
        }

        fresh = SaidBefore.Remove(another.Reply, question.Said);
        return fresh.Length > 0 ? another.WithReply(fresh) : another;

        async Task<TalkDecision> DecideAsync(string request, double temperature) =>
            TalkDecision.Parse(
                await AskAsync(TalkPrompts[question.Microphone], request, "talk", schema, MaxTalkTokens, cancellation, temperature).ConfigureAwait(false),
                question.Actions);
    }

    public async Task<Story> TellStoryAsync(StoryQuestion question, CancellationToken cancellation) =>
        question.Read(await AskAsync(StoryPrompt, question.Describe(), "story", question.Schema(), MaxStoryTokens, cancellation).ConfigureAwait(false));

    private async Task<string> AskAsync(string instructions, string question, string schemaName, JObject schema, int maxTokens, CancellationToken cancellation, double temperature = 0)
    {
        var request = new JObject
        {
            ["messages"] = new JArray(Message("system", instructions), Message("user", question)),
            ["temperature"] = temperature,
            ["max_tokens"] = maxTokens,
            ["chat_template_kwargs"] = new JObject { ["enable_thinking"] = false },
            ["response_format"] = new JObject
            {
                ["type"] = "json_schema",
                ["json_schema"] = new JObject { ["name"] = schemaName, ["strict"] = true, ["schema"] = schema }
            }
        };

        using var content = new StringContent(request.ToString(Formatting.None), Encoding.UTF8, "application/json");
        using var response = await _http.PostAsync(_endpoint, content, cancellation).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Qwen answered {(int)response.StatusCode}: {body}");
        }

        return JObject.Parse(body).SelectToken("choices[0].message.content")?.Value<string>()
            ?? throw new HttpRequestException($"Qwen returned no content: {body}");
    }

    private static string DemandOrders(string schema)
    {
        var strict = JObject.Parse(schema);
        foreach (var orders in strict.SelectTokens("$..do").OfType<JObject>().Where(orders => orders["type"]?.ToString() == "array"))
        {
            orders["minItems"] = 1;
        }

        return strict.ToString(Formatting.None);
    }

    private static JObject ChoiceSchema(int answerCount) => new()
    {
        ["type"] = "object",
        ["properties"] = new JObject
        {
            [ChoiceField] = new JObject { ["type"] = "integer", ["enum"] = new JArray(Enumerable.Range(NoAnswer, answerCount + 1)) }
        },
        ["required"] = new JArray(ChoiceField),
        ["additionalProperties"] = false
    };

    private static JObject Message(string role, string content) => new() { ["role"] = role, ["content"] = content };

    private static string ReadResource(string fileName)
    {
        var type = typeof(QwenClient);
        using var stream = type.Assembly.GetManifestResourceStream($"{type.Namespace}.{fileName}")
            ?? throw new InvalidOperationException($"Resource {fileName} is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

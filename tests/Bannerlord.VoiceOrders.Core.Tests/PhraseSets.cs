using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Bannerlord.VoiceOrders.Core.Tests;

internal static class PhraseSets
{
    private static readonly string Folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "phrases");

    public static IReadOnlyList<ExpectedPlan> Orders { get; } =
        Directory.GetFiles(Folder)
            .Select(Parse)
            .OfType<JArray>()
            .SelectMany(phrases => phrases)
            .Where(phrase => phrase["expected"] is not null)
            .Select(phrase => new ExpectedPlan(phrase.Value<string>("text")!, (JArray)phrase["expected"]!))
            .ToList();

    public static T Read<T>(string fileName)
        where T : JToken => (T)Parse(Path.Combine(Folder, fileName));

    public static IEnumerable<(string Phrase, IReadOnlyList<string> Options, int Option)> Answers() =>
        from file in Directory.GetFiles(Folder)
        let content = Parse(file) as JObject
        where content is not null
        from menu in content["menus"]!
        let options = menu["options"]!.Values<string>().Select(option => option!).ToList()
        from answer in menu["answers"]!
        select (answer.Value<string>("text")!, (IReadOnlyList<string>)options, answer.Value<int>("option"));

    private static JToken Parse(string path) => JToken.Parse(File.ReadAllText(path));
}

internal sealed class ExpectedPlan
{
    public ExpectedPlan(string phrase, JArray groups)
    {
        Phrase = phrase;
        Answer = new JObject { ["groups"] = new JArray(groups.Select(AnswerFor)) }.ToString();
        Steps = groups
            .SelectMany(group => (group["steps"] ?? new JArray(group)).Select(step => Describe(group, step)))
            .ToList();
        IsSimple = Steps.Count == 1 && groups.Single()["except"] is null && Details(groups.Single()["steps"]?.Single() ?? groups.Single()).Length == 0;
    }

    public string Phrase { get; }

    public string Answer { get; }

    public IReadOnlyList<string> Steps { get; }

    public bool IsSimple { get; }

    private static JObject AnswerFor(JToken group) =>
        new()
        {
            ["formations"] = group["formations"],
            ["except"] = group["except"] ?? new JArray(),
            ["steps"] = group["steps"] ?? new JArray(new JObject { ["order"] = group["order"] })
        };

    private static string Describe(JToken group, JToken step) =>
        $"{string.Join(", ", group["formations"]!.Values<string>())}{group["except"]}: {step.Value<string>("order")}{Details(step)}";

    private static string Details(JToken step) =>
        string.Concat(step.OfType<JProperty>()
            .Where(field => field.Name is not ("order" or "formations" or "except") && field.Value.Type != JTokenType.Null)
            .Select(field => field.ToString()));
}

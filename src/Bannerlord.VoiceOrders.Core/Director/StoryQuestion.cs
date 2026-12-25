using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Bannerlord.VoiceOrders.Core.Director;

public sealed class StoryQuestion
{
    private const int MaxTitleLength = 60;
    private const int MaxTextLength = 600;
    private const int MaxAnswerLength = 120;
    private const int MaxReasonLength = 200;

    private readonly IReadOnlyList<StoryCandidate> _candidates;
    private readonly IReadOnlyList<PastStory> _past;
    private readonly string _world;

    public StoryQuestion(IReadOnlyList<StoryCandidate> candidates, IReadOnlyList<PastStory> past, string world)
    {
        _candidates = candidates;
        _past = past;
        _world = world;
    }

    public string Describe()
    {
        var people = _candidates.SelectMany(candidate => candidate.People).Distinct().Select(person => person.Describe());
        var sections = new List<string> { $"Обстановка:\n{_world}", $"Знакомые игрока:\n\n{string.Join("\n\n", people)}" };
        if (_past.Count > 0)
        {
            sections.Add($"Недавно уже было, не повторяй:\n{string.Join("\n", _past.Select(story => $"- {story.Title}"))}");
        }

        sections.Add($"Возможные события:\n\n{string.Join("\n\n", _candidates.Select(Describe))}");
        return string.Join("\n\n", sections);
    }

    public JObject Schema() => new() { ["anyOf"] = new JArray(_candidates.Select(Schema)) };

    public Story Read(string content)
    {
        var json = JObject.Parse(content);
        var candidate = _candidates.Single(possible => possible.Event.Id == (string?)json["event"]);
        var person = candidate.People.First(possible => possible.Name == (string?)json["person"]);
        var answers = json["answers"]!.Select(answer => answer.ToString()).ToList();
        if (answers.Count != candidate.Event.Answers.Count)
        {
            throw new FormatException($"'{content}' does not word all {candidate.Event.Answers.Count} answers.");
        }

        return new Story(candidate.Event, person, (string)json["title"]!, (string)json["text"]!, answers);
    }

    private static string Describe(StoryCandidate candidate)
    {
        var answers = candidate.Event.Answers.Select((answer, index) => $"  {index + 1}) {answer.Meaning}");
        var people = string.Join(", ", candidate.People.Select(person => person.Name));
        return $"{candidate.Event.Id}: {candidate.Event.Plot}\nКто подходит: {people}\nОтветы игрока:\n{string.Join("\n", answers)}";
    }

    private static JObject Schema(StoryCandidate candidate)
    {
        var count = candidate.Event.Answers.Count;
        var properties = new JObject
        {
            ["reason"] = Text(MaxReasonLength),
            ["event"] = new JObject { ["type"] = "string", ["enum"] = new JArray(candidate.Event.Id) },
            ["person"] = new JObject { ["type"] = "string", ["enum"] = new JArray(candidate.People.Select(person => person.Name).Distinct()) },
            ["title"] = Text(MaxTitleLength),
            ["text"] = Text(MaxTextLength),
            ["answers"] = new JObject { ["type"] = "array", ["items"] = Text(MaxAnswerLength), ["minItems"] = count, ["maxItems"] = count }
        };
        return new JObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = new JArray(properties.Properties().Select(property => property.Name)),
            ["additionalProperties"] = false
        };
    }

    private static JObject Text(int maxLength) => new() { ["type"] = "string", ["minLength"] = 1, ["maxLength"] = maxLength };
}

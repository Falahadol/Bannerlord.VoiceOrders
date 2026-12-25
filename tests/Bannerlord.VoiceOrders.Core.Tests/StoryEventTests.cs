using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Director;
using FluentAssertions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class StoryEventTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

    public StoryEventTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void Shipped_events_are_correct()
    {
        var problems = new List<string>();

        var events = StoryEventFolder.Read(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Events"), problems.Add);

        problems.Should().BeEmpty();
        events.Should().HaveCountGreaterThan(10);
    }

    [Fact]
    public void Broken_file_does_not_take_the_others_away()
    {
        File.WriteAllText(Path.Combine(_folder, "broken.json"), "{");
        File.WriteAllText(Path.Combine(_folder, "gift.json"), Event().ToString());
        var problems = new List<string>();

        var events = StoryEventFolder.Read(_folder, problems.Add);

        events.Select(storyEvent => storyEvent.Id).Should().Equal("gift");
        problems.Should().ContainSingle().Which.Should().Contain("broken.json");
    }

    [Theory]
    [InlineData("Gold", 0, 100)]
    [InlineData("Troops", -3, 100)]
    [InlineData("Bandits", -3, 100)]
    [InlineData("Gold", 5, 0)]
    [InlineData("Gold", 5, 101)]
    [InlineData("Dragon", 1, 100)]
    public void Impossible_effect_is_rejected(string kind, int amount, int chance)
    {
        var json = Event();
        json["answers"]![0]!["effects"] = new JArray(new JObject { ["kind"] = kind, ["amount"] = amount, ["chance"] = chance });

        json.Invoking(event_ => StoryEvent.Parse("gift", event_.ToString())).Should().Throw<JsonException>();
    }

    [Fact]
    public void Event_with_only_paid_answers_is_rejected()
    {
        var json = Event();
        json["answers"]![1]!["effects"] = json["answers"]![0]!["effects"]!.DeepClone();

        json.Invoking(event_ => StoryEvent.Parse("gift", event_.ToString())).Should().Throw<JsonException>("a poor player could not close the window");
    }

    [Fact]
    public void Effects_are_named_with_their_numbers()
    {
        var answer = StoryEvent.Parse("gift", Event().ToString()).Answers[0];

        answer.DescribeEffects("Дертерт").Should().Be("деньги -200, отношения (Дертерт) +5 (шанс 50 %)");
        answer.IsAffordable(199).Should().BeFalse();
        answer.IsAffordable(200).Should().BeTrue();
    }

    internal static JObject Event(int restDays = 30, string firstEffect = "Relation") => JObject.Parse($$"""
        {
          "plot": "Знакомый прислал подарок.",
          "person": { "rank": "Any", "minRelation": 0, "maxRelation": 100 },
          "restDays": {{restDays}},
          "answers": [
            { "meaning": "отдарить", "effects": [ { "kind": "Gold", "amount": -200 }, { "kind": "{{firstEffect}}", "amount": 5, "chance": 50 } ] },
            { "meaning": "поблагодарить", "effects": [ { "kind": "Renown", "amount": 2 } ] }
          ]
        }
        """);
}

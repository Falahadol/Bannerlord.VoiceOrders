using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Director;
using FluentAssertions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class StoryDirectorTests : IDisposable
{
    private const int IntervalDays = 7;

    private static readonly StoryPerson Friend = new("lord_1", "Дертерт", StoryRank.Lord, "лорд", StorySide.Neutral, 20, "");

    private readonly string _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly List<string> _problems = new();
    private readonly List<string> _records = new();
    private readonly FakeStoryWorld _world;
    private readonly List<StoryEvent> _events = new() { StoryEvent.Parse("gift", StoryEventTests.Event(restDays: 1).ToString()) };
    private int _questions;
    private Exception? _failure;

    public StoryDirectorTests()
    {
        _world = new FakeStoryWorld(_folder);
        _world.People.Add(Friend);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Fact]
    public void Chosen_answer_changes_the_world_and_is_remembered()
    {
        var director = Create();

        Advance(director);
        _world.Asked!.Title.Should().Be("Подарок");
        _world.Applied.Should().BeEmpty("the player has not answered yet");
        _world.Choose!(1);

        _world.Applied.Should().Equal(StoryEffectKind.Renown);
        _world.OpenMemory(Friend.Id).Past.DescribeLast().Should().Be("Последнее, что было между вами, сегодня:\nДертерт прислал коня. Игрок решил: Спасибо.");
        _records.Should().ContainSingle().Which.Should().Contain("известность +2");
    }

    [Fact]
    public void Next_event_waits_for_the_interval()
    {
        var director = Create();
        Advance(director);
        _world.Choose!(1);

        _world.Today += IntervalDays - 1;
        Advance(director);
        _questions.Should().Be(1);

        _world.Today += 1;
        Advance(director);
        _questions.Should().Be(2);
    }

    [Fact]
    public void Same_event_rests()
    {
        _events[0] = StoryEvent.Parse("gift", StoryEventTests.Event(restDays: 30).ToString());
        var director = Create();
        Advance(director);
        _world.Choose!(1);

        _world.Today += IntervalDays;
        Advance(director);

        _questions.Should().Be(1);
    }

    [Fact]
    public void Second_press_does_not_pay_twice()
    {
        var director = Create();
        Advance(director);

        _world.Choose!(1);
        _world.Choose!(1);

        _world.Applied.Should().HaveCount(1);
    }

    [Fact]
    public void Window_waits_for_a_calm_moment()
    {
        _world.IsCalm = false;
        var director = Create();
        Advance(director);
        _world.Asked.Should().BeNull();

        _world.IsCalm = true;
        director.Tick();

        _world.Asked.Should().NotBeNull();
    }

    [Fact]
    public void Event_with_a_person_who_is_gone_is_dropped()
    {
        _world.IsPersonAvailable = false;

        Advance(Create());

        _world.Asked.Should().BeNull();
    }

    [Fact]
    public void Influence_is_offered_only_in_a_realm()
    {
        _events[0] = StoryEvent.Parse("court", StoryEventTests.Event(firstEffect: "Influence").ToString());
        var director = Create();
        Advance(director);
        _questions.Should().Be(0);

        _world.IsInRealm = true;
        Advance(director);

        _questions.Should().Be(1);
    }

    [Fact]
    public void Repeated_failure_is_told_once_and_tried_again()
    {
        _failure = new InvalidOperationException("no server");
        var director = Create();

        Advance(director);
        Advance(director);

        _questions.Should().Be(2);
        _problems.Should().Equal("director could not think of an event: no server");
    }

    [Fact]
    public void Nobody_known_means_no_events()
    {
        _world.People.Clear();

        Advance(Create());

        _questions.Should().Be(0);
    }

    [Fact]
    public void Person_of_a_recent_event_gives_way_to_others()
    {
        var other = new StoryPerson("lord_2", "Гарион", StoryRank.Lord, "лорд", StorySide.Neutral, 20, "");
        var past = new[] { new PastStory("other", Friend.Id, "Пир", 1) };

        var candidates = new StoryPacing(IntervalDays, new Random(0)).FindCandidates(_events, new[] { Friend, other }, past, 20);

        candidates.Should().ContainSingle().Which.People.Should().Equal(other);
    }

    [Fact]
    public void Enemy_is_not_chosen_for_an_event_of_the_own_realm()
    {
        var json = StoryEventTests.Event();
        json["person"]!["sides"] = new JArray("SameRealm");
        var ally = new StoryPerson("lord_2", "Гарион", StoryRank.Lord, "лорд", StorySide.SameRealm, 20, "");
        var enemy = new StoryPerson("lord_3", "Монтон", StoryRank.Lord, "лорд", StorySide.Enemy, 20, "");

        var role = StoryEvent.Parse("court", json.ToString()).Person;

        role.Fits(ally).Should().BeTrue();
        role.Fits(enemy).Should().BeFalse();
    }

    private StoryDirector Create() =>
        new(_events, new StoryPacing(IntervalDays, new Random(0)), Tell, _world, new Random(0), _problems.Add, _records.Add);

    private Task<Story> Tell(StoryQuestion question, CancellationToken cancellation)
    {
        _questions++;
        if (_failure is not null)
        {
            throw _failure;
        }

        var answer = new JObject
        {
            ["reason"] = "дружба",
            ["event"] = _events[0].Id,
            ["person"] = Friend.Name,
            ["title"] = "Подарок",
            ["text"] = "Дертерт прислал коня.",
            ["answers"] = new JArray("Возьми ответный дар.", "Спасибо.")
        };
        return Task.FromResult(question.Read(answer.ToString()));
    }

    private static void Advance(StoryDirector director)
    {
        director.StartDay();
        for (var attempt = 0; attempt < 50; attempt++)
        {
            Thread.Sleep(2);
            director.Tick();
        }
    }
}

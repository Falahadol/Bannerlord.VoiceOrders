using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class LordMemoryTests : IDisposable
{
    private const string Lord = "lord_1_1";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly List<string> _messages = new();
    private readonly KnownMeetings _known = new();

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Fact]
    public void Lord_recalls_the_end_of_the_last_meeting()
    {
        Open(_known, 10).Keep(new[] { Said("Привет."), Heard("Здравствуй."), Said("Дай коня."), Heard("Не дам."), Ended("торг сорвался") });

        Open(_known, 22.5).Past.DescribeLast().Should().Be(
            "Прошлая встреча с игроком, 12 дн. назад:\nТы: Здравствуй.\nИгрок: Дай коня.\nТы: Не дам.\nИтог: торг сорвался");
    }

    [Theory]
    [InlineData("Ты вернёшь мне замок?", "Я хочу замки на севере.")]
    [InlineData("Что там с Дертартом?", "Дертерт меня обманул.")]
    public void Lord_finds_an_older_line_by_other_forms_of_its_words(string phrase, string remembered)
    {
        Open(_known, 1).Keep(new[] { Said("Я хочу замки на севере."), Said("Дертерт меня обманул."), Said("Хлеба не осталось.") });
        Open(_known, 5).Keep(new[] { Said("Прощай.") });

        Open(_known, 9).Past.DescribeFound(phrase).Should().Be($"Из прежних бесед с игроком:\n- 8 дн. назад. Игрок: {remembered}");
    }

    [Fact]
    public void Memory_does_not_crowd_the_request()
    {
        var talk = Enumerable.Range(0, 40).Select(number => Said($"Меч номер {number} {string.Concat(Enumerable.Repeat("очень острый ", 40))}")).ToList();
        Open(_known, 1).Keep(talk);
        Open(_known, 400).Keep(talk);

        var past = Open(_known, 900).Past;

        (past.DescribeLast().Length + past.DescribeFound("Какой меч острый?").Length).Should().BeLessThan(1350, "it is about 500 tokens of Russian text");
    }

    [Fact]
    public void Lord_of_another_campaign_does_not_know_the_talk()
    {
        Open(_known, 10).Keep(new[] { Said("Привет.") });

        Open(new KnownMeetings(), 12).Past.DescribeLast().Should().BeEmpty("campaigns from old saves share one folder");
    }

    [Fact]
    public void Lord_knows_only_the_meetings_of_the_loaded_save()
    {
        Open(_known, 10).Keep(new[] { Said("Первая встреча.") });
        var earlySave = _known.Save();
        Open(_known, 20).Keep(new[] { Said("Вторая встреча.") });
        var lateSave = _known.Save();

        var early = new KnownMeetings(earlySave);
        Open(early, 30).Past.DescribeLast().Should().Contain("Первая").And.NotContain("Вторая", "it has not happened in this save, even after its day has passed");
        Open(early, 30).Past.DescribeFound("Вторая встреча").Should().BeEmpty();
        Open(early, 30).Keep(new[] { Said("Другая встреча.") });

        Open(new KnownMeetings(lateSave), 30).Past.DescribeLast().Should().Contain("Вторая", "the late save lost nothing");
    }

    [Fact]
    public void Broken_line_does_not_spoil_the_rest()
    {
        Open(_known, 10).Keep(new[] { Said("Привет.") });
        File.AppendAllText(Directory.GetFiles(_folder).Single(), "{\"id\":\"обрыв");
        Open(_known, 11).Keep(new[] { Said("Снова я.") });

        var past = Open(_known, 12).Past;

        past.DescribeLast().Should().Contain("Снова я.");
        past.DescribeFound("Привет!").Should().Contain("Привет.");
        _messages.Should().BeEmpty();
    }

    [Fact]
    public void Talk_goes_on_when_the_file_is_locked()
    {
        Open(_known, 10).Keep(new[] { Said("Привет.") });
        using var locked = File.Open(Directory.GetFiles(_folder).Single(), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var memory = Open(_known, 12);

        memory.Past.DescribeLast().Should().BeEmpty();
        memory.Keep(new[] { Said("Снова я.") });
        _messages.Should().HaveCount(2);
    }

    private static TalkLine Said(string text) => new(TalkSpeaker.Player, text);

    private static TalkLine Heard(string text) => new(TalkSpeaker.Lord, text);

    private static TalkLine Ended(string text) => new(TalkSpeaker.Outcome, text);

    private LordMemory Open(KnownMeetings known, double today) => new(new MeetingArchive(_folder), known, Lord, today, _messages.Add);
}

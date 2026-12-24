using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class CampaignMeetingsTests : IDisposable
{
    private const string Lord = "lord_1_1";
    private const string AutoSave = "save_auto1";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly List<string> _messages = new();
    private CampaignMeetings _campaign;

    public CampaignMeetingsTests() => _campaign = NewCampaign();

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Fact]
    public void Early_save_does_not_know_the_future_and_the_late_one_loses_nothing()
    {
        Talk("Первая.", 10);
        Save("ранняя", 11);
        Talk("Вторая.", 20);
        Save("поздняя", 21);

        Load("ранняя", 11);
        Recall(30).Should().Contain("Первая.").And.NotContain("Вторая.", "it never happened here, even after its day has passed");
        Talk("Другая.", 12);
        Save("новая", 13);

        Load("поздняя", 21);
        Recall(30).Should().Contain("Вторая.").And.Contain("Первая.").And.NotContain("Другая.");
        Load("новая", 13);
        Recall(30).Should().Contain("Другая.").And.NotContain("Вторая.");
    }

    [Fact]
    public void Autosave_over_an_old_one_replaces_its_mark()
    {
        Talk("Первая.", 10);
        Save(AutoSave, 11);
        Talk("Вторая.", 20);
        Save(AutoSave, 21);

        Load(AutoSave, 21);

        Recall(30).Should().Contain("Первая.").And.Contain("Вторая.");
    }

    [Fact]
    public void Failed_save_keeps_the_mark_of_the_old_file()
    {
        Talk("Первая.", 10);
        Save("поход", 11);
        Load("поход", 11);
        Talk("Вторая.", 10.5);
        Save("поход", 21, isSuccessful: false);

        Load("поход", 11);

        Recall(30).Should().Contain("Первая.").And.NotContain("Вторая.", "by its day alone it would be shown");
    }

    [Theory]
    [InlineData("чужая")]
    [InlineData("поход")]
    [InlineData(null)]
    public void Save_without_its_own_mark_knows_only_meetings_before_its_day(string? saveName)
    {
        Talk("Первая.", 10);
        Talk("Вторая.", 20);
        Save("поход", 21);

        Load(saveName, 15);

        Recall(30).Should().Contain("Первая.").And.NotContain("Вторая.", "its day comes later, but the lord must not recall it even then");
        new MeetingArchive(_folder).Read(Lord).Should().HaveCount(2, "nothing is deleted");
    }

    [Fact]
    public void Talk_held_while_the_file_is_being_written_is_not_in_the_save()
    {
        _campaign.StartSaving(10);
        Talk("Первая.", 10);
        _campaign.FinishSaving(true, "поход");

        Load("поход", 10);

        Recall(30).Should().BeEmpty();
    }

    [Fact]
    public void Broken_mark_counts_as_missing()
    {
        Talk("Первая.", 10);
        Save("поход", 11);
        File.WriteAllText(Directory.GetFiles(_folder, "поход.json", SearchOption.AllDirectories).Single(), "{\"day\":1");

        Load("поход", 11);

        Recall(12).Should().Contain("Первая.");
        _messages.Should().BeEmpty();
    }

    private CampaignMeetings NewCampaign() => new(_folder, _messages.Add);

    private void Talk(string phrase, double day) => _campaign.Open(Lord, day).Keep(new[] { new TalkLine(TalkSpeaker.Player, phrase) });

    private void Save(string name, double day, bool isSuccessful = true)
    {
        _campaign.StartSaving(day);
        _campaign.FinishSaving(isSuccessful, name);
    }

    private void Load(string? name, double day)
    {
        _campaign = NewCampaign();
        _campaign.Load(name, day);
    }

    private string Recall(double day)
    {
        var past = _campaign.Open(Lord, day).Past;
        return past.DescribeLast() + past.DescribeFound("Первая, вторая, другая?");
    }
}

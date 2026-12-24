using System.Collections.Generic;
using Bannerlord.VoiceOrders.Core.Dialogue;
using FluentAssertions;
using TaleWorlds.CampaignSystem;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class LordMeetingsBehaviorTests
{
    private const string Key = "knownMeetings";

    [Fact]
    public void Save_carries_the_known_meetings()
    {
        var known = new KnownMeetings("first second");
        var saved = new FakeStore(isSaving: true);
        new LordMeetingsBehavior().With("_known", known).SyncData(saved);

        var loaded = new FakeStore(isSaving: false, saved.Records);
        var behavior = new LordMeetingsBehavior();
        behavior.SyncData(loaded);

        var again = new FakeStore(isSaving: true);
        behavior.SyncData(again);
        again.Records[Key].Should().Be(known.Save());
    }

    [Fact]
    public void Save_made_without_the_mod_knows_no_meetings()
    {
        var behavior = new LordMeetingsBehavior();
        behavior.SyncData(new FakeStore(isSaving: false));

        var saved = new FakeStore(isSaving: true);
        behavior.SyncData(saved);

        saved.Records[Key].Should().Be("");
    }

    private sealed class FakeStore : IDataStore
    {
        public FakeStore(bool isSaving, Dictionary<string, object?>? records = null)
        {
            IsSaving = isSaving;
            Records = records ?? new Dictionary<string, object?>();
        }

        public bool IsSaving { get; }

        public bool IsLoading => !IsSaving;

        public Dictionary<string, object?> Records { get; }

        public bool SyncData<T>(string key, ref T data)
        {
            if (IsSaving)
            {
                Records.Add(key, data);
                return true;
            }

            if (Records.TryGetValue(key, out var saved))
            {
                data = (T)saved!;
                return true;
            }

            return false;
        }
    }
}

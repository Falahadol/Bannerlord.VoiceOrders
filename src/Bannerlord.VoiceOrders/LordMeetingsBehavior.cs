using System.Collections.Generic;
using System.IO;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.Library;

namespace Bannerlord.VoiceOrders;

internal sealed class LordMeetingsBehavior : CampaignBehaviorBase
{
    private const string SaveId = "Bannerlord.VoiceOrders.LordMeetings";
    private const string KnownMeetingsKey = "knownMeetings";
    private const string UserFolder = "VoiceOrders";
    private const string LordsFolder = "Lords";

    private readonly Queue<string> _outcomes = new();
    private KnownMeetings _known = new();

    public LordMeetingsBehavior()
        : base(SaveId)
    {
    }

    public static LordMeetingsBehavior? Current => Campaign.Current?.GetCampaignBehavior<LordMeetingsBehavior>();

    public override void RegisterEvents()
    {
        CampaignEvents.OnBarterAcceptedEvent.AddNonSerializedListener(this, OnBarterAccepted);
        CampaignEvents.OnBarterCanceledEvent.AddNonSerializedListener(this, OnBarterCanceled);
    }

    public override void SyncData(IDataStore dataStore)
    {
        var savedIds = _known.Save();
        dataStore.SyncData(KnownMeetingsKey, ref savedIds);
        if (dataStore.IsLoading)
        {
            _known = new KnownMeetings(savedIds);
        }
    }

    public LordMemory OpenMemory(Hero lord)
    {
        _outcomes.Clear();
        return new LordMemory(new MeetingArchive(FindFolder()), _known, lord.StringId, CampaignTime.Now.ToDays, GameLog.Show);
    }

    public string? TakeOutcome() => _outcomes.Count > 0 ? _outcomes.Dequeue() : null;

    private static string FindFolder()
    {
        var lords = new PlatformFilePath(new PlatformDirectoryPath(PlatformFileType.User, UserFolder), LordsFolder).FileFullPath;
        return Path.Combine(lords, Campaign.Current.UniqueGameId);
    }

    private static bool IsWithLord(Hero offerer, Hero other) =>
        offerer == Hero.MainHero && other is not null && other == Hero.OneToOneConversationHero;

    private static string Describe(Barterable goods)
    {
        var name = PlainText.From(goods.Name.ToString());
        return goods.MaxAmount > 1 ? $"{name}: {goods.CurrentAmount}" : name;
    }

    private void OnBarterAccepted(Hero offerer, Hero other, List<Barterable> goods)
    {
        if (IsWithLord(offerer, other))
        {
            var sides = goods.ToLookup(item => item.OriginalOwner == other, Describe);
            _outcomes.Enqueue(BarterOutcome.Agreed(sides[false].ToList(), sides[true].ToList()));
        }
    }

    private void OnBarterCanceled(Hero offerer, Hero other, List<Barterable> goods)
    {
        if (IsWithLord(offerer, other))
        {
            _outcomes.Enqueue(BarterOutcome.Failed);
        }
    }
}

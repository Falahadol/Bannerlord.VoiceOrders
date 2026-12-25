using System.Collections.Generic;
using System.IO;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Bannerlord.VoiceOrders;

internal sealed class LordMeetings
{
    private const string UserFolder = "VoiceOrders";
    private const string LordsFolder = "Lords";

    private readonly Queue<string> _outcomes = new();
    private CampaignMeetings? _meetings;

    private LordMeetings()
    {
    }

    public static LordMeetings? Current { get; private set; }

    private CampaignMeetings Meetings => _meetings ??= new CampaignMeetings(FindFolder(), GameLog.Show);

    public static LordMeetings FollowNewCampaign()
    {
        var current = new LordMeetings();
        CampaignEvents.OnBarterAcceptedEvent.AddNonSerializedListener(current, current.OnBarterAccepted);
        CampaignEvents.OnBarterCanceledEvent.AddNonSerializedListener(current, current.OnBarterCanceled);
        CampaignEvents.OnGameLoadedEvent.AddNonSerializedListener(current, _ => current.Meetings.Load(MBSaveLoad.ActiveSaveSlotName, CampaignTime.Now.ToDays));
        CampaignEvents.OnBeforeSaveEvent.AddNonSerializedListener(current, () => current.Meetings.StartSaving(CampaignTime.Now.ToDays));
        CampaignEvents.OnSaveOverEvent.AddNonSerializedListener(current, (isSuccessful, saveName) => current.Meetings.FinishSaving(isSuccessful, saveName));
        Current = current;
        return current;
    }

    public LordMemory OpenMemory(Hero lord)
    {
        _outcomes.Clear();
        return OpenArchive(lord.StringId);
    }

    public LordMemory OpenArchive(string id) => Meetings.Open(id, CampaignTime.Now.ToDays);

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

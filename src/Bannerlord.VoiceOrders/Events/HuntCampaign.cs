using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Events;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.Issues;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Bannerlord.VoiceOrders.Events;

internal sealed class HuntCampaign : CampaignBehaviorBase
{
    private const string UserFolder = "VoiceOrders";
    private const string EventsFolder = "Events";
    private const int LeastCustomerRelation = -10;
    private const int FriendRelation = 30;

    private readonly CampaignEventWorld _world;
    private readonly Random _random;
    private EventBookFolder? _folder;
    private EventBook _book = new();
    private readonly EventBriefs _briefs;
    private readonly HuntBattles _battles;

    public HuntCampaign(CampaignEventWorld world, Random random)
    {
        _world = world;
        _random = random;
        _briefs = new EventBriefs(this, world);
        _battles = new HuntBattles(this);
        Hunters = new HuntersOnMap(() => _book);
        Squads = new SquadsOnMap(Hunters);
        Hunt = new PlayerHunt(_book, world, random);
        HuntOnPlayer = new HuntOnPlayer(_book, world, Hunters, random);
        Manhunts = new Manhunts(_book, world, Squads, random);
        Captains = new CaughtCaptains(_book, world, Hunters, HuntOnPlayer);
    }

    public static HuntCampaign? Current { get; private set; }

    public PlayerHunt Hunt { get; private set; }

    public HuntOnPlayer HuntOnPlayer { get; private set; }

    public Manhunts Manhunts { get; private set; }

    public CaughtCaptains Captains { get; private set; }

    public GrudgeBook Grudges => _book.Grudges;

    public HuntersOnMap Hunters { get; }

    public SquadsOnMap Squads { get; }

    private EventBookFolder Folder => _folder ??= new EventBookFolder(FindFolder(), GameLog.Show);

    public static HuntCampaign Follow(CampaignGameStarter starter, LordMeetings meetings, Action<string> record)
    {
        var campaign = new HuntCampaign(new CampaignEventWorld(meetings, record), new Random());
        starter.AddModel<TaleWorlds.CampaignSystem.ComponentInterfaces.EncounterModel>(new PersonalFightModel(campaign.IsPersonalEnemy));
        starter.AddBehavior(campaign);
        Current = campaign;
        return campaign;
    }

    public override void RegisterEvents()
    {
        CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, AddLines);
        CampaignEvents.OnGameLoadedEvent.AddNonSerializedListener(this, _ => Open(Folder.Load(MBSaveLoad.ActiveSaveSlotName, _world.Today)));
        CampaignEvents.OnBeforeSaveEvent.AddNonSerializedListener(this, () => Folder.StartSaving(_book, _world.Today));
        CampaignEvents.OnSaveOverEvent.AddNonSerializedListener(this, (isSuccessful, saveName) => Folder.FinishSaving(isSuccessful, saveName));
        CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, StartDay);
        CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, PassHour);
        _battles.Follow();
    }

    public override void SyncData(IDataStore dataStore)
    {
    }

    public Offer? FindOffer(Hero hero) => IsPossibleCustomer(hero) ? Hunt.FindOffer(hero.StringId, target => IsPossibleTarget(hero, target)) : null;

    public string TellReason(Offer offer) => GrudgeWords.Tell(ReasonsOf(offer), _world.IsFemale(offer.Target));

    public string? DescribeTrouble(Hero hero) => _briefs.DescribeTrouble(hero);

    public IReadOnlyList<string> DescribeKnowledge(Hero hero) => _briefs.DescribeKnowledge(hero);

    public IReadOnlyList<string> DescribeTavern() => _briefs.DescribeTavern();

    public void OnReplied(Hero hero, string reply)
    {
        if (Captains.Find(hero.StringId) is { } captain)
        {
            if (SpokenName.IsIn(reply, _world.NameOf(captain.Customer)))
            {
                Captains.NameCustomer(captain);
            }

            return;
        }

        if (hero.IsLord
            && HuntOnPlayer.Bounty is { IsRumourHeard: true, IsCustomerKnown: false } bounty
            && (HuntOnPlayer.IsCustomer(hero.StringId) ? Admission.IsIn(reply) : hero.GetRelationWithPlayer() >= EventBriefs.FriendlyEnough && SpokenName.IsIn(reply, _world.NameOf(bounty.Customer))))
        {
            HuntOnPlayer.LearnCustomer();
        }
    }

    public void ForgetOrders() => _book.ForgetOrders();

    public bool IsHunted(string person) => Manhunts.FindByTarget(person) is not null || Hunt.IsHuntedByPlayer(person);

    public static string DescribePlaceOf(string person) => CampaignEventWorld.Find(person) switch
    {
        null or { IsAlive: false } => "В живых уже нет.",
        { IsPrisoner: true } prisoner when prisoner.PartyBelongedToAsPrisoner == PartyBase.MainParty => "Пленник уже у того, кого ты нанял.",
        { IsPrisoner: true } => "Говорят, сейчас в плену. Придётся ждать или договариваться с хозяином темницы.",
        { } free when LordFactsReader.TextOrNull(HeroHelper.GetClosestSettlement(free)?.Name) is { } place => $"Искать стоит рядом: {place}.",
        _ => "Где сейчас, никто не знает."
    };

    public bool IsPersonalEnemy(PartyBase party) =>
        party is { IsMobile: true, LeaderHero: { } leader } && party.MobileParty.Army is null && (Hunt.IsHuntedByPlayer(leader.StringId) || IsEnemyWithoutWar(leader));

    public bool CanAttack(Hero hero) =>
        PlayerEncounter.Current is not null
        && PlayerEncounter.EncounteredParty is { MapEvent: null } party
        && party.LeaderHero == hero
        && IsPersonalEnemy(party)
        && hero.MapFaction != Hero.MainHero.MapFaction
        && !hero.MapFaction.NotAttackableByPlayerUntilTime.IsFuture
        && Hero.MainHero.CurrentSettlement is null
        && MobileParty.MainParty.Army is null;

    public string AccusePlayer(string holder) =>
        FindReasons(holder, PlayerHunt.Player) is { Count: > 0 } reasons ? GrudgeWords.Accuse(reasons, Hero.MainHero.IsFemale, _world.IsFemale(holder)) : "Ты знаешь за что.";

    public bool IsPossibleBountyCustomer(Hero hero) => Hunters.CanOrder(hero.StringId);

    public bool IsPossibleCustomer(Hero hero) =>
        hero is { IsLord: true, IsAlive: true, IsPrisoner: false, IsChild: false, Clan: not null }
        && hero.Clan != Clan.PlayerClan
        && !hero.MapFaction.IsAtWarWith(Hero.MainHero.MapFaction)
        && hero.GetRelationWithPlayer() >= LeastCustomerRelation
        && !Campaign.Current.QuestManager.Quests.Any(quest => quest is LordWantsRivalCapturedIssueBehavior.LordWantsRivalCapturedIssueQuest { IsOngoing: true });

    public bool IsPossibleTarget(Hero customer, Hero target) =>
        target is { IsLord: true, IsAlive: true, IsPrisoner: false, IsChild: false, PartyBelongedTo: not null, Clan: not null, IsKingdomLeader: false }
        && target.PartyBelongedTo.LeaderHero == target
        && target.Clan != Clan.PlayerClan
        && target.Clan != customer.Clan
        && target.MapFaction != Hero.MainHero.MapFaction
        && target.GetRelationWithPlayer() < FriendRelation;

    private IReadOnlyList<Grudge> ReasonsOf(Offer offer) => FindReasons(offer.Customer, offer.Target);

    public IReadOnlyList<Grudge> FindReasons(string holder, string offender) => _book.Grudges.Between(holder, offender, _world.Today);

    public bool IsEnemyWithoutWar(Hero hero) => IsInFeud(hero) || IsRiding(hero);

    private bool IsInFeud(Hero hero) => HuntOnPlayer.IsKnownCustomer(hero.StringId) && !hero.MapFaction.IsAtWarWith(Hero.MainHero.MapFaction);

    private bool IsRiding(Hero hero) => HuntOnPlayer.IsRider(hero.StringId) && !hero.MapFaction.IsAtWarWith(Hero.MainHero.MapFaction);

    private bool IsPossibleTarget(Hero customer, string target) => CampaignEventWorld.Find(target) is { } hero && IsPossibleTarget(customer, hero);

    private static string FindFolder()
    {
        var events = new PlatformFilePath(new PlatformDirectoryPath(PlatformFileType.User, UserFolder), EventsFolder).FileFullPath;
        return Path.Combine(events, Campaign.Current.UniqueGameId);
    }

    private void Open(EventBook book)
    {
        _book = book;
        Hunt = new PlayerHunt(book, _world, _random);
        HuntOnPlayer = new HuntOnPlayer(book, _world, Hunters, _random);
        Manhunts = new Manhunts(book, _world, Squads, _random);
        Captains = new CaughtCaptains(book, _world, Hunters, HuntOnPlayer);
    }

    private void AddLines(CampaignGameStarter starter)
    {
        var lines = new EventLines(starter);
        new ContractTalk(this, _world).AddTo(lines);
        new CaptainTalk(this, _world).AddTo(lines);
        new RiderTalk(this, _world).AddTo(lines);
        new SquadTalk(this, _world).AddTo(lines);
        new OrderTalk(this, _world).AddTo(lines);
        LordRiders.ReleaseForgotten(HuntOnPlayer.Bounty?.Rider);
    }

    private void StartDay()
    {
        Hunt.StartDay();
        HuntOnPlayer.StartDay();
        Manhunts.StartDay();
    }

    private void PassHour()
    {
        Hunters.PassHour(HuntOnPlayer, Captains);
        Squads.PassHour(Manhunts);
    }
}

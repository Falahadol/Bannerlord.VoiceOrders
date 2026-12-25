using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Events;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Issues;
using TaleWorlds.CampaignSystem.MapEvents;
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

    public HuntCampaign(CampaignEventWorld world, Random random)
    {
        _world = world;
        _random = random;
        Hunt = new PlayerHunt(_book, world, random);
    }

    public static HuntCampaign? Current { get; private set; }

    public PlayerHunt Hunt { get; private set; }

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
        CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, starter => new ContractTalk(this, _world).AddTo(starter));
        CampaignEvents.OnGameLoadedEvent.AddNonSerializedListener(this, _ => Open(Folder.Load(MBSaveLoad.ActiveSaveSlotName, _world.Today)));
        CampaignEvents.OnBeforeSaveEvent.AddNonSerializedListener(this, () => Folder.StartSaving(_book, _world.Today));
        CampaignEvents.OnSaveOverEvent.AddNonSerializedListener(this, (isSuccessful, saveName) => Folder.FinishSaving(isSuccessful, saveName));
        CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, () => Hunt.StartDay());
        CampaignEvents.HeroPrisonerTaken.AddNonSerializedListener(this, OnPrisonerTaken);
        CampaignEvents.HeroPrisonerReleased.AddNonSerializedListener(this, (prisoner, _, _, detail, _) => OnPrisonerReleased(prisoner, detail));
        CampaignEvents.MapEventEnded.AddNonSerializedListener(this, OnBattleEnded);
        CampaignEvents.HeroKilledEvent.AddNonSerializedListener(this, (victim, killer, detail, _) => OnKilled(victim, killer, detail));
        CampaignEvents.VillageLooted.AddNonSerializedListener(this, village => GrudgeWatch.OnVillageLooted(_book.Grudges, village));
    }

    public override void SyncData(IDataStore dataStore)
    {
    }

    public Offer? FindOffer(Hero hero) => IsPossibleCustomer(hero) ? Hunt.FindOffer(hero.StringId, target => IsPossibleTarget(hero, target)) : null;

    public string TellReason(Offer offer) => GrudgeWords.Tell(ReasonsOf(offer), _world.IsFemale(offer.Target));

    public string? DescribeTrouble(Hero hero)
    {
        if (FindOffer(hero) is { } offer)
        {
            return $"ты хочешь получить этого человека пленником: {_world.NameOf(offer.Target)}. {GrudgeWords.Remind(ReasonsOf(offer), _world.IsFemale(offer.Target))} Собеседнику можешь предложить эту работу за {offer.Price} динаров, пусть спросит подробнее";
        }

        if (Hunt.Contract is not { } contract)
        {
            return null;
        }

        if (Hunt.IsCustomer(hero.StringId))
        {
            return $"собеседник взялся привезти тебе пленника: {_world.NameOf(contract.Target)}. Дней осталось: {Math.Max(0, (int)(contract.LastDay - _world.Today))}. {DescribePlaceOf(contract.Target)}";
        }

        return Hunt.IsHuntedByPlayer(hero.StringId) && contract.IsCustomerNamed ? $"за твою голову платит {_world.NameOf(contract.Customer)}, и ты об этом знаешь" : null;
    }

    public static string DescribePlaceOf(string person) => CampaignEventWorld.Find(person) switch
    {
        null or { IsAlive: false } => "В живых уже нет.",
        { IsPrisoner: true } prisoner when prisoner.PartyBelongedToAsPrisoner == PartyBase.MainParty => "Пленник уже у того, кого ты нанял.",
        { IsPrisoner: true } => "Говорят, сейчас в плену. Придётся ждать или договариваться с хозяином темницы.",
        { } free when LordFactsReader.TextOrNull(HeroHelper.GetClosestSettlement(free)?.Name) is { } place => $"Искать стоит рядом: {place}.",
        _ => "Где сейчас, никто не знает."
    };

    public bool IsPersonalEnemy(PartyBase party) =>
        party is { IsMobile: true, LeaderHero: { } leader } && party.MobileParty.Army is null && Hunt.IsHuntedByPlayer(leader.StringId);

    public string StartTrial(Hero customer, Hero target)
    {
        GrudgeWatch.Add(_book.Grudges, customer, target, GrudgeCause.Captivity, "", Grudge.Heavy);
        return FindOffer(customer) is null
            ? $"{customer.Name} has a grudge against {target.Name} now, but offers no work: too soon, too poor or an enemy."
            : $"{customer.Name} ({customer.LastKnownClosestSettlement?.Name}) will pay for {target.Name} ({target.LastKnownClosestSettlement?.Name}). Go and talk.";
    }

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

    private IReadOnlyList<Grudge> ReasonsOf(Offer offer) => _book.Grudges.Between(offer.Customer, offer.Target, _world.Today);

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
    }

    private void OnPrisonerTaken(PartyBase captor, Hero prisoner)
    {
        if (captor == PartyBase.MainParty && Hunt.IsHuntedByPlayer(prisoner.StringId))
        {
            Hunt.OnTargetCaptured();
        }
        else
        {
            GrudgeWatch.OnPrisonerTaken(_book.Grudges, captor, prisoner);
        }
    }

    private void OnPrisonerReleased(Hero prisoner, EndCaptivityDetail detail)
    {
        if (!Hunt.IsHuntedByPlayer(prisoner.StringId))
        {
            return;
        }

        if (detail is EndCaptivityDetail.ReleasedByChoice or EndCaptivityDetail.Ransom)
        {
            Hunt.OnTargetReleasedByPlayer();
        }
        else if (detail != EndCaptivityDetail.Death)
        {
            Hunt.OnTargetEscaped();
        }
    }

    private void OnBattleEnded(MapEvent battle)
    {
        if (!battle.IsPlayerMapEvent || Hunt.Contract is not { } contract || !battle.PartiesOnSide(battle.PlayerSide.GetOppositeSide()).Any(party => GrudgeWatch.FindLord(party.Party)?.StringId == contract.Target))
        {
            GrudgeWatch.OnBattleEnded(_book.Grudges, battle);
            return;
        }

        TakeInfluenceBack(battle);
        if (battle.WinningSide == battle.PlayerSide)
        {
            Hunt.OnTargetBeaten();
        }
        else if (battle.HasWinner)
        {
            Hunt.OnPlayerBeaten();
        }
    }

    private static void TakeInfluenceBack(MapEvent battle)
    {
        var gained = battle.PartiesOnSide(battle.PlayerSide).Where(party => party.Party == PartyBase.MainParty).Sum(party => party.GainedInfluence);
        if (gained > 0 && Clan.PlayerClan.Kingdom is not null)
        {
            ChangeClanInfluenceAction.Apply(Clan.PlayerClan, -gained);
        }
    }

    private void OnKilled(Hero victim, Hero? killer, KillCharacterAction.KillCharacterActionDetail detail)
    {
        GrudgeWatch.OnKilled(_book.Grudges, victim, killer, detail);
        if (Hunt.IsHuntedByPlayer(victim.StringId))
        {
            Hunt.OnTargetDied(killer == Hero.MainHero);
        }
        else if (Hunt.IsCustomer(victim.StringId))
        {
            Hunt.OnCustomerDied();
        }

        Hunt.Forget(victim.StringId);
    }
}

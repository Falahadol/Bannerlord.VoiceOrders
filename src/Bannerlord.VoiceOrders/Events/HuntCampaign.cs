using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Events;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Encounters;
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
    private bool _isCaptainInBattle;

    public HuntCampaign(CampaignEventWorld world, Random random)
    {
        _world = world;
        _random = random;
        Hunters = new HuntersOnMap(() => _book);
        Hunt = new PlayerHunt(_book, world, random);
        HuntOnPlayer = new HuntOnPlayer(_book, world, Hunters, random);
    }

    public static HuntCampaign? Current { get; private set; }

    public PlayerHunt Hunt { get; private set; }

    public HuntOnPlayer HuntOnPlayer { get; private set; }

    public HuntersOnMap Hunters { get; }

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
        CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, () => Hunters.PassHour(HuntOnPlayer));
        CampaignEvents.MapEventStarted.AddNonSerializedListener(this, (_, attacker, defender) => OnBattleStarted(attacker, defender));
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

        if (DescribeBounty(hero) is { } bounty)
        {
            return bounty;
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
        party is { IsMobile: true, LeaderHero: { } leader } && party.MobileParty.Army is null && (Hunt.IsHuntedByPlayer(leader.StringId) || IsInFeud(leader));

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

    public string StartTrialBounty(Hero customer)
    {
        if (HuntOnPlayer.Bounty is not null)
        {
            return "The hunt is already on.";
        }

        GrudgeWatch.Add(_book.Grudges, customer, Hero.MainHero, GrudgeCause.Captivity, "", Grudge.Heavy);
        HuntOnPlayer.StartNow(customer.StringId);
        return HuntOnPlayer.Bounty?.Captain is { } captain
            ? $"{customer.Name} pays for your head. {_world.NameOf(captain)} is on the way."
            : "The hunters could not be sent.";
    }

    public string StartTrial(Hero customer, Hero target)
    {
        GrudgeWatch.Add(_book.Grudges, customer, target, GrudgeCause.Captivity, "", Grudge.Heavy);
        return FindOffer(customer) is null
            ? $"{customer.Name} has a grudge against {target.Name} now, but offers no work: too soon, too poor or an enemy."
            : $"{customer.Name} ({customer.LastKnownClosestSettlement?.Name}) will pay for {target.Name} ({target.LastKnownClosestSettlement?.Name}). Go and talk.";
    }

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

    private IReadOnlyList<Grudge> FindReasons(string holder, string offender) => _book.Grudges.Between(holder, offender, _world.Today);

    private bool IsInFeud(Hero hero) => HuntOnPlayer.IsKnownCustomer(hero.StringId) && !hero.MapFaction.IsAtWarWith(Hero.MainHero.MapFaction);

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
    }

    private void AddLines(CampaignGameStarter starter)
    {
        var lines = new EventLines(starter);
        new ContractTalk(this, _world).AddTo(lines);
        new CaptainTalk(this, _world).AddTo(lines);
    }

    private void StartDay()
    {
        Hunt.StartDay();
        HuntOnPlayer.StartDay();
    }

    private string? DescribeBounty(Hero hero)
    {
        if (HuntOnPlayer.Bounty is not { } bounty)
        {
            return null;
        }

        if (HuntOnPlayer.IsCaptain(hero.StringId))
        {
            return $"ты охотник за головами, и тебе платят {bounty.Price} динаров, чтобы привезти собеседника. Платит {_world.NameOf(bounty.Customer)}";
        }

        if (HuntOnPlayer.IsCustomer(hero.StringId))
        {
            return $"ты платишь {bounty.Price} динаров за голову собеседника. {GrudgeWords.RemindOfPlayer(FindReasons(hero.StringId, PlayerHunt.Player), Hero.MainHero.IsFemale)} Сам об этом не заговаривай, но если собеседник обвинит тебя, выбери этот ответ из списка";
        }

        return hero.IsLord && bounty is { IsRumourHeard: true, IsCustomerKnown: false } ? $"ходит слух, что за голову собеседника назначили {bounty.Price} динаров. Спросит, кто платит, выбери этот ответ из списка" : null;
    }

    private void OnBattleStarted(PartyBase attacker, PartyBase defender) =>
        _isCaptainInBattle = (attacker == PartyBase.MainParty && IsCaptainOf(defender)) || (defender == PartyBase.MainParty && IsCaptainOf(attacker)) || (_isCaptainInBattle && MapEvent.PlayerMapEvent is not null);

    private bool IsCaptainOf(PartyBase party) => party.LeaderHero is { } leader && HuntOnPlayer.IsCaptain(leader.StringId);

    private void OnPrisonerTaken(PartyBase captor, Hero prisoner)
    {
        if (prisoner == Hero.MainHero)
        {
            HuntOnPlayer.OnPlayerCaptured(captor.LeaderHero?.StringId ?? "");
            return;
        }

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
        if (prisoner == Hero.MainHero)
        {
            HuntOnPlayer.OnPlayerFree();
        }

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
        if (battle.IsPlayerMapEvent && EndHuntersBattle(battle))
        {
            return;
        }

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

    private bool EndHuntersBattle(MapEvent battle)
    {
        var isWon = battle.HasWinner && battle.WinningSide == battle.PlayerSide;
        if (_isCaptainInBattle)
        {
            _isCaptainInBattle = false;
            TakeInfluenceBack(battle);
            if (isWon && HuntOnPlayer.Bounty?.Captain is { } id && CampaignEventWorld.Find(id) is { IsAlive: true, PartyBelongedTo: null })
            {
                HuntOnPlayer.OnCaptainBeaten();
            }

            return true;
        }

        if (battle.PartiesOnSide(battle.PlayerSide.GetOppositeSide()).Select(party => GrudgeWatch.FindLord(party.Party)).FirstOrDefault(lord => lord is not null && IsInFeud(lord)) is null)
        {
            return false;
        }

        TakeInfluenceBack(battle);
        if (isWon)
        {
            HuntOnPlayer.OnCustomerBeaten();
        }

        return true;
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

        HuntOnPlayer.OnDied(victim.StringId);
        Hunt.Forget(victim.StringId);
    }
}

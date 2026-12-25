using System;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Events;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace Bannerlord.VoiceOrders.Events;

internal sealed class HuntersOnMap : IHunters
{
    private const int NearestVillagesToSkip = 20;
    private const int VillagesToChooseFrom = 10;
    private const int LeastMen = 8;
    private const int GreatestMen = 250;
    private const int YoungestCaptain = 28;
    private const int OldestCaptain = 46;
    private const int Purse = 300;
    private const int HoursOfTruce = 72;
    private const float NearCustomer = 4f;
    private const float LongestRoadInDays = 3f;

    private readonly Func<EventBook> _book;

    public HuntersOnMap(Func<EventBook> book) => _book = book;

    public bool IsPlayerReachable =>
        !PlayerCaptivity.IsCaptive
        && MobileParty.MainParty is { Army: null, BesiegedSettlement: null, MapEvent: null, IsCurrentlyAtSea: false }
        && MobileParty.MainParty.CurrentSettlement?.SiegeEvent is null;

    public int PlayerCharm => Hero.MainHero.GetSkillValue(DefaultSkills.Charm);

    private static bool IsMapQuiet =>
        Game.Current.GameStateManager.ActiveState is MapState
        && PlayerEncounter.Current is null
        && !Campaign.Current.ConversationManager.IsConversationInProgress;

    public bool CanOrder(string customer) =>
        CampaignEventWorld.Find(customer) is { IsLord: true, IsPrisoner: false, IsChild: false, Clan: { HasBloodFeudWithPlayer: false } } && IsStillEnemy(customer);

    public bool IsStillEnemy(string customer) =>
        CampaignEventWorld.Find(customer) is { IsAlive: true, Clan: not null } hero && hero.Clan != Clan.PlayerClan && hero.MapFaction != Hero.MainHero.MapFaction;

    public string? Send(string customer, double strength)
    {
        if (CampaignEventWorld.Find(customer) is not { IsPrisoner: false, Culture.DefaultPartyTemplate: { } template } lord
            || FindClan(lord) is not { } clan
            || FindStart() is not { } start)
        {
            return null;
        }

        var best = template.Stacks.Select(stack => stack.Character).OrderByDescending(troop => troop.Level).First();
        var captain = HeroCreator.CreateSpecialHero(best, start, clan, null, MBRandom.RandomInt(YoungestCaptain, OldestCaptain));
        captain.SetNewOccupation(Occupation.Special);
        captain.HiddenInEncyclopedia = true;
        captain.ChangeState(Hero.CharacterStates.Active);

        var name = new TextObject("{=!}{CAPTAIN}: охотники за головами").SetTextVariable("CAPTAIN", captain.Name);
        var party = CustomPartyComponent.CreateCustomPartyWithTroopRoster(start.GatePosition, 1f, start, name, clan, TroopRoster.CreateDummyTroopRoster(), TroopRoster.CreateDummyTroopRoster(), captain);
        Fill(party, template, strength);
        AddHeroToPartyAction.Apply(captain, party, false);
        party.ChangePartyLeader(captain);
        party.InitializePartyTrade(Purse);
        party.SetPartyUsedByQuest(true);
        party.IgnoreByOtherPartiesTill(CampaignTime.Never);
        party.Ai.SetDoNotMakeNewDecisions(true);
        party.Party.SetVisualAsDirty();
        Chase(party);
        return captain.StringId;
    }

    public void Dismiss(string captain)
    {
        _book().Leaving.Add(captain);
        if (CampaignEventWorld.Find(captain)?.PartyBelongedTo is { IsActive: true } party && party.LeaderHero.StringId == captain)
        {
            party.Ai.SetDoNotAttackMainParty(HoursOfTruce);
            party.SetMovePatrolAroundSettlement(party.HomeSettlement, MobileParty.NavigationType.Default, false);
        }
    }

    public bool IsLeaving(Hero hero) => _book().Leaving.Contains(hero.StringId);

    public void Kill(string captain)
    {
        if (CampaignEventWorld.Find(captain) is not { IsAlive: true } hero)
        {
            return;
        }

        if (Campaign.Current.ConversationManager.IsConversationInProgress)
        {
            Campaign.Current.ConversationManager.ConversationEndOneShot += () => KillCharacterAction.ApplyByMurder(hero, Hero.MainHero);
        }
        else
        {
            KillCharacterAction.ApplyByMurder(hero, Hero.MainHero);
        }
    }

    public void PassHour(HuntOnPlayer hunt)
    {
        RemoveLeaving();
        if (hunt.Bounty is not { Captain: { } captainId } bounty)
        {
            return;
        }

        if (CampaignEventWorld.Find(captainId) is not { IsAlive: true } captain)
        {
            hunt.OnCaptainLost();
            return;
        }

        switch (bounty.State)
        {
            case BountyState.CaptainBeaten when IsMapQuiet && !PlayerCaptivity.IsCaptive && MobileParty.MainParty.CurrentSettlement is null:
                TalkTo(captain);
                break;
            case BountyState.Chasing when captain.PartyBelongedTo is not { IsActive: true }:
                hunt.OnCaptainLost();
                Dismiss(captainId);
                break;
            case BountyState.Chasing when captain.PartyBelongedTo.MapEvent is null:
                Chase(captain.PartyBelongedTo);
                break;
            case BountyState.PlayerCaptured:
                BringToCustomer(hunt, bounty, captain);
                break;
        }
    }

    private static void TalkTo(Hero hero) =>
        CampaignMapConversation.OpenConversation(new ConversationCharacterData(CharacterObject.PlayerCharacter, PartyBase.MainParty), new ConversationCharacterData(hero.CharacterObject, null, true, true));

    private static void BringToCustomer(HuntOnPlayer hunt, Bounty bounty, Hero captain)
    {
        if (!PlayerCaptivity.IsCaptive || captain.PartyBelongedTo is not { IsActive: true } party || PlayerCaptivity.CaptorParty != party.Party)
        {
            hunt.OnPlayerFree();
            return;
        }

        if (CampaignEventWorld.Find(bounty.Customer) is not { IsAlive: true, IsPrisoner: false } customer)
        {
            hunt.OnCustomerGone();
            return;
        }

        var home = customer.HomeSettlement ?? party.HomeSettlement;
        if (party.Position.Distance(home.GatePosition) < NearCustomer || CampaignTime.Now.ToDays - bounty.StateSince > LongestRoadInDays)
        {
            if (Game.Current.GameStateManager.ActiveState is MapState && !Campaign.Current.ConversationManager.IsConversationInProgress)
            {
                TalkTo(customer);
            }
        }
        else if (party.TargetSettlement != home)
        {
            party.SetMoveGoToSettlement(home, MobileParty.NavigationType.Default, false);
        }
    }

    private void Chase(MobileParty party)
    {
        if (!IsPlayerReachable || MobileParty.MainParty.CurrentSettlement is not null)
        {
            if (party.DefaultBehavior != AiBehavior.PatrolAroundPoint)
            {
                party.SetMovePatrolAroundSettlement(party.HomeSettlement, MobileParty.NavigationType.Default, false);
            }
        }
        else if (party.TargetParty != MobileParty.MainParty)
        {
            party.SetMoveEngageParty(MobileParty.MainParty, MobileParty.NavigationType.Default);
        }
    }

    private void RemoveLeaving()
    {
        if (_book().Leaving.Count == 0 || PlayerEncounter.Current is not null || Campaign.Current.ConversationManager.IsConversationInProgress)
        {
            return;
        }

        foreach (var id in _book().Leaving.ToList())
        {
            var captain = CampaignEventWorld.Find(id);
            if (captain?.PartyBelongedTo is { MapEvent: not null } or { IsVisible: true })
            {
                continue;
            }

            _book().Leaving.Remove(id);
            if (captain is not { IsAlive: true })
            {
                continue;
            }

            if (captain.PartyBelongedTo is { IsActive: true } party && party.LeaderHero == captain)
            {
                DestroyPartyAction.Apply(null, party);
            }

            KillCharacterAction.ApplyByRemove(captain);
        }
    }

    private static void Fill(MobileParty party, PartyTemplateObject template, double strength)
    {
        var men = Math.Max(LeastMen, MobileParty.MainParty.MemberRoster.TotalHealthyCount);
        MobilePartyHelper.FillPartyManuallyAfterCreation(party, template, men);
        var wanted = MobileParty.MainParty.Party.CalculateCurrentStrength() * strength;
        var needed = (int)Math.Round(men * wanted / Math.Max(1, party.Party.CalculateCurrentStrength()));
        MobilePartyHelper.FillPartyManuallyAfterCreation(party, template, Math.Max(LeastMen, Math.Min(GreatestMen, needed)));
    }

    private static Clan? FindClan(Hero customer) =>
        Clan.BanditFactions.Where(clan => !clan.IsEliminated).OrderByDescending(clan => clan.Culture == customer.Culture).FirstOrDefault();

    private static Settlement? FindStart()
    {
        var villages = Settlement.All
            .Where(settlement => settlement.IsVillage)
            .OrderBy(village => village.GatePosition.DistanceSquared(MobileParty.MainParty.Position))
            .Skip(NearestVillagesToSkip)
            .Take(VillagesToChooseFrom)
            .ToList();
        return villages.Count == 0 ? null : villages[MBRandom.RandomInt(villages.Count)];
    }
}

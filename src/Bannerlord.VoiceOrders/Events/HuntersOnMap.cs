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
    private const int HoursOfTruce = 72;
    private const float NearCustomer = 4f;
    private const float LongestRoadInDays = 3f;

    private readonly Func<EventBook> _book;

    public HuntersOnMap(Func<EventBook> book) => _book = book;

    public bool IsPlayerReachable =>
        !PlayerCaptivity.IsCaptive
        && MobileParty.MainParty is { Army: null, BesiegedSettlement: null, MapEvent: null, IsCurrentlyAtSea: false }
        && MobileParty.MainParty.CurrentSettlement?.SiegeEvent is null;

    public bool IsPlayerFree => Clan.PlayerClan.Kingdom is null;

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
        if (CampaignEventWorld.Find(customer) is not { IsPrisoner: false } lord || HunterSquad.Gather(lord, MobileParty.MainParty, strength, NearestVillagesToSkip) is not { } captain)
        {
            return null;
        }

        Chase(captain.PartyBelongedTo);
        return captain.StringId;
    }

    public string? FindRider(string customer) => LordRiders.Find(customer);

    public void Ride(string lord) => LordRiders.Ride(lord);

    public void StopRiding(string lord) => LordRiders.Stop(lord);

    public static void AfterTalk(Action action)
    {
        if (Campaign.Current.ConversationManager.IsConversationInProgress)
        {
            Campaign.Current.ConversationManager.ConversationEndOneShot += action;
        }
        else
        {
            action();
        }
    }

    public void Bind(string captain)
    {
        if (CampaignEventWorld.Find(captain) is { IsAlive: true } hero)
        {
            AfterTalk(() => TakePrisonerAction.Apply(PartyBase.MainParty, hero));
        }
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
        if (CampaignEventWorld.Find(captain) is { IsAlive: true } hero)
        {
            AfterTalk(() => KillCharacterAction.ApplyByMurder(hero, Hero.MainHero));
        }
    }

    public void PassHour(HuntOnPlayer hunt, CaughtCaptains captains)
    {
        RemoveLeaving();
        TalkToWaiting(captains);
        if (hunt.Bounty is { Rider: { } rider } && !LordRiders.Lead(rider))
        {
            hunt.EndRide();
        }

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

    private static void TalkToWaiting(CaughtCaptains captains)
    {
        if (captains.Waiting is not { } waiting || !IsMapQuiet || PlayerCaptivity.IsCaptive || MobileParty.MainParty.CurrentSettlement is not null)
        {
            return;
        }

        if (CampaignEventWorld.Find(waiting.Person) is { IsAlive: true } captain)
        {
            TalkTo(captain);
        }
        else
        {
            captains.OnDied(waiting.Person);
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
            HunterSquad.Patrol(party, party.HomeSettlement);
        }
        else
        {
            HunterSquad.Engage(party, MobileParty.MainParty);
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

            if (captain.IsPrisoner)
            {
                EndCaptivityAction.ApplyByReleasedByChoice(captain, Hero.MainHero);
            }

            KillCharacterAction.ApplyByRemove(captain);
        }
    }
}

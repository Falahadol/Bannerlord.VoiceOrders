using System;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace Bannerlord.VoiceOrders.Events;

internal sealed class SquadsOnMap : ISquads
{
    private const int NearestVillagesToSkip = 6;
    private const float NearCustomer = 4f;

    private readonly HuntersOnMap _hunters;

    public SquadsOnMap(HuntersOnMap hunters) => _hunters = hunters;

    public static MobileParty? FindPartyOf(string person) =>
        CampaignEventWorld.Find(person) is { IsAlive: true, IsPrisoner: false, PartyBelongedTo: { IsActive: true } party } hero && party.LeaderHero == hero ? party : null;

    public bool CanHunt(string customer, string target) =>
        CampaignEventWorld.Find(customer) is { IsAlive: true, IsPrisoner: false, IsChild: false, Clan: not null } lord
        && (lord == Hero.MainHero || lord.IsLord)
        && FindPartyOf(target) is { IsLordParty: true, IsCurrentlyUsedByAQuest: false, IsCurrentlyAtSea: false }
        && CampaignEventWorld.Find(target) is { IsKingdomLeader: false, Clan: not null } prey
        && prey.Clan != lord.Clan
        && prey.Clan != Clan.PlayerClan
        && (lord == Hero.MainHero ? prey.MapFaction != lord.MapFaction : !prey.MapFaction.IsAtWarWith(lord.MapFaction));

    public string? SendAfter(string customer, string target, double strength)
    {
        if (CampaignEventWorld.Find(customer) is not { } lord || FindPartyOf(target) is not { } prey || HunterSquad.Gather(lord, prey, strength, NearestVillagesToSkip) is not { } captain)
        {
            return null;
        }

        Chase(captain.PartyBelongedTo, prey);
        return captain.StringId;
    }

    public void Dismiss(string captain) => _hunters.Dismiss(captain);

    public void HandOver(string prisoner, string customer)
    {
        if (CampaignEventWorld.Find(prisoner) is not { IsPrisoner: true, PartyBelongedToAsPrisoner: { } from } captive || CampaignEventWorld.Find(customer) is not { } lord)
        {
            return;
        }

        if (FindPrison(lord) is { } prison)
        {
            TransferPrisonerAction.Apply(captive.CharacterObject, from, prison);
        }
        else
        {
            EndCaptivityAction.ApplyByReleasedByChoice(captive, lord);
        }
    }

    public void Release(string prisoner)
    {
        if (CampaignEventWorld.Find(prisoner) is { IsPrisoner: true } captive)
        {
            HuntersOnMap.AfterTalk(() => EndCaptivityAction.ApplyByReleasedByChoice(captive, Hero.MainHero));
        }
    }

    public void PassHour(Manhunts hunts)
    {
        foreach (var hunt in hunts.All.Where(hunt => hunt.Captain is not null).ToList())
        {
            if (CampaignEventWorld.Find(hunt.Captain!) is not { IsAlive: true } captain)
            {
                hunts.OnDied(hunt.Captain!);
            }
            else if (captain.PartyBelongedTo is not { IsActive: true } party)
            {
                hunts.OnCaptainBeaten(hunt, false);
            }
            else if (party.MapEvent is null)
            {
                Lead(hunts, hunt, party);
            }
        }
    }

    private static void Lead(Manhunts hunts, Manhunt hunt, MobileParty party)
    {
        if (hunt.State == ManhuntState.Chasing)
        {
            if (FindPartyOf(hunt.Target) is { } prey)
            {
                Chase(party, prey);
            }
            else
            {
                hunts.OnTargetGone(hunt);
            }

            return;
        }

        if (CampaignEventWorld.Find(hunt.Target)?.PartyBelongedToAsPrisoner != party.Party)
        {
            hunts.OnTargetFree(hunt.Target);
        }
        else if (hunt.IsByPlayer)
        {
            BringToPlayer(party);
        }
        else if (CampaignEventWorld.Find(hunt.Customer) is { } customer)
        {
            var home = customer.HomeSettlement ?? party.HomeSettlement;
            if (party.Position.Distance(home.GatePosition) < NearCustomer)
            {
                hunts.Deliver(hunt);
            }
            else
            {
                HunterSquad.GoTo(party, home);
            }
        }
    }

    private static void BringToPlayer(MobileParty party)
    {
        if (MobileParty.MainParty.CurrentSettlement is { } settlement)
        {
            HunterSquad.Patrol(party, settlement);
        }
        else if (!PlayerCaptivity.IsCaptive && MobileParty.MainParty.MapEvent is null)
        {
            HunterSquad.Engage(party, MobileParty.MainParty);
        }
    }

    private static void Chase(MobileParty party, MobileParty prey)
    {
        if (prey.CurrentSettlement is { } settlement)
        {
            HunterSquad.Patrol(party, settlement);
        }
        else if (prey.Army is not null || prey.MapEvent is not null || prey.BesiegedSettlement is not null)
        {
            HunterSquad.Patrol(party, party.HomeSettlement);
        }
        else
        {
            HunterSquad.Engage(party, prey);
        }
    }

    private static PartyBase? FindPrison(Hero customer) =>
        customer == Hero.MainHero
            ? PartyBase.MainParty
            : customer.HomeSettlement is { IsFortification: true, SiegeEvent: null } home && home.OwnerClan == customer.Clan
                ? home.Party
                : customer.PartyBelongedTo is { IsActive: true, MapEvent: null } party && party.LeaderHero == customer ? party.Party : null;
}

using System;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.Party;

namespace Bannerlord.VoiceOrders.Events;

internal static class LordRiders
{
    private const int LeastRelation = -30;
    private const int GreatestRelation = 10;
    private const int HoursOfRide = 36;
    private const int HoursOfTruce = 72;
    private const int WealthyLord = 50000;
    private const double WeakestShare = 0.7;
    private const double StrongestShare = 1.2;

    public static string? Find(string customer)
    {
        var strength = MobileParty.MainParty.Party.CalculateCurrentStrength();
        return CampaignEventWorld.Find(customer) is not { } payer
            ? null
            : Hero.AllAliveHeroes
                .Where(lord => lord != payer && IsPossible(lord) && IsMatch(lord.PartyBelongedTo.Party.CalculateCurrentStrength() / Math.Max(1, strength)))
                .OrderByDescending(lord => Rate(lord, payer))
                .FirstOrDefault()?.StringId;
    }

    public static void Ride(string lord)
    {
        if (SquadsOnMap.FindPartyOf(lord) is { } party)
        {
            party.SetPartyUsedByQuest(true);
            party.Ai.SetDoNotMakeNewDecisions(true);
            Follow(party);
        }
    }

    public static bool Lead(string lord)
    {
        if (SquadsOnMap.FindPartyOf(lord) is not { Army: null } party || party.MapFaction.IsAtWarWith(MobileParty.MainParty.MapFaction))
        {
            return false;
        }

        if (party.MapEvent is null && PlayerEncounter.Current is null)
        {
            Follow(party);
        }

        return true;
    }

    public static void Stop(string lord)
    {
        if (SquadsOnMap.FindPartyOf(lord) is { } party)
        {
            Free(party);
        }
    }

    public static void ReleaseForgotten(string? rider)
    {
        foreach (var party in MobileParty.All.Where(party => party.IsLordParty && party.IsCurrentlyUsedByAQuest && party.Ai.DoNotMakeNewDecisions && party.TargetParty == MobileParty.MainParty && party.LeaderHero?.StringId != rider).ToList())
        {
            Free(party);
        }
    }

    private static void Free(MobileParty party)
    {
        party.Ai.SetDoNotMakeNewDecisions(false);
        party.SetPartyUsedByQuest(false);
        party.Ai.SetDoNotAttackMainParty(HoursOfTruce);
        party.Ai.RethinkAtNextHourlyTick = true;
        if (party.MapEvent is null)
        {
            party.SetMoveModeHold();
        }
    }

    private static void Follow(MobileParty party)
    {
        if (MobileParty.MainParty.CurrentSettlement is { } settlement)
        {
            HunterSquad.Patrol(party, settlement);
        }
        else if (MobileParty.MainParty.MapEvent is null)
        {
            HunterSquad.Engage(party, MobileParty.MainParty);
        }
    }

    private static bool IsPossible(Hero lord) =>
        lord is { IsLord: true, IsPrisoner: false, IsKingdomLeader: false, Clan: not null, PartyBelongedTo: { IsLordParty: true, IsActive: true, Army: null, MapEvent: null, BesiegedSettlement: null, IsCurrentlyUsedByAQuest: false, IsCurrentlyAtSea: false } party }
        && party.LeaderHero == lord
        && party.CurrentSettlement?.SiegeEvent is null
        && lord.Clan != Clan.PlayerClan
        && !lord.MapFaction.IsAtWarWith(Hero.MainHero.MapFaction)
        && lord.GetRelationWithPlayer() is >= LeastRelation and <= GreatestRelation
        && !(lord.GetTraitLevel(DefaultTraits.Honor) > 0 && lord.GetTraitLevel(DefaultTraits.Mercy) > 0)
        && party.Position.Distance(MobileParty.MainParty.Position) < party.Speed * HoursOfRide;

    private static bool IsMatch(double share) => share is >= WeakestShare and <= StrongestShare;

    private static double Rate(Hero lord, Hero payer) =>
        (1 - Math.Min(1, lord.Gold / (double)WealthyLord))
        + (lord.GetRelation(payer) / 100.0)
        - (lord.GetRelationWithPlayer() / 100.0)
        + (lord.GetTraitLevel(DefaultTraits.Valor) * 0.3)
        - (lord.GetTraitLevel(DefaultTraits.Honor) * 0.3);
}

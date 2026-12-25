using System;
using System.Linq;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace Bannerlord.VoiceOrders.Events;

internal static class HunterSquad
{
    private const int LeastMen = 8;
    private const int GreatestMen = 250;
    private const int YoungestCaptain = 28;
    private const int OldestCaptain = 46;
    private const int Purse = 300;
    private const int VillagesToChooseFrom = 10;

    public static Hero? Gather(Hero customer, MobileParty prey, double strength, int villagesToSkip)
    {
        if (customer.Culture?.DefaultPartyTemplate is not { } template || FindClan(customer) is not { } clan || FindStart(prey, villagesToSkip) is not { } start)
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
        Fill(party, template, prey, strength);
        AddHeroToPartyAction.Apply(captain, party, false);
        party.ChangePartyLeader(captain);
        party.InitializePartyTrade(Purse);
        party.SetPartyUsedByQuest(true);
        party.IgnoreByOtherPartiesTill(CampaignTime.Never);
        party.Ai.SetDoNotMakeNewDecisions(true);
        party.Party.SetVisualAsDirty();
        return captain;
    }

    public static void Engage(MobileParty party, MobileParty prey)
    {
        if (party.TargetParty != prey)
        {
            party.SetMoveEngageParty(prey, MobileParty.NavigationType.Default);
        }
    }

    public static void Patrol(MobileParty party, Settlement around)
    {
        if (party.DefaultBehavior != AiBehavior.PatrolAroundPoint || party.TargetSettlement != around)
        {
            party.SetMovePatrolAroundSettlement(around, MobileParty.NavigationType.Default, false);
        }
    }

    public static void GoTo(MobileParty party, Settlement home)
    {
        if (party.TargetSettlement != home || party.DefaultBehavior != AiBehavior.GoToSettlement)
        {
            party.SetMoveGoToSettlement(home, MobileParty.NavigationType.Default, false);
        }
    }

    private static void Fill(MobileParty party, PartyTemplateObject template, MobileParty prey, double strength)
    {
        var men = Math.Max(LeastMen, prey.MemberRoster.TotalHealthyCount);
        MobilePartyHelper.FillPartyManuallyAfterCreation(party, template, men);
        var wanted = prey.Party.CalculateCurrentStrength() * strength;
        var needed = (int)Math.Round(men * wanted / Math.Max(1, party.Party.CalculateCurrentStrength()));
        MobilePartyHelper.FillPartyManuallyAfterCreation(party, template, Math.Max(LeastMen, Math.Min(GreatestMen, needed)));
    }

    private static Clan? FindClan(Hero customer) =>
        Clan.BanditFactions.Where(clan => !clan.IsEliminated).OrderByDescending(clan => clan.Culture == customer.Culture).FirstOrDefault();

    private static Settlement? FindStart(MobileParty prey, int villagesToSkip)
    {
        var villages = Settlement.All
            .Where(settlement => settlement.IsVillage)
            .OrderBy(village => village.GatePosition.DistanceSquared(prey.Position))
            .Skip(villagesToSkip)
            .Take(VillagesToChooseFrom)
            .ToList();
        return villages.Count == 0 ? null : villages[MBRandom.RandomInt(villages.Count)];
    }
}

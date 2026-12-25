using System.Linq;
using Bannerlord.VoiceOrders.Core.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;

namespace Bannerlord.VoiceOrders.Events;

internal static class GrudgeWatch
{
    private const int Serious = 2;

    public static Hero? FindLord(PartyBase? party) => (party?.MobileParty?.PartyComponent as LordPartyComponent)?.Owner;

    public static void OnPrisonerTaken(GrudgeBook grudges, PartyBase captor, Hero prisoner)
    {
        if (captor.LeaderHero is { } winner)
        {
            Add(grudges, prisoner, winner, GrudgeCause.Captivity, "", Serious);
        }
    }

    public static void OnVillageLooted(GrudgeBook grudges, Village village)
    {
        if (village.Settlement is { OwnerClan.Leader: { } owner, LastAttackerParty.LeaderHero: { } raider })
        {
            Add(grudges, owner, raider, GrudgeCause.Raid, LordFactsReader.Text(village.Name), Serious);
        }
    }

    public static void OnBattleEnded(GrudgeBook grudges, MapEvent battle)
    {
        if (battle.HasWinner && battle.IsFieldBattle && FindLord(battle.Winner.LeaderParty) is { } winner && FindLord(battle.Winner.OtherSide.LeaderParty) is { } loser)
        {
            Add(grudges, loser, winner, GrudgeCause.Defeat, "", Serious);
        }
    }

    public static void OnKilled(GrudgeBook grudges, Hero victim, Hero? killer, KillCharacterAction.KillCharacterActionDetail detail)
    {
        if (killer is null || detail is not (KillCharacterAction.KillCharacterActionDetail.Executed or KillCharacterAction.KillCharacterActionDetail.ExecutionAfterMapEvent))
        {
            return;
        }

        foreach (var relative in FamilyTree.CloseOf(victim).Select(kin => kin.Hero).Where(hero => hero.IsAlive && !hero.IsChild).Distinct())
        {
            Add(grudges, relative, killer, GrudgeCause.KinExecuted, LordFactsReader.Text(victim.Name), Grudge.Heavy);
        }
    }

    public static void Add(GrudgeBook grudges, Hero holder, Hero offender, GrudgeCause cause, string about, int strength)
    {
        if (holder.IsLord && offender.IsLord && holder.Clan != offender.Clan && holder != Hero.MainHero)
        {
            grudges.Add(new Grudge(holder.StringId, offender.StringId, cause, about, strength, CampaignTime.Now.ToDays));
        }
    }
}

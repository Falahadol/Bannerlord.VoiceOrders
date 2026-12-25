using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace Bannerlord.VoiceOrders.Events;

public static class EventCommands
{
    [CommandLineFunctionality.CommandLineArgumentFunction("hunt", "voiceorders")]
    public static string StartHunt(List<string> arguments)
    {
        if (HuntCampaign.Current is not { } campaign || MobileParty.MainParty is not { } player)
        {
            return "Load a campaign first.";
        }

        var lords = Hero.AllAliveHeroes
            .Where(hero => hero.PartyBelongedTo is { } party && party.LeaderHero == hero)
            .OrderBy(hero => hero.PartyBelongedTo.Position.DistanceSquared(player.Position))
            .ToList();
        var customer = lords.FirstOrDefault(campaign.IsPossibleCustomer);
        var target = customer is null ? null : lords.FirstOrDefault(hero => campaign.IsPossibleTarget(customer, hero));
        return customer is null || target is null ? "There are no suitable lords." : campaign.StartTrial(customer, target);
    }
}

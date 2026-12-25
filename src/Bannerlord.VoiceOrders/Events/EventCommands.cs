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

        var lords = LordsNear(player);
        var customer = lords.FirstOrDefault(campaign.IsPossibleCustomer);
        var target = customer is null ? null : lords.FirstOrDefault(hero => campaign.IsPossibleTarget(customer, hero));
        return customer is null || target is null ? "There are no suitable lords." : new HuntTrials(campaign).StartHunt(customer, target);
    }

    [CommandLineFunctionality.CommandLineArgumentFunction("bounty", "voiceorders")]
    public static string StartBounty(List<string> arguments)
    {
        if (HuntCampaign.Current is not { } campaign || MobileParty.MainParty is not { } player)
        {
            return "Load a campaign first.";
        }

        return LordsNear(player).FirstOrDefault(campaign.IsPossibleBountyCustomer) is { } customer ? new HuntTrials(campaign).StartBounty(customer) : "There are no suitable lords.";
    }

    [CommandLineFunctionality.CommandLineArgumentFunction("rider", "voiceorders")]
    public static string StartRide(List<string> arguments) => HuntCampaign.Current is { } campaign && MobileParty.MainParty is not null ? new HuntTrials(campaign).StartRide() : "Load a campaign first.";

    [CommandLineFunctionality.CommandLineArgumentFunction("manhunt", "voiceorders")]
    public static string StartManhunt(List<string> arguments)
    {
        if (HuntCampaign.Current is not { } campaign || MobileParty.MainParty is not { } player)
        {
            return "Load a campaign first.";
        }

        var lords = LordsNear(player);
        var pair = lords.SelectMany(target => lords.Select(customer => (Customer: customer, Target: target))).FirstOrDefault(pair => campaign.Squads.CanHunt(pair.Customer.StringId, pair.Target.StringId) && !campaign.IsHunted(pair.Target.StringId));
        return pair.Customer is null ? "There are no suitable lords." : new HuntTrials(campaign).StartManhunt(pair.Customer, pair.Target);
    }

    [CommandLineFunctionality.CommandLineArgumentFunction("order", "voiceorders")]
    public static string AllowOrder(List<string> arguments) => HuntCampaign.Current is { } campaign ? new HuntTrials(campaign).AllowOrder() : "Load a campaign first.";

    private static List<Hero> LordsNear(MobileParty player) =>
        Hero.AllAliveHeroes
            .Where(hero => hero.PartyBelongedTo is { } party && party.LeaderHero == hero)
            .OrderBy(hero => hero.PartyBelongedTo.Position.DistanceSquared(player.Position))
            .ToList();
}

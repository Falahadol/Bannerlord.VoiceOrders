using Bannerlord.VoiceOrders.Core.Events;
using TaleWorlds.CampaignSystem;

namespace Bannerlord.VoiceOrders.Events;

internal sealed class HuntTrials
{
    private readonly HuntCampaign _campaign;

    public HuntTrials(HuntCampaign campaign) => _campaign = campaign;

    public string StartBounty(Hero customer)
    {
        if (_campaign.HuntOnPlayer.Bounty is not null)
        {
            return "The hunt is already on.";
        }

        GrudgeWatch.Add(_campaign.Grudges, customer, Hero.MainHero, GrudgeCause.Captivity, "", Grudge.Heavy);
        _campaign.HuntOnPlayer.StartNow(customer.StringId);
        return _campaign.HuntOnPlayer.Bounty?.Captain is { } captain
            ? $"{customer.Name} pays for your head. {NameOf(captain)} is on the way."
            : "The hunters could not be sent.";
    }

    public string StartRide()
    {
        if (_campaign.HuntOnPlayer.Bounty is not { } bounty)
        {
            return "Start voiceorders.bounty first.";
        }

        bounty = _campaign.HuntOnPlayer.Calm();
        return _campaign.HuntOnPlayer.SendRiderNow() is { } rider
            ? $"{NameOf(rider)} rides after you. {NameOf(bounty.Customer)} pays."
            : "No lord nearby is ready to ride: he must be neutral, close and about as strong as you.";
    }

    public string StartManhunt(Hero customer, Hero target)
    {
        GrudgeWatch.Add(_campaign.Grudges, customer, target, GrudgeCause.Captivity, "", Grudge.Heavy);
        return _campaign.Manhunts.StartNow(customer.StringId, target.StringId) is { Captain: { } captain }
            ? $"{customer.Name} pays for {target.Name} ({target.LastKnownClosestSettlement?.Name}). {NameOf(captain)} is on the way."
            : "The squad could not be sent.";
    }

    public string AllowOrder()
    {
        _campaign.ForgetOrders();
        return "The tavern keeper will take your order now.";
    }

    public string StartHunt(Hero customer, Hero target)
    {
        GrudgeWatch.Add(_campaign.Grudges, customer, target, GrudgeCause.Captivity, "", Grudge.Heavy);
        return _campaign.FindOffer(customer) is null
            ? $"{customer.Name} has a grudge against {target.Name} now, but offers no work: too soon, too poor or an enemy."
            : $"{customer.Name} ({customer.LastKnownClosestSettlement?.Name}) will pay for {target.Name} ({target.LastKnownClosestSettlement?.Name}). Go and talk.";
    }

    private static string NameOf(string person) => CampaignEventWorld.Find(person)?.Name?.ToString() ?? "";
}

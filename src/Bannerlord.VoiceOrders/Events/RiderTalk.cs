using System;
using Bannerlord.VoiceOrders.Core.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Encounters;

namespace Bannerlord.VoiceOrders.Events;

internal sealed class RiderTalk
{
    public const string RiderState = "vo_rider_answer";

    private const double ShamePerTrait = 0.15;

    private readonly HuntCampaign _campaign;
    private readonly CampaignEventWorld _world;
    private bool _isSettled;

    public RiderTalk(HuntCampaign campaign, CampaignEventWorld world)
    {
        _campaign = campaign;
        _world = world;
    }

    private static Hero? Partner => EventLines.Partner;

    private HuntOnPlayer Hunt => _campaign.HuntOnPlayer;

    private Bounty Bounty => Hunt.Bounty!;

    public void AddTo(EventLines lines)
    {
        lines.Greet("vo_rider_start", RiderState, IsRiderHere, () => $"Наконец-то {EventLines.ByPartner("нашёл", "нашла")}. За твою голову дают {Bounty.Price} динаров, и эти деньги мне нужны. Едешь сам или будем биться?");
        lines.Say("vo_rider_who", RiderState, RiderState, "Кто платит за мою голову?", null, () => "Этого я не скажу. Довольно того, что платят.");
        lines.Say("vo_rider_fight", RiderState, EventLines.End, "Со мной никто не поедет. Защищайся!", null, () => "Как хочешь. К бою!");
        lines.Say("vo_rider_pay", RiderState, EventLines.End, "Я дам столько же, и мы разъедемся.", () => _world.PlayerGold >= Bounty.Price, () =>
        {
            Hunt.BuyRiderOff();
            EventLines.Leave();
            return "Те же деньги и без крови. Договорились, езжай.";
        });
        lines.Say("vo_rider_poor", RiderState, RiderState, "Я дам столько же, и мы разъедемся.", () => _world.PlayerGold < Bounty.Price, () => $"{Bounty.Price}? У тебя столько нет. Дальше.");
        lines.SayAndMaybeEnd("vo_rider_shame", RiderState, "Ловить людей за деньги? Это дело для разбойника, а не для лорда.", () => Bounty.IsHunterPersuadable, () => _isSettled, () =>
        {
            _isSettled = Hunt.ShameRider(Math.Max(0, Partner!.GetTraitLevel(DefaultTraits.Honor) + Partner.GetTraitLevel(DefaultTraits.Mercy)) * ShamePerTrait);
            if (!_isSettled)
            {
                return "Стыдом людей не накормишь. Дальше.";
            }

            EventLines.Leave();
            return "Больно слышать, а возразить нечего. Езжай. Этого разговора не было.";
        });
    }

    private bool IsRiderHere() =>
        PlayerEncounter.Current is not null
        && Campaign.Current.CurrentConversationContext == ConversationContext.PartyEncounter
        && Partner is { IsPrisoner: false } lord
        && Hunt.IsRider(lord.StringId);
}

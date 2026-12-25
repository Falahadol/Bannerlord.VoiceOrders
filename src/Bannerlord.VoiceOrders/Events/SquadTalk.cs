using System;
using Bannerlord.VoiceOrders.Core.Events;
using TaleWorlds.CampaignSystem;

namespace Bannerlord.VoiceOrders.Events;

internal sealed class SquadTalk
{
    public const string SquadState = "vo_squad_answer";
    public const string DeliveryState = "vo_delivery_answer";

    private readonly HuntCampaign _campaign;
    private readonly CampaignEventWorld _world;

    public SquadTalk(HuntCampaign campaign, CampaignEventWorld world)
    {
        _campaign = campaign;
        _world = world;
    }

    private static Hero? Partner => EventLines.Partner;

    private Manhunts Hunts => _campaign.Manhunts;

    private Manhunt Current => Hunts.FindByCaptain(Partner!.StringId)!;

    private string Target => _world.NameOf(Current.Target);

    public void AddTo(EventLines lines)
    {
        AddStrangers(lines);
        AddDelivery(lines);
        AddTarget(lines);
    }

    private void AddStrangers(EventLines lines)
    {
        lines.Greet("vo_squad_start", SquadState, () => Find() is { IsByPlayer: false }, () => Current.State == ManhuntState.Carrying
            ? $"Дорогу! Везём пленника: {Target}. Нам за него уже платят."
            : $"Не наш. Мы ищем другого человека: {Target}. Не мешай, и разъедемся.");
        lines.Say("vo_squad_who", SquadState, SquadState, "Кто вас нанял?", null, () => "Имени не скажу. За молчание мне тоже платят.");
        lines.Say("vo_squad_buy", SquadState, EventLines.End, "Я заплачу больше. Бросьте это дело.", () => _world.PlayerGold >= Current.BuyOffPrice, () =>
        {
            var hunt = Current;
            var answer = hunt.State == ManhuntState.Carrying
                ? $"{hunt.BuyOffPrice} динаров? Тогда пленник твой, развязывай. Я еду домой."
                : $"{hunt.BuyOffPrice} динаров? За такие деньги я поеду домой.";
            Hunts.BuyCaptainOff(hunt);
            EventLines.Leave();
            return answer;
        });
        lines.Say("vo_squad_poor", SquadState, SquadState, "Я заплачу больше. Бросьте это дело.", () => _world.PlayerGold < Current.BuyOffPrice, () => $"Мне нужно {Current.BuyOffPrice}. Столько у тебя нет, я вижу.");
        lines.Say("vo_squad_fight", SquadState, EventLines.End, "Дальше вы не поедете. К оружию!", null, () => "Зря ты лезешь в чужое дело. К бою!");
        lines.Say("vo_squad_leave", SquadState, EventLines.End, "Меня это не касается. Езжайте.", null, () =>
        {
            EventLines.Leave();
            return "Вот и разумно.";
        });
    }

    private void AddDelivery(EventLines lines)
    {
        lines.Greet("vo_own_squad", EventLines.End, () => Find() is { IsByPlayer: true, State: not ManhuntState.Carrying }, () => $"Ищем. {HuntCampaign.DescribePlaceOf(Current.Target)} Как схватим, привезём к тебе.", EventLines.Leave);
        lines.Greet("vo_delivery_start", DeliveryState, () => Find() is { IsByPlayer: true, State: ManhuntState.Carrying }, () => $"Твой заказ выполнен. Вот пленник: {Target}. С тебя ещё {Current.Rest} динаров.");
        lines.Say("vo_delivery_pay", DeliveryState, EventLines.End, "Вот деньги. Пленника я забираю.", () => Hunts.CanPlayerPay(Current), () =>
        {
            Hunts.DeliverToPlayer(Current);
            EventLines.Leave();
            return "Всё точно. Смотри за ним в оба, такие бегают.";
        });
        lines.Say("vo_delivery_wait", DeliveryState, EventLines.End, "Столько у меня сейчас нет. Подождите.", () => !Hunts.CanPlayerPay(Current), () =>
        {
            Partner!.PartyBelongedTo.Ai.SetDoNotAttackMainParty(24);
            EventLines.Leave();
            return "День подождём. Но не вечно: на десятый отпустим.";
        });
        lines.Say("vo_delivery_free", DeliveryState, EventLines.End, "Мне это больше не нужно. Отпустите пленника.", null, () =>
        {
            Hunts.LetTargetGo(Current, false);
            EventLines.Leave();
            return "Как скажешь. Задаток наш, пленник на свободе.";
        });
    }

    private void AddTarget(EventLines lines)
    {
        lines.Say("vo_target_warn", EventLines.MainState, EventLines.MainState, "За тобой едут охотники за головами. Берегись.", () => Partner is { IsLord: true, IsPrisoner: false } lord && Hunts.FindByTarget(lord.StringId) is { IsByPlayer: false, IsTargetWarned: false }, () =>
        {
            Hunts.Warn(Hunts.FindByTarget(Partner!.StringId)!);
            return $"Вот как? Спасибо, что {(Hero.MainHero.IsFemale ? "предупредила" : "предупредил")}. Мои люди будут смотреть в оба.";
        });
        lines.Say("vo_target_tip", EventLines.MainState, EventLines.MainState, "Я знаю, кто нанимал охотников за тобой.", () => Partner is { IsLord: true } lord && _campaign.Captains.FindTip(lord.StringId) is not null, () =>
        {
            var tip = _campaign.Captains.FindTip(Partner!.StringId)!;
            _campaign.Captains.PassTip(tip);
            return $"{_world.NameOf(tip.Customer)}... Этого я не забуду. И тебя тоже, только добром.";
        });
    }

    private Manhunt? Find() => Partner is { IsPrisoner: false } captain ? Hunts.FindByCaptain(captain.StringId) : null;
}

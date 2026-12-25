using System;
using Bannerlord.VoiceOrders.Core.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Encounters;

namespace Bannerlord.VoiceOrders.Events;

internal sealed class CaptainTalk
{
    public const string CaptainState = "vo_captain_answer";
    public const string BeatenState = "vo_beaten_answer";
    public const string AudienceState = "vo_audience_answer";
    public const string FeudState = "vo_feud_answer";

    private const int FriendlyEnough = 10;

    private readonly HuntCampaign _campaign;
    private readonly CampaignEventWorld _world;
    private bool _isSettled;

    public CaptainTalk(HuntCampaign campaign, CampaignEventWorld world)
    {
        _campaign = campaign;
        _world = world;
    }

    private static Hero? Partner => EventLines.Partner;

    private HuntOnPlayer Hunt => _campaign.HuntOnPlayer;

    private Bounty Bounty => Hunt.Bounty!;

    private string Customer => _world.NameOf(Bounty.Customer);

    public void AddTo(EventLines lines)
    {
        lines.Greet("vo_captain_gone", EventLines.End, () => PlayerEncounter.Current is not null && Partner is { } captain && _campaign.Hunters.IsLeaving(captain), () => "Мы с тобой всё решили. Езжай своей дорогой.", EventLines.Leave);
        lines.Greet("vo_alive_start", EventLines.MainState, IsMetByDeceived, () => $"Ты?! Мне клялись, что тебя нет в живых. {EventLines.ByPartner("Я и деньги заплатил", "Я и деньги заплатила")}. Ну, говори, раз ты здесь.", () => _campaign.Hunt.OnMetAlive(Partner!.StringId));
        AddCaptain(lines);
        AddBeaten(lines);
        AddAudience(lines);
        AddFeud(lines);
    }

    private void AddCaptain(EventLines lines)
    {
        lines.Greet("vo_captain_start", CaptainState, () => IsCaptainIn(BountyState.Chasing), GreetByCaptain);
        lines.Say("vo_captain_fight", CaptainState, EventLines.End, "Хочешь мою голову? Подойди и возьми.", null, () => "Ничего личного. К бою!");
        lines.Say("vo_captain_buy", CaptainState, EventLines.End, "Я заплачу больше. Ты меня не видел.", () => _world.PlayerGold >= Bounty.BuyOffPrice, () =>
        {
            var price = Bounty.BuyOffPrice;
            Hunt.BuyCaptainOff();
            EventLines.Leave();
            return $"{price} динаров? За такие деньги я и дорогу сюда забуду.";
        });
        lines.Say("vo_captain_poor", CaptainState, CaptainState, "Я заплачу больше. Ты меня не видел.", () => _world.PlayerGold < Bounty.BuyOffPrice, () => $"Мне нужно {Bounty.BuyOffPrice}. Столько у тебя нет, я вижу.");
        lines.SayAndMaybeEnd("vo_captain_persuade", CaptainState, "Тебе не сказали всей правды. Выслушай меня и уезжай.", () => Bounty.IsCaptainPersuadable, () => _isSettled, () =>
        {
            _isSettled = Hunt.PersuadeCaptain();
            if (!_isSettled)
            {
                return "Складно говоришь. Но мне платят не за разговоры.";
            }

            EventLines.Leave();
            return "Хм. Мне рассказали иначе. За чужую ложь я людей не положу. Езжай.";
        });
    }

    private void AddBeaten(EventLines lines)
    {
        lines.Greet("vo_beaten_start", BeatenState, () => IsCaptainIn(BountyState.CaptainBeaten), () => $"Твоя взяла. Мои люди разбежались, меч у тебя. Платил мне {Customer}. Что теперь?");
        lines.Say("vo_beaten_dead", BeatenState, EventLines.End, "Скажи заказчику, что я в могиле.", null, () =>
        {
            Hunt.AgreeOnDeath();
            return "Дай плащ и кольцо. Чью голову отдать, я найду. Для него ты в земле.";
        });
        lines.Say("vo_beaten_spare", BeatenState, EventLines.End, "Живи. Но больше мне не попадайся.", null, () =>
        {
            Hunt.SpareCaptain();
            return "Этого я не забуду. Пошлют других, я дам тебе знать.";
        });
        lines.Say("vo_beaten_kill", BeatenState, EventLines.End, "Ты больше ни за кем не поедешь. Прощайся с жизнью.", null, () =>
        {
            Hunt.KillCaptain();
            return "Значит, так. Бей быстро.";
        });
    }

    private void AddAudience(EventLines lines)
    {
        lines.Greet("vo_audience_start", AudienceState, () => Hunt.Bounty?.State == BountyState.PlayerCaptured && Partner is { } lord && Hunt.IsCustomer(lord.StringId) && PlayerCaptivity.IsCaptive, () => $"Вот и ты. {Accuse()} Что скажешь теперь?");
        lines.Say("vo_audience_pay", AudienceState, EventLines.End, "Я заплачу за обиду.", () => Hunt.PriceOfPeace() > 0, () =>
        {
            Hunt.PayForPeace();
            Release();
            return "Деньги обиды не лечат, но так справедливо. Развяжите. Мы в расчёте.";
        });
        lines.SayAndMaybeEnd("vo_audience_sorry", AudienceState, "Я прошу прощения за то, что было.", () => !Bounty.IsApologyHeard, () => _isSettled, () =>
        {
            _isSettled = Hunt.Apologize();
            if (!_isSettled)
            {
                return "Слова. Их легко говорить со связанными руками.";
            }

            Release();
            return $"Вот этого я и {EventLines.ByPartner("ждал", "ждала")}. Развяжите. Мы в расчёте.";
        });
        lines.Say("vo_audience_endure", AudienceState, EventLines.End, "Делай что хочешь. Просить я не стану.", null, () =>
        {
            var taken = Hunt.Endure();
            Release();
            return taken > 0 ? $"Гордость у тебя есть. Кошелёк я оставлю себе, там {taken}. Теперь иди, мы в расчёте." : "Гордость у тебя есть, а денег нет. Иди. Все видели тебя на коленях, мне хватит.";
        });
    }

    private void AddFeud(EventLines lines)
    {
        lines.Say("vo_rumour_ask", EventLines.MainState, EventLines.MainState, "Кто-то платит за мою голову. Не знаешь кто?", () => Partner is { IsLord: true } && Hunt.Bounty is { IsRumourHeard: true, IsCustomerKnown: false }, AnswerRumour);
        lines.Say("vo_feud_start", EventLines.MainState, FeudState, "Я знаю, что за мою голову платишь ты.", () => Partner is { IsPrisoner: false } lord && Hunt.IsKnownCustomer(lord.StringId), () => $"Не стану отпираться. {Accuse()}");
        lines.Say("vo_feud_fight", FeudState, EventLines.End, "Тогда защищайся!", () => _campaign.CanAttack(Partner!), () => "Наконец-то сам, без наёмников!");
        lines.Say("vo_feud_pay", FeudState, EventLines.MainState, "Я заплачу за обиду, и ты снимешь награду.", () => Hunt.CanPayInFull(), () =>
        {
            Hunt.PayForPeace();
            return "Считай, что награды больше нет. И обиды тоже.";
        });
        lines.Say("vo_feud_sorry", FeudState, EventLines.MainState, "Я прошу прощения за то, что было.", () => !Bounty.IsApologyHeard, () => Hunt.Apologize() ? "Прийти самому и сказать это в лицо непросто. Хорошо. Награды больше нет." : "Нет. Одних слов мало.");
        lines.Say("vo_feud_later", FeudState, EventLines.MainState, "Мы ещё вернёмся к этому.", null, () => "Вернёмся, если доживёшь.");
    }

    private string GreetByCaptain()
    {
        Hunt.LearnCustomer();
        return $"Стой. Мне дают {Bounty.Price} динаров за твою голову. Платит {Customer}. {Accuse()} Ничего личного.";
    }

    private string AnswerRumour()
    {
        var lord = Partner!;
        if (Hunt.IsCustomer(lord.StringId))
        {
            if (lord.GetTraitLevel(DefaultTraits.Honor) <= 0)
            {
                return "Первый раз слышу. Мало ли кому ты поперёк дороги.";
            }

            Hunt.LearnCustomer();
            return $"Знаю. Это я. {Accuse()}";
        }

        if (lord.GetRelationWithPlayer() < FriendlyEnough)
        {
            var realm = LordFactsReader.TextOrNull(CampaignEventWorld.Find(Bounty.Customer)?.MapFaction?.Name) ?? "чужие края";
            return $"Имени не назову. Вспомни, кому ты насолил. Край подскажу: {realm}.";
        }

        var customer = Customer;
        Hunt.LearnCustomer();
        return $"Знаю, и тебе скажу: {customer}. Только меня не называй.";
    }

    private string Accuse() => _campaign.AccusePlayer(Bounty.Customer);

    private bool IsCaptainIn(BountyState state) => Hunt.Bounty?.State == state && Partner is { } captain && Hunt.IsCaptain(captain.StringId);

    private bool IsMetByDeceived() =>
        Partner is { IsPrisoner: false } lord
        && !PlayerCaptivity.IsCaptive
        && !lord.MapFaction.IsAtWarWith(Hero.MainHero.MapFaction)
        && _campaign.Hunt.IsDeceivedByPlayer(lord.StringId);

    private static void Release() =>
        Campaign.Current.ConversationManager.ConversationEndOneShot += () =>
        {
            if (PlayerCaptivity.IsCaptive)
            {
                EndCaptivityAction.ApplyByReleasedByChoice(Hero.MainHero);
            }
        };
}

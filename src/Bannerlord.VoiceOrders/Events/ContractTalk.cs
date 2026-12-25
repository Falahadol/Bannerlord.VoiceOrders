using System;
using Bannerlord.VoiceOrders.Core.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace Bannerlord.VoiceOrders.Events;

internal sealed class ContractTalk
{
    public const string OfferState = "vo_hunt_answer";
    public const string PreyState = "vo_prey_answer";
    public const string RansomState = "vo_prey_ransom_answer";

    private const string MainState = "hero_main_options";
    private const string End = "close_window";
    private const int Priority = 110;
    private const float OverwhelmingStrength = 1.3f;
    private const int FriendlyEnough = 10;
    private const int LeastRansom = 500;

    private readonly HuntCampaign _campaign;
    private readonly CampaignEventWorld _world;
    private string _reply = "";

    public ContractTalk(HuntCampaign campaign, CampaignEventWorld world)
    {
        _campaign = campaign;
        _world = world;
    }

    private static Hero? Partner => Hero.OneToOneConversationHero;

    private PlayerHunt Hunt => _campaign.Hunt;

    private Contract Contract => Hunt.Contract!;

    private string Target => _world.NameOf(Contract.Target);

    private string Customer => _world.NameOf(Contract.Customer);

    private string Alive => _world.IsFemale(Contract.Target) ? "живой" : "живым";

    private static bool IsPrisonerOfPlayer => Partner is { IsPrisoner: true } prisoner && prisoner.PartyBelongedToAsPrisoner == PartyBase.MainParty;

    private bool CanFight =>
        PlayerEncounter.Current is not null
        && PlayerEncounter.EncounteredParty is { } party
        && party.LeaderHero == Partner
        && _campaign.IsPersonalEnemy(party)
        && party.MapEvent is null
        && Partner!.MapFaction != Hero.MainHero.MapFaction
        && !Partner.MapFaction.NotAttackableByPlayerUntilTime.IsFuture
        && Hero.MainHero.CurrentSettlement is null
        && MobileParty.MainParty.Army is null;

    public void AddTo(CampaignGameStarter starter)
    {
        AddOffer(starter);
        AddReport(starter);
        AddPrey(starter);
    }

    private void AddOffer(CampaignGameStarter starter)
    {
        Say(starter, "vo_hunt_ask", MainState, OfferState, "Говорят, тебе нужны крепкие люди. Есть работа?", () => Partner is { } lord && _campaign.FindOffer(lord) is not null, DescribeOffer);
        Say(starter, "vo_hunt_take", OfferState, MainState, "По рукам, берусь.", null, Take);
        Say(starter, "vo_hunt_more", OfferState, OfferState, "Этого мало. Накинь ещё.", () => Offer().CanHaggle, Haggle);
        Say(starter, "vo_hunt_advance", OfferState, OfferState, "Часть денег вперёд.", () => !Offer().HasAdvance, AskAdvance);
        Say(starter, "vo_hunt_no", OfferState, MainState, "Нет, это дело не по мне.", null, () => "Дело твоё. Тогда этого разговора не было.");
    }

    private void AddReport(CampaignGameStarter starter)
    {
        Say(starter, "vo_hunt_deliver", MainState, MainState, "Вот пленник, как договаривались. Плати.", () => IsReport(ContractState.Captured) && IsTargetWithPlayer(), Deliver);
        Say(starter, "vo_hunt_beaten", MainState, MainState, "Отряд твоего врага разбит, вот его перстень. Где плата?", () => IsReport(ContractState.Beaten), () => TakeHalf("Привезти пленника было бы лучше. Но о бое я слышу не только от тебя. Держи половину"));
        Say(starter, "vo_hunt_escaped", MainState, MainState, "Пленник сбежал по дороге. Заплати половину, и разойдёмся.", () => IsReport(ContractState.Escaped), () => TakeHalf("Почти довезти и упустить... Держи половину, и забудем"));
        Say(starter, "vo_hunt_again", MainState, MainState, "Пленник сбежал, но дай мне время. Поймаю снова.", () => IsReport(ContractState.Escaped), () =>
        {
            Hunt.Resume();
            return "Хорошо. Срок прежний, и цель теперь осторожнее.";
        });
        Say(starter, "vo_hunt_dead", MainState, MainState, "Живым не вышло: твой враг погиб в бою.", () => IsReport(ContractState.Dead), () => TakeHalf("Мне нужен был пленник, а не покойник! Ладно, дело сделано. Держи половину"));
        Say(starter, "vo_hunt_fake", MainState, MainState, "Твой враг мёртв, вот его перстень.", () => IsReport(ContractState.FakeDeath), () => TakeHalf("Перстень я узнаю. Что ж, туда и дорога. Держи половину: просьба была о пленнике"));
        Say(starter, "vo_hunt_peace", MainState, MainState, "Твой враг согласен заплатить за обиду и помириться.", () => IsReport(ContractState.Reconciled), () =>
        {
            var paid = Hunt.ReportPeace();
            return $"Этого я не ожидаю... Пусть будет мир. {DescribePayment(paid)}";
        });
        Say(starter, "vo_hunt_where", MainState, MainState, "Где искать твоего врага?", () => Partner is { } lord && Hunt.IsCustomer(lord.StringId) && !Contract.IsWorkDone, DescribePlace);
        Say(starter, "vo_hunt_cancel", MainState, MainState, "Я отказываюсь от твоего заказа.", () => Partner is { } lord && Hunt.IsCustomer(lord.StringId) && Contract.State != ContractState.Captured, () =>
        {
            Hunt.Refuse();
            return "Значит, слово твоё недорого стоит. Найду другого.";
        });
    }

    private void AddPrey(CampaignGameStarter starter)
    {
        Say(starter, "vo_prey_start", MainState, PreyState, "За тебя заплатили. Поговорим.", () => IsPrey() && !Partner!.IsPrisoner && !Contract.IsWorkDone, () => Contract.IsCustomerNamed ? $"{Customer} всё не уймётся. Ну, говори." : "Вот как? И кто же? Впрочем, говори, чего хочешь.");
        Say(starter, "vo_prey_fight", PreyState, End, "Довольно слов. Защищайся!", () => CanFight, () => "Что ж, попробуй меня взять!");
        Say(starter, "vo_prey_name", PreyState, PreyState, "Скажу, кто заплатил за тебя.", () => !Contract.IsCustomerNamed, () =>
        {
            Hunt.NameCustomer();
            return $"{Customer}! Это имя я не забуду. А ты что решишь?";
        });
        Say(starter, "vo_prey_warn", PreyState, MainState, "Я тебя не трону. Уезжай и берегись.", null, () =>
        {
            var customer = Customer;
            Hunt.Warn();
            return $"{customer}, значит. Я запомню и это имя, и твоё. Твоё добром.";
        });
        Say(starter, "vo_prey_sell", PreyState, RansomState, "Сколько дашь, чтобы я тебя не видел?", () => Hunt.PriceOfFreedom() >= LeastRansom, OfferRansom);
        Say(starter, "vo_prey_fake", PreyState, MainState, "Дай перстень, и я скажу, что ты в могиле.", () => IsAgreeingToDie(), () =>
        {
            Hunt.AgreeOnFakeDeath();
            return "Смешно. Держи перстень. Дней десять посижу тихо, пусть порадуются.";
        });
        Say(starter, "vo_prey_fake_no", PreyState, PreyState, "Дай перстень, и я скажу, что ты в могиле.", () => !IsAgreeingToDie(), () => "Прятаться под чужим именем? Нет. Придумай другое.");
        Say(starter, "vo_prey_peace", PreyState, MainState, "Заплати за обиду, и я вас помирю.", () => IsAgreeingToPeace(), () =>
        {
            Hunt.Reconcile();
            return $"{ByPartner("Устал", "Устала")} я от этой вражды. Скажи, пусть {Customer} назовёт цену. Я заплачу.";
        });
        Say(starter, "vo_prey_peace_no", PreyState, PreyState, "Заплати за обиду, и я вас помирю.", () => !IsAgreeingToPeace(), () => "Платить? Мне извиняться не за что. Дальше что?");
        Say(starter, "vo_prey_later", PreyState, MainState, "Не сейчас. Езжай пока.", null, () => "Тогда до встречи. Теперь я буду оглядываться.");
        Say(starter, "vo_prey_freedom", MainState, RansomState, "Сколько дашь за свободу?", () => IsPrey() && IsPrisonerOfPlayer && Contract.State == ContractState.Captured && Hunt.PriceOfFreedom() >= LeastRansom, OfferRansom);
        Say(starter, "vo_prey_sell_yes", RansomState, End, "Давай деньги, и ты на свободе.", null, SellOut);
        Say(starter, "vo_prey_sell_no", RansomState, MainState, "Нет, уговор дороже.", null, () => $"Жаль. Я бы на твоём месте {ByPartner("думал", "думала")} дольше.");
    }

    private Offer Offer() => _campaign.FindOffer(Partner!)!;

    private string DescribeOffer()
    {
        var offer = Offer();
        return $"Есть один человек: {_world.NameOf(offer.Target)}. {_campaign.TellReason(offer)} {offer.Price} динаров тому, кто приведёт {(_world.IsFemale(offer.Target) ? "её ко мне живой" : "его ко мне живым")}. Срок месяц.";
    }

    private string Take()
    {
        var offer = Offer();
        Hunt.Take(offer);
        var advance = offer.Advance > 0 ? $"Вот {offer.Advance} вперёд. " : "";
        return $"По рукам: {offer.Price} динаров, {Alive}, за месяц. {advance}{DescribePlace()} И ни слова, кто тебя послал.";
    }

    private string Haggle()
    {
        var offer = Offer();
        return Hunt.Haggle(offer)
            ? $"Дорого берёшь. Хорошо, {offer.Price}."
            : $"{offer.Price}, и ни монетой больше.";
    }

    private string AskAdvance()
    {
        var offer = Offer();
        return Hunt.AskAdvance(offer)
            ? $"Разумно. {offer.Advance} сейчас, остальное потом."
            : "Вперёд? Тебе? Нет. Сначала дело.";
    }

    private string DescribePlace()
    {
        Hunt.ShowTarget();
        return HuntCampaign.DescribePlaceOf(Contract.Target);
    }

    private string Deliver()
    {
        var target = CampaignEventWorld.Find(Contract.Target)!;
        var customer = Partner!;
        var holder = customer.CurrentSettlement is { IsFortification: true } home && home.MapFaction == customer.MapFaction ? home.Party : customer.PartyBelongedTo?.Party;
        var isAtWar = customer.MapFaction.IsAtWarWith(target.MapFaction);
        var paid = Hunt.Deliver(isAtWar);
        if (holder is null)
        {
            EndCaptivityAction.ApplyByReleasedByChoice(target, customer);
        }
        else
        {
            TransferPrisonerAction.Apply(target.CharacterObject, PartyBase.MainParty, holder);
        }

        return $"{(target.IsFemale ? "Живой" : "Живым")}, как и обещано. {DescribePayment(paid)} Слово ты держишь, это я запомню.";
    }

    private string TakeHalf(string words) => $"{words}. {DescribePayment(Hunt.TakeHalf())}";

    private static string DescribePayment(int paid) => paid > 0 ? $"Вот {paid} динаров." : $"Больше я тебе не {ByPartner("должен", "должна")}: задаток был твой.";

    private string OfferRansom() => $"{Hunt.PriceOfFreedom()} динаров, и мы друг друга не видели.";

    private string SellOut()
    {
        var target = Partner!;
        var isPrisoner = IsPrisonerOfPlayer;
        Hunt.SellOut();
        if (isPrisoner)
        {
            Campaign.Current.ConversationManager.ConversationEndOneShot += () => EndCaptivityAction.ApplyByReleasedByChoice(target, Hero.MainHero);
        }
        else if (PlayerEncounter.Current is not null)
        {
            PlayerEncounter.LeaveEncounter = true;
        }

        return "Держи. Но если вернёшься, разговора уже не будет.";
    }

    private static string ByPartner(string male, string female) => Partner!.IsFemale ? female : male;

    private bool IsReport(ContractState state) => Partner is { } lord && Hunt.IsCustomer(lord.StringId) && Contract.State == state;

    private bool IsPrey() => Partner is { } lord && Hunt.IsHuntedByPlayer(lord.StringId);

    private bool IsTargetWithPlayer() => CampaignEventWorld.Find(Contract.Target) is { IsPrisoner: true } target && target.PartyBelongedToAsPrisoner == PartyBase.MainParty;

    private bool IsAgreeingToDie() =>
        Partner!.GetTraitLevel(DefaultTraits.Honor) <= 0
        && (Partner.GetRelationWithPlayer() >= FriendlyEnough || (Partner.PartyBelongedTo is { } party && MobileParty.MainParty.Party.CalculateCurrentStrength() >= party.Party.CalculateCurrentStrength() * OverwhelmingStrength));

    private bool IsAgreeingToPeace() =>
        Partner!.GetRelationWithPlayer() >= FriendlyEnough || Partner.GetTraitLevel(DefaultTraits.Mercy) + Partner.GetTraitLevel(DefaultTraits.Honor) > 0;

    private void Say(CampaignGameStarter starter, string id, string from, string to, string text, Func<bool>? isPossible, Func<string> answer)
    {
        var between = $"{id}_reply";
        starter.AddPlayerLine(id, from, between, $"{{=!}}{text}", isPossible is null ? null : () => isPossible(), () => _reply = answer(), Priority);
        starter.AddDialogLine(between, between, to, "{=!}{VO_REPLY}", ShowReply, null);
    }

    private bool ShowReply()
    {
        MBTextManager.SetTextVariable("VO_REPLY", _reply);
        return true;
    }
}

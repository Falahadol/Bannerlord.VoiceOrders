using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;

namespace Bannerlord.VoiceOrders.Events;

internal sealed class EventBriefs
{
    public const int FriendlyEnough = 10;

    private const string Silence = "Кто платит, ты не скажешь, как ни проси: за молчание тоже платят";

    private readonly HuntCampaign _campaign;
    private readonly CampaignEventWorld _world;

    public EventBriefs(HuntCampaign campaign, CampaignEventWorld world)
    {
        _campaign = campaign;
        _world = world;
    }

    private HuntOnPlayer HuntOnPlayer => _campaign.HuntOnPlayer;

    public string? DescribeTrouble(Hero hero)
    {
        if (_campaign.FindOffer(hero) is { } offer)
        {
            return $"ты хочешь получить этого человека пленником: {_world.NameOf(offer.Target)}. {GrudgeWords.Remind(_campaign.FindReasons(offer.Customer, offer.Target), _world.IsFemale(offer.Target))} Собеседнику можешь предложить эту работу за {offer.Price} динаров, пусть спросит подробнее";
        }

        if (_campaign.Captains.Find(hero.StringId) is { } captain)
        {
            return captain.IsBound ? "ты был охотником за головами, а теперь ты пленник собеседника" : "ты охотник за головами. Собеседник только что разбил твой отряд, и твоя жизнь в его руках";
        }

        if (HuntOnPlayer.Bounty is { } bounty && (HuntOnPlayer.IsCaptain(hero.StringId) || HuntOnPlayer.IsRider(hero.StringId)))
        {
            return $"ты гонишься за собеседником: за его голову дают {bounty.Price} динаров, и ты хочешь их получить. {Silence}";
        }

        if (_campaign.Manhunts.FindByCaptain(hero.StringId) is { } hunt)
        {
            return hunt switch
            {
                { IsByPlayer: true, State: ManhuntState.Carrying } => $"ты охотник за головами, и нанял тебя собеседник. Ты привёз ему пленника: {_world.NameOf(hunt.Target)}. Теперь ждёшь от него остаток, {hunt.Rest} динаров",
                { IsByPlayer: true } => $"ты охотник за головами, и нанял тебя собеседник. Цель: {_world.NameOf(hunt.Target)}",
                _ => $"ты охотник за головами. Цель: {_world.NameOf(hunt.Target)}. Собеседник тут ни при чём. {Silence}"
            };
        }

        return DescribeContract(hero);
    }

    public IReadOnlyList<string> DescribeTavern() =>
        _campaign.Manhunts.Order is not null
            ? new[] { "Собеседник через тебя нанял охотников за головами. Вести о них приходят к тебе" }
            : _campaign.Manhunts.CanOrder
                ? new[] { "Через тебя можно нанять охотников за головами, чтобы поймать лорда: половина платы вперёд" }
                : Array.Empty<string>();

    public IReadOnlyList<string> DescribeKnowledge(Hero hero) => FindKnowledge(hero).ToList();

    private IEnumerable<string> FindKnowledge(Hero hero)
    {
        if (_campaign.Captains.Find(hero.StringId) is { } captain)
        {
            yield return $"Тебя нанял этот человек: {Introduce(captain.Customer)}. Обещал {captain.Price} динаров. {Explain(captain)} Теперь скрывать это незачем: спросят, кто тебя нанял или кто платил, прямо назови имя";
        }

        if (!hero.IsLord)
        {
            yield break;
        }

        if (HuntOnPlayer.Bounty is { } bounty && !HuntOnPlayer.IsRider(hero.StringId))
        {
            if (HuntOnPlayer.IsCustomer(hero.StringId))
            {
                yield return DescribeOwnBounty(hero, bounty);
            }
            else if (bounty.IsRumourHeard)
            {
                yield return DescribeRumour(hero, bounty);
            }
        }

        if (_campaign.Manhunts.FindByTarget(hero.StringId) is { IsTargetWarned: true })
        {
            yield return "За тобой едут охотники за головами. Предупредил тебя собеседник";
        }

        foreach (var hunt in _campaign.Manhunts.All.Where(hunt => hunt.Customer == hero.StringId))
        {
            yield return $"Ты сам нанял охотников за головами. Их цель: {_world.NameOf(hunt.Target)}. Вслух ты об этом не говоришь";
        }
    }

    private string DescribeOwnBounty(Hero hero, Bounty bounty)
    {
        var fact = $"Это ты платишь {bounty.Price} динаров за голову собеседника. {GrudgeWords.RemindOfPlayer(_campaign.FindReasons(hero.StringId, PlayerHunt.Player), Hero.MainHero.IsFemale)}";
        return bounty.IsCustomerKnown || IsHonest(hero)
            ? $"{fact} Спросит, кто платит, ответь честно: это я"
            : $"{fact} Спросит, кто платит, скажи, что слышишь об этом впервые";
    }

    private string DescribeRumour(Hero hero, Bounty bounty)
    {
        if (bounty.IsCustomerKnown || hero.GetRelationWithPlayer() >= FriendlyEnough)
        {
            return $"За голову собеседника дают {bounty.Price} динаров. Платит этот человек: {Introduce(bounty.Customer)}. Спросит, кто платит, назови имя";
        }

        var realm = LordFactsReader.TextOrNull(CampaignEventWorld.Find(bounty.Customer)?.MapFaction?.Name) ?? "чужие края";
        return $"За голову собеседника дают {bounty.Price} динаров. Спросит, кто платит, имени не называй, подскажи только край: {realm}";
    }

    private string Explain(CaughtCaptain captain) =>
        captain.IsSentAfterPlayer
            ? GrudgeWords.ReportOnPlayer(_campaign.FindReasons(captain.Customer, PlayerHunt.Player), Hero.MainHero.IsFemale, _world.IsFemale(captain.Customer))
            : $"Цель была другая: {_world.NameOf(captain.Target)}.";

    private string? DescribeContract(Hero hero)
    {
        if (_campaign.Hunt.Contract is not { } contract)
        {
            return null;
        }

        if (_campaign.Hunt.IsCustomer(hero.StringId))
        {
            return $"собеседник взялся привезти тебе пленника: {_world.NameOf(contract.Target)}. Дней осталось: {Math.Max(0, (int)(contract.LastDay - _world.Today))}. {HuntCampaign.DescribePlaceOf(contract.Target)}";
        }

        return _campaign.Hunt.IsHuntedByPlayer(hero.StringId) && contract.IsCustomerNamed ? $"за твою голову платит {_world.NameOf(contract.Customer)}, и ты об этом знаешь" : null;
    }

    private string Introduce(string person) => $"{_world.NameOf(person)} ({(_world.IsFemale(person) ? "женщина" : "мужчина")})";

    private static bool IsHonest(Hero hero) => hero.GetTraitLevel(DefaultTraits.Honor) > 0;
}

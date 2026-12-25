using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace Bannerlord.VoiceOrders.Events;

internal sealed class OrderTalk
{
    public const string ListState = "vo_order_list";
    public const string DealState = "vo_order_deal";

    private const string KeeperState = "tavernkeeper_talk";
    private const string AnythingElse = "tavernkeeper_pretalk";
    private const int MaxTargets = 5;
    private const double LeastChance = 0.25;
    private const double CharmForCertainty = 400;

    private readonly HuntCampaign _campaign;
    private readonly CampaignEventWorld _world;
    private IReadOnlyList<Hero> _targets = Array.Empty<Hero>();
    private Hero? _target;
    private bool _isDiscounted;
    private bool _isHaggled;

    public OrderTalk(HuntCampaign campaign, CampaignEventWorld world)
    {
        _campaign = campaign;
        _world = world;
    }

    private Manhunts Hunts => _campaign.Manhunts;

    private int Price => Hunts.PriceFor(_target!.StringId, _isDiscounted);

    private bool CanPay => _world.PlayerGold >= Price / 2;

    public void AddTo(EventLines lines)
    {
        lines.Say("vo_order_start", KeeperState, ListState, "Мне нужны люди, чтобы поймать одного лорда.", () => Hunts.CanOrder && FindTargets().Count > 0, () =>
        {
            _targets = FindTargets();
            _isDiscounted = false;
            _isHaggled = false;
            return "Тише. Такие люди есть, сидят в углу. Половина вперёд, половина за пленника. Кого искать?";
        });
        for (var index = 0; index < MaxTargets; index++)
        {
            AddTarget(lines, index);
        }

        lines.Say("vo_order_nobody", ListState, AnythingElse, "Нет, я передумал.", null, () => "Как знаешь. Я ничего не слышал.");
        lines.Say("vo_order_take", DealState, AnythingElse, "По рукам. Вот половина.", () => CanPay, () =>
        {
            Hunts.PlaceOrder(_target!.StringId, Price);
            return "Дня через три выедут. Поймают и привезут к тебе, где бы ты ни был. Остаток отдашь им.";
        });
        lines.Say("vo_order_poor", DealState, DealState, "По рукам. Вот половина.", () => !CanPay, () => $"Здесь меньше. Нужно {Price / 2} сразу.");
        lines.Say("vo_order_less", DealState, DealState, "Дорого. Уступи.", () => !_isHaggled, () =>
        {
            _isHaggled = true;
            _isDiscounted = Hunts.AskDiscount(LeastChance + (Hero.MainHero.GetSkillValue(DefaultSkills.Charm) / CharmForCertainty));
            return _isDiscounted ? $"Ладно. {Price}, из них {Price / 2} сейчас." : "Люди рискуют шеей. Цена прежняя.";
        });
        lines.Say("vo_order_no", DealState, AnythingElse, "Нет, это слишком дорого для меня.", null, () => "Тогда забудем. Я ничего не слышал.");
        lines.Say("vo_order_news", KeeperState, AnythingElse, "Что слышно о моих охотниках?", () => Hunts.Order is not null, () => DescribeOrder(Hunts.Order!));
        lines.Say("vo_order_recall", KeeperState, AnythingElse, "Отзови моих охотников.", () => Hunts.Order is { State: not ManhuntState.Carrying }, () =>
        {
            Hunts.Recall(Hunts.Order!);
            return "Передам. Но задаток они не вернут.";
        });
    }

    private void AddTarget(EventLines lines, int index)
    {
        var variable = $"VO_ORDER_{index}";
        lines.Say($"vo_order_target_{index}", ListState, DealState, $"{{{variable}}}.", () => index < _targets.Count && Show(variable, _targets[index]), () =>
        {
            _target = _targets[index];
            return $"{LordFactsReader.Text(_target.Name)}? Непростая добыча. {Price} динаров, из них {Price / 2} сейчас.";
        });
    }

    private IReadOnlyList<Hero> FindTargets() =>
        Hero.AllAliveHeroes
            .Where(hero => hero.IsLord && hero.GetRelationWithPlayer() < 0 && !_campaign.IsHunted(hero.StringId) && _campaign.Squads.CanHunt(PlayerHunt.Player, hero.StringId))
            .OrderBy(hero => hero.GetRelationWithPlayer())
            .Take(MaxTargets)
            .ToList();

    private string DescribeOrder(Manhunt order) => order.State switch
    {
        ManhuntState.Gathering => "Собираются. Скоро выедут.",
        ManhuntState.Chasing => $"В пути. {HuntCampaign.DescribePlaceOf(order.Target)}",
        _ => $"Взяли! {_world.NameOf(order.Target)} у них, везут к тебе."
    };

    private static bool Show(string variable, Hero hero)
    {
        MBTextManager.SetTextVariable(variable, hero.Name);
        return true;
    }
}

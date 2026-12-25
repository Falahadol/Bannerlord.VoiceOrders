using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Director;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Bannerlord.VoiceOrders;

internal sealed class CampaignStoryWorld : IStoryWorld
{
    private const int MaxPeople = 6;
    private const int BanditFoodDays = 10;
    private const int GoldPerBandit = 10;
    private const float MinBanditDistance = 4;
    private const float MaxBanditDistance = 8;
    private const string LootersId = "looters";

    private readonly LordMeetings _meetings;
    private readonly Random _random;

    public CampaignStoryWorld(LordMeetings meetings, Random random)
    {
        _meetings = meetings;
        _random = random;
    }

    public double Today => CampaignTime.Now.ToDays;

    public int Gold => Hero.MainHero.Gold;

    public bool IsInRealm => Clan.PlayerClan.Kingdom is not null;

    public bool IsCalm =>
        GameStateManager.Current?.ActiveState is MapState { AtMenu: false, MapConversationActive: false, NextIncident: null }
        && MobileParty.MainParty is { MapEvent: null, SiegeEvent: null, IsCurrentlyAtSea: false }
        && !Hero.MainHero.IsPrisoner
        && !InformationManager.IsAnyInquiryActive();

    public StoryLog OpenLog() => new(_meetings.OpenArchive(StoryLog.ArchiveId));

    public IReadOnlyList<StoryPerson> ReadPeople() =>
        Hero.AllAliveHeroes
            .Where(IsAcquaintance)
            .Select(hero => (Hero: hero, Past: _meetings.OpenArchive(hero.StringId)))
            .OrderByDescending(known => known.Past.ReadMeetings().Select(meeting => meeting.Day).DefaultIfEmpty(double.MinValue).Max())
            .ThenBy(_ => _random.Next())
            .Take(MaxPeople)
            .Select(known => ReadPerson(known.Hero, known.Past.Past.DescribeLast()))
            .ToList();

    public string Describe()
    {
        var player = LordFactsReader.ReadPlayerState(Hero.MainHero.MapFaction);
        var near = LordFactsReader.TextOrNull(Hero.MainHero.LastKnownClosestSettlement?.Name);
        var lines = new[]
        {
            $"Игрока зовут {LordFactsReader.Text(Hero.MainHero.Name)}, клан {LordFactsReader.Text(Clan.PlayerClan.Name)}.",
            player.PlayerRealm is { } realm ? $"Игрок служит королевству {realm}." : "Игрок не служит ни одному королевству.",
            player.Enemies.Count > 0 ? $"Враги: {string.Join(", ", player.Enemies)}." : "Войны у игрока сейчас нет.",
            near is null ? "" : $"Игрок сейчас недалеко от {near}."
        };
        return string.Join("\n", lines.Where(line => line.Length > 0));
    }

    public bool IsAvailable(StoryPerson person) => Find(person) is { } hero && IsAcquaintance(hero);

    public void Ask(Story story, Action<int> choose)
    {
        var answers = story.Answers.Select((text, index) => CreateElement(story, text, index)).ToList();
        MBInformationManager.ShowMultiSelectionInquiry(
            new MultiSelectionInquiryData(
                story.Title,
                story.Text,
                answers,
                false,
                1,
                1,
                GameTexts.FindText("str_done").ToString(),
                "",
                chosen => choose((int)chosen[0].Identifier),
                null),
            true);
    }

    public void Apply(StoryEffect effect, StoryPerson person)
    {
        switch (effect.Kind)
        {
            case StoryEffectKind.Relation when Find(person) is { } hero:
                ChangeRelationAction.ApplyPlayerRelation(hero, effect.Amount);
                break;
            case StoryEffectKind.Gold when effect.Amount > 0:
                GiveGoldAction.ApplyBetweenCharacters(null, Hero.MainHero, effect.Amount);
                break;
            case StoryEffectKind.Gold:
                GiveGoldAction.ApplyBetweenCharacters(Hero.MainHero, null, Math.Min(-effect.Amount, Gold));
                break;
            case StoryEffectKind.Renown:
                GainRenownAction.Apply(Hero.MainHero, effect.Amount);
                break;
            case StoryEffectKind.Influence when IsInRealm:
                ChangeClanInfluenceAction.Apply(Clan.PlayerClan, effect.Amount);
                break;
            case StoryEffectKind.Troops:
                MobileParty.MainParty.MemberRoster.AddToCounts(Hero.MainHero.Culture.BasicTroop, effect.Amount);
                break;
            case StoryEffectKind.Bandits:
                CreateBandits(effect.Amount);
                break;
        }
    }

    public void Remember(StoryPerson person, string what) =>
        _meetings.OpenArchive(person.Id).Keep(new[] { new TalkLine(TalkSpeaker.Outcome, what) });

    private static bool IsAcquaintance(Hero hero) =>
        hero != Hero.MainHero && hero.HasMet && hero.IsAlive && !hero.IsChild && !hero.IsPrisoner && hero.Clan != Clan.PlayerClan && (hero.IsLord || hero.IsNotable || hero.IsWanderer);

    private static Hero? Find(StoryPerson person) => Hero.AllAliveHeroes.FirstOrDefault(hero => hero.StringId == person.Id);

    private static StoryPerson ReadPerson(Hero hero, string memory) =>
        new(
            hero.StringId,
            LordFactsReader.Text(hero.Name),
            hero.IsLord ? StoryRank.Lord : StoryRank.Commoner,
            DescribeStanding(hero),
            FindSide(hero),
            (int)hero.GetRelationWithPlayer(),
            memory);

    private static string DescribeStanding(Hero hero)
    {
        var sex = hero.IsFemale ? "женщина" : "мужчина";
        if (!hero.IsLord)
        {
            var place = LordFactsReader.TextOrNull(hero.CurrentSettlement?.Name);
            return string.Join(", ", new[] { sex, OccupationName.Of(hero.Occupation), place is null ? null : $"живёт в {place}" }.OfType<string>());
        }

        var realm = LordFactsReader.TextOrNull(hero.Clan?.Kingdom?.Name);
        var parts = new[]
        {
            sex,
            $"лорд клана {LordFactsReader.Text(hero.Clan?.Name)}",
            realm is null ? null : $"королевство {realm}",
            FindSide(hero) == StorySide.Enemy ? "сейчас воюет с игроком" : null
        };
        return string.Join(", ", parts.OfType<string>());
    }

    private static StorySide FindSide(Hero hero)
    {
        if (hero.MapFaction is not { } side)
        {
            return StorySide.Neutral;
        }

        if (side.IsAtWarWith(Hero.MainHero.MapFaction))
        {
            return StorySide.Enemy;
        }

        return side == Hero.MainHero.MapFaction ? StorySide.SameRealm : StorySide.Neutral;
    }

    private InquiryElement CreateElement(Story story, string text, int index)
    {
        var answer = story.Event.Answers[index];
        var isAffordable = answer.IsAffordable(Gold);
        var effects = answer.DescribeEffects(story.Person.Name);
        return new InquiryElement(index, $"{text} [{effects}]", null, isAffordable, isAffordable ? effects : "Не хватает денег");
    }

    private void CreateBandits(int count)
    {
        var clan = Clan.BanditFactions.First(faction => faction.StringId == LootersId);
        var center = MobileParty.MainParty.Position;
        var position = NavigationHelper.FindReachablePointAroundPosition(center, MobileParty.NavigationType.Default, MaxBanditDistance, MinBanditDistance);
        var home = SettlementHelper.FindNearestSettlementToPoint(in center, settlement => settlement.IsVillage);
        var party = BanditPartyComponent.CreateLooterParty($"{clan.StringId}_1", clan, home, false, null, position);
        party.MemberRoster.AddToCounts(clan.Culture.BanditBandit ?? clan.BasicTroop, count);
        party.ActualClan = clan;
        party.InitializePartyTrade(count * GoldPerBandit);
        party.ItemRoster.AddToCounts(DefaultItems.Grain, Math.Max(1, count * BanditFoodDays / 20));
        party.Party.SetVisualAsDirty();
        party.SetMovePatrolAroundPoint(center, MobileParty.NavigationType.Default);
    }
}

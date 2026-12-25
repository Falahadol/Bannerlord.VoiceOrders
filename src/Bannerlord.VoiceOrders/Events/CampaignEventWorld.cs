using System;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Bannerlord.VoiceOrders.Events;

internal sealed class CampaignEventWorld : IEventWorld
{
    private readonly LordMeetings _meetings;
    private readonly Action<string> _record;

    public CampaignEventWorld(LordMeetings meetings, Action<string> record)
    {
        _meetings = meetings;
        _record = record;
    }

    public double Today => CampaignTime.Now.ToDays;

    public int PlayerGold => Hero.MainHero.Gold;

    public int PlayerClanTier => Clan.PlayerClan.Tier;

    public static Hero? Find(string person) => Campaign.Current.CampaignObjectManager.Find<Hero>(person);

    public int GoldOf(string person) => Find(person)?.Gold ?? 0;

    public int RelationWithPlayer(string person) => (int)(Find(person)?.GetRelationWithPlayer() ?? 0);

    public int ClanTierOf(string person) => Find(person)?.Clan?.Tier ?? 0;

    public string NameOf(string person) => LordFactsReader.TextOrNull(Find(person)?.Name) ?? "неизвестный";

    public bool IsFemale(string person) => Find(person)?.IsFemale ?? false;

    public void ChangeRelation(string person, int amount)
    {
        if (Find(person) is { IsAlive: true } hero)
        {
            ChangeRelationAction.ApplyPlayerRelation(hero, amount);
        }
    }

    public void Pay(string from, int amount) => GiveGoldAction.ApplyBetweenCharacters(Find(from), Hero.MainHero, amount);

    public void TakeFromPlayer(string? to, int amount) => GiveGoldAction.ApplyBetweenCharacters(Hero.MainHero, to is null ? null : Find(to), amount);

    public void Transfer(string from, string? to, int amount) => GiveGoldAction.ApplyBetweenCharacters(Find(from), to is null ? null : Find(to), amount);

    public void ChangeRelationBetween(string person, string other, int amount)
    {
        if (Find(person) is { IsAlive: true } hero && Find(other) is { IsAlive: true } second)
        {
            ChangeRelationAction.ApplyRelationChangeBetweenHeroes(hero, second, amount, false);
        }
    }

    public void Mention(string news)
    {
        InformationManager.DisplayMessage(new InformationMessage(news));
        _record($"events: {news}");
    }

    public void Remember(string person, string what)
    {
        _meetings.OpenArchive(person).Keep(new[] { new TalkLine(TalkSpeaker.Outcome, what) });
        _record($"events: {NameOf(person)} remembers: {what}");
    }

    public void Tell(string news)
    {
        MBInformationManager.AddQuickInformation(new TextObject("{=!}{NEWS}").SetTextVariable("NEWS", news));
        InformationManager.DisplayMessage(new InformationMessage(news));
        _record($"events: {news}");
    }

    public void LetEscape(string person)
    {
        if (Find(person) is { IsPrisoner: true } hero)
        {
            EndCaptivityAction.ApplyByEscape(hero);
        }
    }

    public void Free(string person, string holder)
    {
        if (Find(person) is { IsPrisoner: true } prisoner
            && prisoner.PartyBelongedToAsPrisoner is { } prison
            && Find(holder) is { } host
            && prison.MapFaction == host.MapFaction
            && !prison.MapFaction.IsAtWarWith(prisoner.MapFaction))
        {
            EndCaptivityAction.ApplyByReleasedByChoice(prisoner, host);
        }
    }

    public void Mark(string person)
    {
        if (Find(person)?.PartyBelongedTo is { } party)
        {
            Campaign.Current.VisualTrackerManager.RegisterObject(party);
        }
    }

    public void Unmark(string person)
    {
        if (Find(person)?.PartyBelongedTo is { } party)
        {
            Campaign.Current.VisualTrackerManager.RemoveTrackedObject(party);
        }
    }
}

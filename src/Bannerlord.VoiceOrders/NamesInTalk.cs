using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace Bannerlord.VoiceOrders;

internal static class NamesInTalk
{
    private const int ClosestRelatives = 12;
    private const int NearestVillages = 30;
    private const string CastleWord = "Замок ";

    public static IReadOnlyList<string> Of(Hero? partner)
    {
        var player = Hero.MainHero;
        var here = Settlement.CurrentSettlement;
        var realm = partner?.Clan?.Kingdom ?? here?.MapFaction as Kingdom;
        var names = new List<TextObject?>();
        if (partner is not null)
        {
            names.Add(NameOf(partner));
            names.AddRange(FamilyTree.Of(partner).Where(relative => relative.Hero.IsAlive).Take(ClosestRelatives).Select(relative => NameOf(relative.Hero)));
            names.Add(partner.Clan?.Name);
        }

        names.Add(NameOf(player));
        names.Add(player.Clan?.Name);
        names.Add(here?.Name);
        names.Add(partner?.LastKnownClosestSettlement?.Name);
        names.AddRange(partner?.Clan?.Fiefs.Select(fief => fief.Name) ?? Enumerable.Empty<TextObject>());
        names.AddRange(here?.Notables.Select(NameOf) ?? Enumerable.Empty<TextObject?>());
        names.AddRange(Kingdom.All.Where(kingdom => !kingdom.IsEliminated).OrderByDescending(kingdom => kingdom == realm).SelectMany(kingdom => new[] { kingdom.Leader is { } leader ? NameOf(leader) : null, kingdom.Name }));
        if (realm is not null)
        {
            names.AddRange(realm.Clans.SelectMany(clan => new[] { clan.Leader is { } leader ? NameOf(leader) : null, clan.Name }));
        }

        names.AddRange(Town.AllTowns.OrderByDescending(town => town.MapFaction == realm).Select(town => town.Name));
        names.AddRange(Town.AllCastles.Select(castle => castle.Name));
        names.AddRange(FindNearestVillages().Select(village => village.Name));
        names.AddRange(Clan.NonBanditFactions.Where(clan => !clan.IsEliminated).Select(clan => clan.Name));
        names.AddRange(realm?.Clans.SelectMany(clan => clan.Heroes).Where(hero => hero.IsAlive).Select(NameOf) ?? Enumerable.Empty<TextObject?>());
        return names.Select(LordFactsReader.TextOrNull).OfType<string>().Select(DropCastleWord).Where(name => name.Length > 0).Distinct().ToList();
    }

    private static IEnumerable<Settlement> FindNearestVillages()
    {
        if (MobileParty.MainParty is not { } party)
        {
            return Enumerable.Empty<Settlement>();
        }

        var here = party.GetPosition2D;
        return Settlement.All.Where(settlement => settlement.IsVillage).OrderBy(village => village.GetPosition2D.DistanceSquared(here)).Take(NearestVillages);
    }

    private static string DropCastleWord(string name) => name.StartsWith(CastleWord, StringComparison.Ordinal) ? name.Substring(CastleWord.Length) : name;

    private static TextObject? NameOf(Hero hero) => hero.FirstName ?? hero.Name;
}

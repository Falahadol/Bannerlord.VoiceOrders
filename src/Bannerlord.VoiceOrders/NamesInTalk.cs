using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace Bannerlord.VoiceOrders;

internal static class NamesInTalk
{
    private const int ClosestRelatives = 12;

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
        names.AddRange(realm?.Clans.SelectMany(clan => clan.Heroes).Where(hero => hero.IsAlive).Select(NameOf) ?? Enumerable.Empty<TextObject?>());
        return names.Select(LordFactsReader.TextOrNull).OfType<string>().Where(name => name.Length > 0).Distinct().ToList();
    }

    private static TextObject? NameOf(Hero hero) => hero.FirstName ?? hero.Name;
}

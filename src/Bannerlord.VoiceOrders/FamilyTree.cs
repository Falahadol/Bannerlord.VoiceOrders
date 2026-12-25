using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace Bannerlord.VoiceOrders;

internal static class FamilyTree
{
    public static IReadOnlyList<(string Kinship, Hero Hero)> Of(Hero hero)
    {
        var family = CloseOf(hero).ToList();
        family.AddRange(DistantOf(hero));
        return family
            .GroupBy(relative => relative.Hero)
            .Where(same => same.Key != hero)
            .Select(same => same.First())
            .ToList();
    }

    public static IEnumerable<(string Kinship, Hero Hero)> CloseOf(Hero hero)
    {
        var family = new List<(string Kinship, Hero? Hero)> { (hero.IsFemale ? "муж" : "жена", hero.Spouse) };
        family.AddRange(hero.Children.Select(child => (Name(child, "сын", "дочь"), (Hero?)child)));
        family.Add(("отец", hero.Father));
        family.Add(("мать", hero.Mother));
        family.AddRange(hero.Siblings.Select(sibling => (Name(sibling, "брат", "сестра"), (Hero?)sibling)));
        family.AddRange(hero.ExSpouses.Select(spouse => (NameFormerSpouse(spouse), (Hero?)spouse)));
        return family.Where(relative => relative.Hero is not null).Select(relative => (relative.Kinship, relative.Hero!));
    }

    private static IEnumerable<(string Kinship, Hero Hero)> DistantOf(Hero hero)
    {
        var family = new List<(string Kinship, Hero? Hero)>();
        family.AddRange(hero.Children.Select(child => (child.IsFemale ? "зять" : "невестка", (Hero?)child.Spouse)));
        family.AddRange(hero.Children.SelectMany(child => child.Children).Select(grandchild => (Name(grandchild, "внук", "внучка"), (Hero?)grandchild)));
        family.AddRange(hero.Siblings.SelectMany(sibling => sibling.Children).Select(child => (Name(child, "племянник", "племянница"), (Hero?)child)));
        family.AddRange(hero.Siblings.Select(sibling => (sibling.IsFemale ? "муж сестры" : "жена брата", (Hero?)sibling.Spouse)));
        if (hero.Spouse is { } spouse)
        {
            var (father, mother, brother, sister) = hero.IsFemale ? ("свёкор", "свекровь", "брат мужа", "сестра мужа") : ("тесть", "тёща", "брат жены", "сестра жены");
            family.Add((father, spouse.Father));
            family.Add((mother, spouse.Mother));
            family.AddRange(spouse.Siblings.Select(sibling => (Name(sibling, brother, sister), (Hero?)sibling)));
        }

        foreach (var parent in new[] { hero.Father, hero.Mother }.OfType<Hero>())
        {
            family.AddRange(parent.Siblings.Select(sibling => (Name(sibling, "дядя", "тётя"), (Hero?)sibling)));
            family.Add(("дед", parent.Father));
            family.Add(("бабка", parent.Mother));
        }

        return family.Where(relative => relative.Hero is not null).Select(relative => (relative.Kinship, relative.Hero!));
    }

    private static string Name(Hero hero, string male, string female) => hero.IsFemale ? female : male;

    private static string NameFormerSpouse(Hero spouse) => spouse.IsDead ? Name(spouse, "покойный муж", "покойная жена") : Name(spouse, "бывший муж", "бывшая жена");
}

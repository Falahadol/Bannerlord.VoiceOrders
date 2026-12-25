using System;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class BattleReportText
{
    private const int MetersToTroops = 5;
    private const int MetersToEnemies = 10;

    public static string Before(string order, BattleReport? report)
    {
        if (report is not { Troops.Count: > 0 })
        {
            return order;
        }

        var troops = string.Join("\n", report.Troops.Select(Line));
        var enemy = report.Enemy is { } enemies ? $"\n{Line(enemies)}" : "";
        return $"Отряды:\n{troops}{enemy}\n\nПриказ: {order}";
    }

    private static string Line(TroopReport troop) =>
        $"{troop.Number} — {Name(troop.Kind)}, {troop.UnitCount} чел., {Place(troop)}, {Name(troop.Activity)}{(troop.IsNearestToEnemy ? ", ближе всех к врагу" : "")}";

    private static string Place(TroopReport troop) =>
        troop.SurroundsPlayer ? "рядом" : $"{Name(troop.Bearing)} {Rounded(troop.Distance, MetersToTroops)} м";

    private static string Line(EnemyReport enemy) =>
        $"Враг: {string.Join(", ", enemy.UnitCounts.Select(units => $"{Name(units.Kind)} {units.Count}"))}; {Name(enemy.Bearing)} {Rounded(enemy.Distance, MetersToEnemies)} м";

    private static int Rounded(float meters, int step) => Math.Max(1, (int)Math.Round(meters / step)) * step;

    private static string Name(FormationKind kind) =>
        kind switch
        {
            FormationKind.Infantry => "пехота",
            FormationKind.Ranged => "лучники",
            FormationKind.Cavalry => "конница",
            FormationKind.HorseArcher => "конные лучники",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
        };

    private static string Name(Bearing bearing) =>
        bearing switch
        {
            Bearing.Ahead => "впереди",
            Bearing.AheadRight => "впереди справа",
            Bearing.Right => "справа",
            Bearing.BehindRight => "сзади справа",
            Bearing.Behind => "сзади",
            Bearing.BehindLeft => "сзади слева",
            Bearing.Left => "слева",
            Bearing.AheadLeft => "впереди слева",
            _ => throw new ArgumentOutOfRangeException(nameof(bearing), bearing, null)
        };

    private static string Name(TroopActivity activity) =>
        activity switch
        {
            TroopActivity.Standing => "стоит",
            TroopActivity.Moving => "движется",
            TroopActivity.FollowingPlayer => "идёт за тобой",
            TroopActivity.Shooting => "стреляет",
            TroopActivity.Fighting => "дерётся",
            _ => throw new ArgumentOutOfRangeException(nameof(activity), activity, null)
        };
}

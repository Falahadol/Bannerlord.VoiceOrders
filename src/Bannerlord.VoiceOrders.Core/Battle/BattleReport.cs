using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Battle;

public sealed class BattleReport
{
    private BattleReport(IReadOnlyList<TroopReport> troops, EnemyReport? enemy, bool isAssault)
    {
        Troops = troops;
        Enemy = enemy;
        IsAssault = isAssault;
    }

    public IReadOnlyList<TroopReport> Troops { get; }

    public EnemyReport? Enemy { get; }

    public bool IsAssault { get; }

    internal BattleReport OnlyOf(FormationKind kind) => new(Troops.Where(troop => troop.Kind == kind).ToList(), null, IsAssault);

    public static BattleReport Of(IBattlefield field, Viewpoint player)
    {
        var troops = field.CommandedTroops
            .Where(troop => troop.UnitCount > 0)
            .OrderBy(troop => troop.Number)
            .ToList();
        var enemies = field.EnemyTroops.OfKind(FormationKind.All);
        var nearest = enemies.Count > 0 && troops.Count > 1 ? troops.OrderBy(DistanceToEnemy).First() : null;
        return new BattleReport(troops.Select(troop => new TroopReport(troop, player, troop == nearest)).ToList(), enemies.Count > 0 ? new EnemyReport(enemies, player) : null, field.Siege is { IsDefense: false });

        float DistanceToEnemy(ITroop troop) => enemies.Min(enemy => TroopArea.Of(enemy).DistanceTo(troop.Position));
    }
}

public sealed class TroopReport
{
    internal TroopReport(ITroop troop, Viewpoint player, bool isNearestToEnemy)
    {
        IsNearestToEnemy = isNearestToEnemy;
        Number = troop.Number;
        Kind = troop.Kind;
        UnitCount = troop.UnitCount;
        Bearing = player.BearingOf(troop.Position);
        Distance = player.Position.DistanceTo(troop.Position);
        SurroundsPlayer = TroopArea.Of(troop).DistanceTo(player.Position) == 0;
        Activity = ActivityOf(troop);
    }

    public int Number { get; }

    public FormationKind Kind { get; }

    public int UnitCount { get; }

    public Bearing Bearing { get; }

    public float Distance { get; }

    public bool SurroundsPlayer { get; }

    public bool IsNearestToEnemy { get; }

    public TroopActivity Activity { get; }

    private static TroopActivity ActivityOf(ITroop troop) =>
        troop switch
        {
            { IsInMelee: true } => TroopActivity.Fighting,
            { IsShooting: true } => TroopActivity.Shooting,
            { IsFollowingPlayer: true } => TroopActivity.FollowingPlayer,
            { IsMoving: true } => TroopActivity.Moving,
            _ => TroopActivity.Standing
        };
}

public sealed class EnemyReport
{
    internal EnemyReport(IReadOnlyList<ITroop> enemies, Viewpoint player)
    {
        var center = enemies.Center();
        UnitCounts = enemies
            .GroupBy(troop => troop.Kind)
            .OrderBy(troops => troops.Key)
            .Select(troops => (troops.Key, troops.Sum(troop => troop.UnitCount)))
            .ToList();
        Bearing = player.BearingOf(center);
        Distance = player.Position.DistanceTo(center);
    }

    public IReadOnlyList<(FormationKind Kind, int Count)> UnitCounts { get; }

    public Bearing Bearing { get; }

    public float Distance { get; }
}

public enum TroopActivity
{
    Standing,
    Moving,
    FollowingPlayer,
    Shooting,
    Fighting
}

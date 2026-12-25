using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class Surrounding : IDuty
{
    private static readonly Approach[] Places = [Approach.Front, Approach.Rear, Approach.Left, Approach.Right];

    private readonly March _march;

    private Surrounding(March march) => _march = march;

    public bool IsBegun => _march.IsComplete;

    public bool HasLostTarget => _march.HasLostTarget;

    public static IEnumerable<(IDuty Duty, List<ITroop> Troops)> Of(IBattlefield field, IReadOnlyList<ITroop> troops, FormationKind enemy, StepDistance? distance, float now)
    {
        var free = new List<Approach>();
        foreach (var troop in troops.OrderBy(troop => troop.IsShooter()).ThenBy(troop => troop.Kind))
        {
            if (free.Count == 0)
            {
                free.AddRange(Places);
            }

            var wanted = UsualPlace(troop);
            var place = free.Contains(wanted) ? wanted : free[0];
            free.Remove(place);
            var group = new List<ITroop> { troop };
            yield return (new Surrounding(March.Along(field, group, new RouteToEnemy(field, group, enemy, place, distance), now)), group);
        }
    }

    public void Tick(float now) => _march.Tick(now);

    private static Approach UsualPlace(ITroop troop) =>
        troop.Kind switch
        {
            FormationKind.Cavalry => Approach.Rear,
            FormationKind.HorseArcher => Approach.Left,
            FormationKind.Ranged => Approach.Right,
            _ => Approach.Front
        };
}

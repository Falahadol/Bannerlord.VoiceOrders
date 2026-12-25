using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class Crews
{
    private readonly IBattlefield _field;
    private readonly Dictionary<ISiegeObject, VoicePlan> _sentBy = new();
    private readonly HashSet<ISiegeObject> _reserved = new();

    public Crews(IBattlefield field) => _field = field;

    public void Man(VoicePlan plan, IReadOnlyList<ITroop> troops, ISiegeObject siegeObject)
    {
        Reserve(siegeObject);
        if (siegeObject.Kind != SiegeObjectKind.Ladder && !IsSentBy(plan, siegeObject))
        {
            Relieve(_field.CommandedTroops.Where(siegeObject.IsMannedBy).Except(troops).ToList(), siegeObject);
        }

        _sentBy[siegeObject] = plan;
        var free = troops.Where(troop => !siegeObject.IsAssignedTo(troop)).ToList();
        if (free.Count > 0)
        {
            _field.Siege!.Man(free, siegeObject);
        }
    }

    public void ManAlso(VoicePlan plan, IReadOnlyList<ITroop> troops, ISiegeObject siegeObject)
    {
        Reserve(siegeObject);
        _sentBy[siegeObject] = plan;
        foreach (var troop in troops.Where(troop => !siegeObject.IsMannedBy(troop)))
        {
            _field.Siege!.Reinforce(troop, siegeObject);
        }
    }

    public void Leave(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject)
    {
        Reserve(siegeObject);
        _sentBy.Remove(siegeObject);
        _field.Siege!.Leave(troops, siegeObject);
    }

    public void Dismiss(VoicePlan plan, IReadOnlyList<ITroop> troops)
    {
        if (_field.Siege is not { } siege)
        {
            return;
        }

        foreach (var siegeObject in siege.Objects.Where(siegeObject => !IsSentBy(plan, siegeObject)))
        {
            var crew = troops.Where(siegeObject.IsMannedBy).ToList();
            if (crew.Count > 0)
            {
                Reserve(siegeObject);
                _sentBy.Remove(siegeObject);
                Relieve(crew, siegeObject);
            }
        }
    }

    public void FreeFromFinishedWork(IReadOnlyList<ITroop> troops)
    {
        foreach (var siegeObject in _field.Siege!.Objects.Where(siegeObject => siegeObject.State is SiegeObjectState.Finished or SiegeObjectState.Climbable))
        {
            Relieve(troops.Where(siegeObject.IsMannedBy).ToList(), siegeObject);
        }
    }

    public void Tick()
    {
        if (_field.Siege is not { } siege)
        {
            return;
        }

        foreach (var siegeObject in _sentBy.Keys.Where(siegeObject => siegeObject.State == SiegeObjectState.Ready))
        {
            var helpers = siege.Helpers;
            var crew = _field.FriendlyTroops.Union(helpers).Where(siegeObject.IsMannedBy).ToList();
            var free = helpers.Except(crew).ToList();
            if (free.Count > 0 && crew.Sum(troop => troop.UnitCount) < siegeObject.CrewSize)
            {
                siege.Reinforce(free.OrderBy(troop => troop.Position.DistanceTo(siegeObject.Position)).First(), siegeObject);
            }
        }
    }

    public void ReturnToTheGame()
    {
        foreach (var siegeObject in _reserved)
        {
            _field.Siege?.Release(siegeObject);
        }

        _reserved.Clear();
        _sentBy.Clear();
    }

    private bool IsSentBy(VoicePlan plan, ISiegeObject siegeObject) => _sentBy.TryGetValue(siegeObject, out var sentBy) && sentBy == plan;

    private void Reserve(ISiegeObject siegeObject)
    {
        _reserved.Add(siegeObject);
        _field.Siege!.Reserve(siegeObject);
    }

    private void Relieve(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject)
    {
        if (troops.Count > 0)
        {
            _field.Siege!.Relieve(troops, siegeObject);
        }
    }
}

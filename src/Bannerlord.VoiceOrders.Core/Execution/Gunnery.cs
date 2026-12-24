using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class Gunnery
{
    private const float SecondsBetweenChecks = 2;

    private readonly IBattlefield _field;
    private readonly List<ISiegeObject> _targets = new();
    private readonly HashSet<ISiegeObject> _marked = new();
    private VoicePlan? _namedBy;
    private float? _checkedAt;

    public Gunnery(IBattlefield field) => _field = field;

    public static bool IsGunManned(ISiege siege, IReadOnlyCollection<ITroop> troops) =>
        siege.Objects.OfKind(SiegeObjectKind.SiegeEngine).Any(gun => gun.IsOurs && gun.State == SiegeObjectState.Ready && troops.Any(gun.IsMannedBy));

    public void ShootAt(VoicePlan plan, IEnumerable<ISiegeObject> targets)
    {
        if (_namedBy != plan)
        {
            ShootAtWill();
            _namedBy = plan;
        }

        _targets.AddRange(targets.Except(_targets));
        _checkedAt = null;
    }

    public void ShootAtWill()
    {
        _targets.Clear();
        _namedBy = null;
        Mark([]);
    }

    public void Tick(float now)
    {
        if (_targets.RemoveAll(target => target.State != SiegeObjectState.Ready) == 0 && now - _checkedAt < SecondsBetweenChecks)
        {
            return;
        }

        _checkedAt = now;
        Mark(ChooseReachable());
    }

    private IReadOnlyCollection<ISiegeObject> ChooseReachable()
    {
        var chosen = new List<ISiegeObject>();
        HashSet<ISiegeObject>? guns = null;
        foreach (var (target, reaching) in _targets
            .Select(target => (Target: target, Guns: _field.Siege!.GunsReaching(target)))
            .Where(aim => aim.Guns.Count > 0)
            .OrderByDescending(aim => aim.Guns.Count))
        {
            guns ??= [.. reaching];
            if (guns.IsSubsetOf(reaching))
            {
                chosen.Add(target);
            }
        }

        return chosen;
    }

    private void Mark(IReadOnlyCollection<ISiegeObject> targets)
    {
        foreach (var target in _marked.Except(targets).ToList())
        {
            _field.Siege?.Unmark(target);
            _marked.Remove(target);
        }

        foreach (var target in targets.Where(_marked.Add))
        {
            _field.Siege!.Mark(target);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Events;

public sealed class GrudgeBook
{
    private const int Serious = 2;

    private readonly List<Grudge> _grudges;

    public GrudgeBook(IEnumerable<Grudge> grudges) => _grudges = grudges.ToList();

    public IReadOnlyList<Grudge> All => _grudges;

    public void Add(Grudge grudge)
    {
        if (grudge.Holder == grudge.Offender)
        {
            return;
        }

        _grudges.RemoveAll(old => !old.IsAliveOn(grudge.Day));
        _grudges.Add(grudge);
    }

    public IReadOnlyList<Grudge> Between(string holder, string offender, double today) =>
        _grudges.Where(grudge => grudge.IsBetween(holder, offender) && grudge.IsAliveOn(today)).OrderByDescending(grudge => grudge.Strength).ThenByDescending(grudge => grudge.Day).ToList();

    public string? FindWorstOffender(string holder, double today, Func<string, bool> isPossible) =>
        _grudges
            .Where(grudge => grudge.Holder == holder && grudge.IsAliveOn(today))
            .GroupBy(grudge => grudge.Offender)
            .Where(IsUnbearable)
            .OrderByDescending(same => same.Sum(grudge => grudge.Strength))
            .Select(same => same.Key)
            .FirstOrDefault(isPossible);

    public IReadOnlyList<string> FindHaters(string offender, double today) =>
        _grudges
            .Where(grudge => grudge.Offender == offender && grudge.IsAliveOn(today))
            .GroupBy(grudge => grudge.Holder)
            .Where(IsUnbearable)
            .OrderByDescending(same => same.Sum(grudge => grudge.Strength))
            .Select(same => same.Key)
            .ToList();

    public IReadOnlyList<(string Holder, string Offender)> FindUnbearable(double today) =>
        _grudges
            .Where(grudge => grudge.IsAliveOn(today))
            .GroupBy(grudge => (grudge.Holder, grudge.Offender))
            .Where(IsUnbearable)
            .Select(same => same.Key)
            .ToList();

    public void Settle(string holder, string offender) => _grudges.RemoveAll(grudge => grudge.IsBetween(holder, offender));

    public void Forget(string person) => _grudges.RemoveAll(grudge => grudge.Concerns(person));

    private static bool IsUnbearable(IEnumerable<Grudge> grudges)
    {
        var serious = grudges.Where(grudge => grudge.Strength >= Serious).ToList();
        return serious.Count > 1 || serious.Any(grudge => grudge.Strength >= Grudge.Heavy);
    }
}

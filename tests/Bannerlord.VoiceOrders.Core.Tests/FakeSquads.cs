using System.Collections.Generic;
using Bannerlord.VoiceOrders.Core.Events;

namespace Bannerlord.VoiceOrders.Core.Tests;

internal sealed class FakeSquads : ISquads
{
    public List<(string Target, double Strength)> Sent { get; } = new();

    public List<string> Dismissed { get; } = new();

    public List<(string Prisoner, string Customer)> HandedOver { get; } = new();

    public List<string> Released { get; } = new();

    public bool IsHuntPossible { get; set; } = true;

    public bool CanHunt(string customer, string target) => IsHuntPossible;

    public string? SendAfter(string customer, string target, double strength)
    {
        Sent.Add((target, strength));
        return $"captain{Sent.Count}";
    }

    public void Dismiss(string captain) => Dismissed.Add(captain);

    public void HandOver(string prisoner, string customer) => HandedOver.Add((prisoner, customer));

    public void Release(string prisoner) => Released.Add(prisoner);
}

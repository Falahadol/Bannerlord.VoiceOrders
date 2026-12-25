using System.Collections.Generic;
using Bannerlord.VoiceOrders.Core.Events;

namespace Bannerlord.VoiceOrders.Core.Tests;

internal sealed class FakeHunters : IHunters
{
    public List<double> Sent { get; } = new();

    public List<string> Dismissed { get; } = new();

    public List<string> Killed { get; } = new();

    public List<string> Bound { get; } = new();

    public bool IsPlayerReachable { get; set; } = true;

    public bool IsPlayerFree { get; set; } = true;

    public string? Rider { get; set; }

    public List<string> Riding { get; } = new();

    public int PlayerCharm { get; set; }

    public bool CanBeOrdered { get; set; } = true;

    public bool IsEnemy { get; set; } = true;

    public bool CanOrder(string customer) => CanBeOrdered;

    public bool IsStillEnemy(string customer) => IsEnemy;

    public string? Send(string customer, double strength)
    {
        Sent.Add(strength);
        return $"captain{Sent.Count}";
    }

    public void Dismiss(string captain) => Dismissed.Add(captain);

    public void Bind(string captain) => Bound.Add(captain);

    public void Kill(string captain) => Killed.Add(captain);

    public string? FindRider(string customer) => Rider;

    public void Ride(string lord) => Riding.Add(lord);

    public void StopRiding(string lord) => Riding.Remove(lord);
}

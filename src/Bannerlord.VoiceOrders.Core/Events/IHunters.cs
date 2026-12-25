namespace Bannerlord.VoiceOrders.Core.Events;

public interface IHunters
{
    bool IsPlayerReachable { get; }

    bool IsPlayerFree { get; }

    int PlayerCharm { get; }

    bool CanOrder(string customer);

    bool IsStillEnemy(string customer);

    string? Send(string customer, double strength);

    void Dismiss(string captain);

    void Bind(string captain);

    void Kill(string captain);

    string? FindRider(string customer);

    void Ride(string lord);

    void StopRiding(string lord);
}

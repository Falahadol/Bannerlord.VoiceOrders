namespace Bannerlord.VoiceOrders.Core.Events;

public interface IHunters
{
    bool IsPlayerReachable { get; }

    int PlayerCharm { get; }

    bool CanOrder(string customer);

    bool IsStillEnemy(string customer);

    string? Send(string customer, double strength);

    void Dismiss(string captain);

    void Kill(string captain);
}

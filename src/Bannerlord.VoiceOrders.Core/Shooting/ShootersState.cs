namespace Bannerlord.VoiceOrders.Core.Shooting;

public readonly struct ShootersState
{
    public ShootersState(int count, int ready, bool areAboutToShoot)
    {
        Count = count;
        Ready = ready;
        AreAboutToShoot = areAboutToShoot;
    }

    public int Count { get; }

    public int Ready { get; }

    public bool AreAboutToShoot { get; }
}

namespace Bannerlord.VoiceOrders.Core.Shooting;

public interface IShooters
{
    int Count { get; }

    int CountReady(float now);

    bool AreAboutToShoot(float now);

    void Aim();

    void Shoot(float now);

    void ShootAtWill();
}

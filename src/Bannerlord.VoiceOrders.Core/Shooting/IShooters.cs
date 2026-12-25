namespace Bannerlord.VoiceOrders.Core.Shooting;

public interface IShooters
{
    ShootersState Aim(float now);

    void Shoot(float now);

    void ShootAtWill();
}

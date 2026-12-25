namespace Bannerlord.VoiceOrders.Core.Shooting;

public sealed class TroopFire
{
    private readonly IShooters _shooters;
    private VolleyFire? _volley;

    public TroopFire(IShooters shooters) => _shooters = shooters;

    public bool IsUnderCommand => _volley is { IsOver: false };

    public bool IsAiming => _volley is { IsAiming: true };

    public bool IsShotPending => _volley is { IsShotPending: true };

    public void Aim(float now) => _volley = IsAiming ? _volley : VolleyFire.OnCommand(_shooters, now);

    public void Volley(float now)
    {
        if (IsUnderCommand)
        {
            _volley!.Shoot(now);
        }
        else
        {
            _volley = VolleyFire.Once(_shooters, now);
        }
    }

    public void FireInVolleys(float now) => _volley = VolleyFire.Repeated(_shooters, now);

    public void Tick(float now) => _volley?.Tick(now);

    public void Stop()
    {
        if (IsUnderCommand)
        {
            _volley!.Stop();
        }
    }
}

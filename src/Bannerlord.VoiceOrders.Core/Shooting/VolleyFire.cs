using System;

namespace Bannerlord.VoiceOrders.Core.Shooting;

public sealed class VolleyFire
{
    private const float ShareOfReady = 0.8f;
    private const float ShareToShootAtOnce = 0.5f;
    private const float PatienceWithTheLast = 5;
    private const float PatienceWithEveryone = 10;

    private readonly IShooters _shooters;
    private readonly bool _isRepeated;
    private Phase _phase = Phase.Aiming;
    private bool _aimsAfterwards = true;
    private float _gatheringSince;
    private float? _firstReadyAt;

    private VolleyFire(IShooters shooters, bool isRepeated, float now)
    {
        _shooters = shooters;
        _isRepeated = isRepeated;
        _shooters.Aim(now);
    }

    private enum Phase
    {
        Aiming,
        Gathering,
        Shooting,
        Over
    }

    public bool IsOver => _phase == Phase.Over;

    public bool IsAiming => _phase == Phase.Aiming;

    public bool IsShotPending => !_isRepeated && _phase is Phase.Gathering or Phase.Shooting;

    public static VolleyFire OnCommand(IShooters shooters, float now) => new(shooters, false, now);

    public static VolleyFire Once(IShooters shooters, float now)
    {
        var fire = new VolleyFire(shooters, false, now) { _aimsAfterwards = false };
        fire.Gather(now);
        return fire;
    }

    public static VolleyFire Repeated(IShooters shooters, float now)
    {
        var fire = new VolleyFire(shooters, true, now);
        fire.Gather(now);
        return fire;
    }

    public void Shoot(float now)
    {
        if (IsOver)
        {
            throw new InvalidOperationException("The volley is over.");
        }

        if (IsAiming && _shooters.Aim(now) is var archers && archers.Ready < archers.Count * ShareToShootAtOnce)
        {
            Gather(now);
            return;
        }

        ShootNow(now);
    }

    public void Tick(float now)
    {
        if (IsOver)
        {
            return;
        }

        var archers = _shooters.Aim(now);
        if (_phase == Phase.Gathering)
        {
            WaitForTheRest(archers, now);
        }
        else if (_phase == Phase.Shooting && !archers.AreAboutToShoot)
        {
            Finish(now);
        }
    }

    public void Stop()
    {
        _phase = Phase.Over;
        _shooters.ShootAtWill();
    }

    private void ShootNow(float now)
    {
        _phase = Phase.Shooting;
        _shooters.Shoot(now);
    }

    private void Gather(float now)
    {
        _phase = Phase.Gathering;
        _gatheringSince = now;
        _firstReadyAt = null;
    }

    private void WaitForTheRest(ShootersState archers, float now)
    {
        if (archers.Ready == 0)
        {
            _firstReadyAt = null;
            if (!_isRepeated && (archers.Count == 0 || now - _gatheringSince >= PatienceWithEveryone))
            {
                Finish(now);
            }

            return;
        }

        _firstReadyAt ??= now;
        if (archers.Ready >= archers.Count * ShareOfReady || now - _firstReadyAt >= PatienceWithTheLast)
        {
            ShootNow(now);
        }
    }

    private void Finish(float now)
    {
        if (_isRepeated)
        {
            Gather(now);
        }
        else if (_aimsAfterwards)
        {
            _phase = Phase.Aiming;
        }
        else
        {
            Stop();
        }
    }
}

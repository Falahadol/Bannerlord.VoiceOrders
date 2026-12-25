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

    private VolleyFire(IShooters shooters, bool isRepeated)
    {
        _shooters = shooters;
        _isRepeated = isRepeated;
        _shooters.Aim();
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

    public static VolleyFire OnCommand(IShooters shooters) => new(shooters, false);

    public static VolleyFire Once(IShooters shooters, float now)
    {
        var fire = new VolleyFire(shooters, false) { _aimsAfterwards = false };
        fire.Gather(now);
        return fire;
    }

    public static VolleyFire Repeated(IShooters shooters, float now)
    {
        var fire = new VolleyFire(shooters, true);
        fire.Gather(now);
        return fire;
    }

    public void Shoot(float now)
    {
        if (IsOver)
        {
            throw new InvalidOperationException("The volley is over.");
        }

        if (IsAiming && _shooters.CountReady(now) < _shooters.Count * ShareToShootAtOnce)
        {
            Gather(now);
            return;
        }

        _phase = Phase.Shooting;
        _shooters.Shoot(now);
    }

    public void Tick(float now)
    {
        if (IsOver)
        {
            return;
        }

        _shooters.Aim();
        if (_phase == Phase.Gathering)
        {
            WaitForTheRest(now);
        }
        else if (_phase == Phase.Shooting && !_shooters.AreAboutToShoot(now))
        {
            Finish(now);
        }
    }

    public void Stop()
    {
        _phase = Phase.Over;
        _shooters.ShootAtWill();
    }

    private void Gather(float now)
    {
        _phase = Phase.Gathering;
        _gatheringSince = now;
        _firstReadyAt = null;
    }

    private void WaitForTheRest(float now)
    {
        var ready = _shooters.CountReady(now);
        if (ready == 0)
        {
            _firstReadyAt = null;
            if (!_isRepeated && (_shooters.Count == 0 || now - _gatheringSince >= PatienceWithEveryone))
            {
                Finish(now);
            }

            return;
        }

        _firstReadyAt ??= now;
        if (ready >= _shooters.Count * ShareOfReady || now - _firstReadyAt >= PatienceWithTheLast)
        {
            Shoot(now);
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

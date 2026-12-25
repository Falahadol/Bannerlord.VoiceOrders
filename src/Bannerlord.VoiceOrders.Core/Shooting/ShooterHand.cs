namespace Bannerlord.VoiceOrders.Core.Shooting;

public sealed class ShooterHand
{
    public const float SecondsToShoot = 3;
    private const float SecondsToDraw = 1.5f;

    private Command _command;
    private float _shootsUntil;
    private float? _drawnAt;
    private bool _isOnTarget;
    private bool _isLowering;
    private bool _hasDrawnToShoot;

    private enum Command
    {
        None,
        Aim,
        Shoot
    }

    public bool IsUnderCommand => _command != Command.None;

    public bool IsAboutToShoot(float now) => _command == Command.Shoot && now < _shootsUntil;

    public bool IsReady(float now) => !_isLowering && _drawnAt is { } drawnAt && (_isOnTarget || now - drawnAt >= SecondsToDraw);

    public void Aim()
    {
        if (_command == Command.None)
        {
            Forget();
            _command = Command.Aim;
        }
    }

    public void Shoot(float now)
    {
        _command = Command.Shoot;
        _shootsUntil = now + SecondsToShoot;
        _hasDrawnToShoot = false;
    }

    public void ShootAtWill()
    {
        Forget();
        _command = Command.None;
    }

    public HandMove Next(HandState state, bool wantsToKeepAiming, bool isGivingUp, float secondsBeforeTired, float now)
    {
        if (!IsUnderCommand)
        {
            return HandMove.OwnWill;
        }

        if (state != HandState.Drawn)
        {
            FinishShot(state, now);
            Forget();
            return HandMove.OwnWill;
        }

        _drawnAt ??= now;
        _isOnTarget |= !wantsToKeepAiming;
        if (_command == Command.Shoot)
        {
            return isGivingUp ? HandMove.OwnWill : TakeShot(now);
        }

        _isLowering |= now - _drawnAt >= secondsBeforeTired;
        return isGivingUp ? HandMove.OwnWill : _isLowering ? HandMove.Lower : HandMove.KeepDrawn;
    }

    private HandMove TakeShot(float now)
    {
        if (now >= _shootsUntil)
        {
            _command = Command.Aim;
            return HandMove.KeepDrawn;
        }

        _hasDrawnToShoot = true;
        return _isLowering ? HandMove.Lower : IsReady(now) ? HandMove.Loose : HandMove.OwnWill;
    }

    private void FinishShot(HandState state, float now)
    {
        if (_command == Command.Shoot && (now >= _shootsUntil || state == HandState.Loosing || (state == HandState.Reloading && _hasDrawnToShoot)))
        {
            _command = Command.Aim;
        }
    }

    private void Forget()
    {
        _drawnAt = null;
        _isOnTarget = false;
        _isLowering = false;
    }
}

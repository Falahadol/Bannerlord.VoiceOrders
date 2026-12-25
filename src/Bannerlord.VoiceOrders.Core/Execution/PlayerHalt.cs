using Bannerlord.VoiceOrders.Core.Battle;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class PlayerHalt
{
    private const float NoticeableWalk = 5;
    private const float NoticeableStep = 1;
    private const float HaltSeconds = 2;

    private readonly FieldVector _start;
    private FieldVector _place;
    private float _since;
    private bool _hasWalked;

    public PlayerHalt(FieldVector start, float now)
    {
        _start = start;
        _place = start;
        _since = now;
    }

    public bool HasHappened(FieldVector here, float now)
    {
        _hasWalked |= here.DistanceTo(_start) >= NoticeableWalk;
        if (here.DistanceTo(_place) >= NoticeableStep)
        {
            _place = here;
            _since = now;
        }

        return _hasWalked && now - _since >= HaltSeconds;
    }
}

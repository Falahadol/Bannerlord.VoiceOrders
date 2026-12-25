using Bannerlord.VoiceOrders.Core.Battle;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class Standstill
{
    private const float LongSeconds = 10;
    private const float NoticeableMove = 2;

    private FieldVector _place;
    private float _since;

    public Standstill(FieldVector place, float now)
    {
        _place = place;
        _since = now;
    }

    public void Restart(FieldVector place, float now)
    {
        _place = place;
        _since = now;
    }

    public bool IsLong(FieldVector here, float now)
    {
        if (here.DistanceTo(_place) >= NoticeableMove)
        {
            _place = here;
            _since = now;
        }

        return now - _since >= LongSeconds;
    }
}

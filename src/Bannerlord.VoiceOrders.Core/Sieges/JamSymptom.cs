using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;

namespace Bannerlord.VoiceOrders.Core.Sieges;

internal sealed class JamSymptom
{
    public JamSymptom(JamCause cause, string place, FieldVector position, IReadOnlyList<SiegeTroop> troops, int men, string signs)
    {
        Cause = cause;
        Place = place;
        Position = position;
        Troops = troops;
        Men = men;
        Signs = signs;
    }

    public JamCause Cause { get; }

    public string Place { get; }

    public FieldVector Position { get; }

    public IReadOnlyList<SiegeTroop> Troops { get; }

    public int Men { get; }

    public string Signs { get; }

    public (string Place, JamCause Cause) Key => (Place, Cause == JamCause.LadderTopBlocked ? JamCause.LadderQueueStands : Cause);

    public float LastOrderedAt => Troops.Max(troop => troop.OrderedAt);
}

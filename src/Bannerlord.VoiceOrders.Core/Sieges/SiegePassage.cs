using System.Collections.Generic;
using Bannerlord.VoiceOrders.Core.Battle;

namespace Bannerlord.VoiceOrders.Core.Sieges;

public sealed class SiegePassage
{
    public string Name { get; set; } = "";

    public FieldVector Position { get; set; }

    public bool IsUp { get; set; }

    public bool IsBeingRaised { get; set; }

    public bool IsTopFighting { get; set; }

    public int MenQueued { get; set; }

    public int MenAtFoot { get; set; }

    public int MenAtFootFighting { get; set; }

    public int MenAtTop { get; set; }

    public int MenWaitingBelow { get; set; }

    public ICollection<int> Climbers { get; set; } = new HashSet<int>();

    public ICollection<int> Troops { get; set; } = new HashSet<int>();
}

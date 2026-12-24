using System.Collections.Generic;
using Bannerlord.VoiceOrders.Core.Battle;

namespace Bannerlord.VoiceOrders.Core.Sieges;

public sealed class SiegeEngine
{
    public string Name { get; set; } = "";

    public FieldVector Position { get; set; }

    public bool IsTower { get; set; }

    public bool HasArrived { get; set; }

    public bool IsWorkDone { get; set; }

    public bool IsEnemyNear { get; set; }

    public bool IsAbandonedByOrder { get; set; }

    public int Crew { get; set; }

    public ICollection<int> Troops { get; set; } = new HashSet<int>();
}

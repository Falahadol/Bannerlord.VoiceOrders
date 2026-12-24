using System.Collections.Generic;

namespace Bannerlord.VoiceOrders.Core.Sieges;

public sealed class SiegeMoment
{
    public float Time { get; set; }

    public bool IsWayInsideOpen { get; set; }

    public bool IsOnlyInnerGateLeft { get; set; }

    public IReadOnlyList<SiegeTroop> Troops { get; set; } = [];

    public IReadOnlyList<SiegePassage> Passages { get; set; } = [];

    public IReadOnlyList<SiegeEngine> Engines { get; set; } = [];
}

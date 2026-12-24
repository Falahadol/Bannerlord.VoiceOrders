using System;
using System.Collections.Generic;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class LordState
{
    public int Troops { get; set; }

    public bool IsWounded { get; set; }

    public bool IsPrisoner { get; set; }

    public bool IsPrisonerOfPlayer { get; set; }

    public IReadOnlyList<string> Enemies { get; set; } = Array.Empty<string>();

    public string? PlayerRealm { get; set; }

    public bool IsPlayerRealmLeader { get; set; }

    public bool IsPlayerMercenary { get; set; }

    public int PlayerTroops { get; set; }

    public int Relation { get; set; }

    public bool IsAtWarWithPlayer { get; set; }
}

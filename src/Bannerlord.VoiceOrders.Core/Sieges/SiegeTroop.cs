using Bannerlord.VoiceOrders.Core.Battle;

namespace Bannerlord.VoiceOrders.Core.Sieges;

public sealed class SiegeTroop
{
    private const int MenPerFighterInFight = 10;

    public int Number { get; set; }

    public string Name { get; set; } = "";

    public TroopTask Task { get; set; }

    public bool HasArrived { get; set; }

    public FieldVector Position { get; set; }

    public int Men { get; set; }

    public int MenInside { get; set; }

    public int MenFighting { get; set; }

    public int MenAtMachines { get; set; }

    public GateToBreak? Gate { get; set; }

    public bool IsLedByAi { get; set; }

    public bool IsSentToLadder { get; set; }

    public float OrderedAt { get; set; } = float.MinValue;

    public bool IsFighting => MenFighting > 0 && MenFighting * MenPerFighterInFight >= Men;

    public bool MayStand => Task is TroopTask.Hold or TroopTask.Flee;
}

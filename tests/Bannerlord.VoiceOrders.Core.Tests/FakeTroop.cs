using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Tests;

internal sealed class FakeTroop : ITroop
{
    public static readonly FieldVector North = new(0, 1);
    public static readonly FieldVector South = new(0, -1);

    public FakeTroop(FormationKind kind, float x, float y)
    {
        Kind = kind;
        Position = new FieldVector(x, y);
    }

    public FieldVector? Goal { get; private set; }

    public FormationKind Kind { get; }

    public int Number { get; set; }

    public int UnitCount { get; set; } = 50;

    public FieldVector Position { get; set; }

    public FieldVector Facing { get; set; } = North;

    public float Width { get; set; } = 20;

    public float Depth { get; set; } = 4;

    public float MissileRange { get; set; }

    public bool HasArrived { get; set; } = true;

    public bool IsInMelee { get; set; }

    public bool HasMissiles { get; set; } = true;

    public bool IsShooting { get; set; }

    public bool IsFollowingPlayer { get; set; }

    public bool IsMoving { get; set; }

    public bool IsAiming { get; set; }

    public bool IsShotPending { get; set; }

    public void SetOut(FieldVector goal)
    {
        Goal = goal;
        HasArrived = false;
    }

    public void Walk(float distance)
    {
        if (Goal is not { } goal)
        {
            return;
        }

        HasArrived = Position.DistanceTo(goal) <= distance;
        Position = HasArrived ? goal : Position + (goal - Position).DirectionOr(Facing) * distance;
        Goal = HasArrived ? null : goal;
    }

    public override string ToString() => $"{Kind} at {Position}";
}

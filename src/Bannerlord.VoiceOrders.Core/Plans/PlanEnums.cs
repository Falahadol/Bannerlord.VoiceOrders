namespace Bannerlord.VoiceOrders.Core.Plans;

public enum OrderKind
{
    Move,
    MoveTo,
    FollowMe,
    Charge,
    Advance,
    FallBack,
    StandYourGround,
    Retreat,
    ArrangementLine,
    ArrangementCloseOrder,
    ArrangementLoose,
    ArrangementCircular,
    ArrangementSchiltron,
    ArrangementVee,
    ArrangementColumn,
    ArrangementScatter,
    FireAtWill,
    HoldFire,
    Mount,
    Dismount,
    LookAtEnemy,
    LookAtDirection,
    AIControlOn,
    AIControlOff
}

public enum FormationKind
{
    All,
    Infantry,
    Ranged,
    Cavalry,
    HorseArcher,
    Group1,
    Group2,
    Group3,
    Group4,
    Group5,
    Group6,
    Group7,
    Group8,
    Infantry1,
    Infantry2,
    Infantry3,
    Infantry4,
    Ranged1,
    Ranged2,
    Ranged3,
    Ranged4,
    Cavalry1,
    Cavalry2,
    Cavalry3,
    Cavalry4,
    HorseArcher1,
    HorseArcher2,
    HorseArcher3,
    HorseArcher4
}

public enum TargetSide
{
    Enemy,
    Own
}

public enum Approach
{
    Front,
    Left,
    Right,
    Rear
}

public enum WaitEvent
{
    Arrived,
    EnemyWithin,
    Elapsed,
    Engaged
}

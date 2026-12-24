namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class EnemyTroop
{
    public EnemyTroop(string name, int troops)
    {
        Name = name;
        Troops = troops;
    }

    public string Name { get; }

    public int Troops { get; }
}

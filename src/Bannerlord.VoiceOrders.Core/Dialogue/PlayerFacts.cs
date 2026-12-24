namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class PlayerFacts
{
    public string Name { get; set; } = "";

    public string Clan { get; set; } = "";

    public int ClanTier { get; set; }

    public string? Realm { get; set; }

    public bool IsRealmLeader { get; set; }

    public bool IsMercenary { get; set; }

    public int Troops { get; set; }

    public bool HasMetLord { get; set; }

    public int Relation { get; set; }

    public bool IsAtWarWithLord { get; set; }
}

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class PlayerFacts
{
    public string Name { get; set; } = "";

    public string Clan { get; set; } = "";

    public int ClanTier { get; set; }

    public bool? HasMetLord { get; set; }
}

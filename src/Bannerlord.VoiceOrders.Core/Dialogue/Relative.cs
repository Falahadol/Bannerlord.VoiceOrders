namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class Relative
{
    public string Kinship { get; set; } = "";

    public string Name { get; set; } = "";

    public int? Age { get; set; }

    public bool IsFemale { get; set; }

    public bool IsDead { get; set; }

    public bool IsPrisoner { get; set; }

    public bool IsPlayer { get; set; }

    public string? Spouse { get; set; }

    public string? Clan { get; set; }

    public string? Place { get; set; }
}

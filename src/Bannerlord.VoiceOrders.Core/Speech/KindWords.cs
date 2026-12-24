using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal sealed class KindWords
{
    public KindWords(FormationKind kind) => Kind = kind;

    public FormationKind Kind { get; }

    public string? Singular { get; set; }

    public string? SingularDative { get; set; }

    public string Plural { get; set; } = "";

    public string PluralDative { get; set; } = "";

    public string Genitive { get; set; } = "";
}

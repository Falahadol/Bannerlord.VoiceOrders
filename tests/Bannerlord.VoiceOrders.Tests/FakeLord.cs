using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Tests;

namespace Bannerlord.VoiceOrders.Tests;

internal sealed class FakeLord : IConversationLord
{
    public FakeTalkMenu Menu { get; } = new(new TalkOption("bye", new AnswerOption("Прощай.", true, "")));

    public object? Partner { get; set; }

    public ITalkMenu FindMenu() => Menu;

    public LordFacts ReadFacts() => new() { Name = "Дертерт" };

    public LordState ReadState() => new();

    public LordMemory? OpenMemory() => null;

    public string? TakeOutcome() => null;
}

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public interface IConversationLord
{
    object? Partner { get; }

    ITalkMenu? FindMenu();

    LordFacts ReadFacts();

    LordState ReadState();

    LordMemory? OpenMemory();

    string? TakeOutcome();
}

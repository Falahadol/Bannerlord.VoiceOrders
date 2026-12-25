using System.Collections.Generic;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public interface IConversationLord
{
    object? Partner { get; }

    ITalkMenu? FindMenu();

    LordFacts ReadFacts();

    IReadOnlyList<string> ReadNames();

    LordState ReadState();

    LordMemory? OpenMemory();

    string? TakeOutcome();

    void OnReplied(string reply);
}

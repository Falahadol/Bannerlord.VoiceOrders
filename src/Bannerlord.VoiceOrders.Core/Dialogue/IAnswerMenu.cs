using System.Collections.Generic;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public interface IAnswerMenu
{
    IReadOnlyList<AnswerOption> Answers { get; }

    bool IsOpen { get; }

    void Choose(int index);
}

using System.Collections.Generic;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public interface IAnswerMenu
{
    string PartnerLine { get; }

    IReadOnlyList<AnswerOption> Answers { get; }

    bool IsOpen { get; }

    void Choose(int index);
}

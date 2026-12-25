using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class AnswerQuestion
{
    public AnswerQuestion(string partnerLine, IReadOnlyList<string> answers)
    {
        PartnerLine = partnerLine;
        Answers = answers;
    }

    public string PartnerLine { get; }

    public IReadOnlyList<string> Answers { get; }

    public static AnswerQuestion From(IAnswerMenu menu) => new(menu.PartnerLine, menu.Answers.Select(answer => answer.Text).ToList());
}

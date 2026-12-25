using System.Collections.Generic;
using Bannerlord.VoiceOrders.Core.Dialogue;

namespace Bannerlord.VoiceOrders.Core.Tests;

internal sealed class FakeMenu : IAnswerMenu
{
    public FakeMenu(params AnswerOption[] answers) => Answers = answers;

    public string PartnerLine { get; set; } = "";

    public IReadOnlyList<AnswerOption> Answers { get; }

    public bool IsOpen { get; set; } = true;

    public List<int> Chosen { get; } = new();

    public void Choose(int index)
    {
        Chosen.Add(index);
        IsOpen = false;
    }
}

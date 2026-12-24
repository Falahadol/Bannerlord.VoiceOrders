using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;

namespace Bannerlord.VoiceOrders.Core.Tests;

internal sealed class FakeTalkMenu : ITalkMenu
{
    public FakeTalkMenu(params TalkOption[] options) => Options = options;

    public IReadOnlyList<TalkOption> Visible => Options.Select(option => option.Door ?? option).Distinct().ToList();

    public IReadOnlyList<TalkOption> Options { get; }

    public bool IsOpen { get; set; } = true;

    public string LordLine { get; set; } = "Что вам угодно?";

    public List<TalkOption> Chosen { get; } = new();

    public void Choose(TalkOption visibleOption)
    {
        Chosen.Add(visibleOption);
        IsOpen = false;
    }
}

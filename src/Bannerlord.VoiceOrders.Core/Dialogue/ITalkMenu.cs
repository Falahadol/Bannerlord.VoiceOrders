using System.Collections.Generic;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public interface ITalkMenu
{
    IReadOnlyList<TalkOption> Visible { get; }

    IReadOnlyList<TalkOption> Options { get; }

    bool IsOpen { get; }

    string LordLine { get; set; }

    void Choose(TalkOption visibleOption);
}

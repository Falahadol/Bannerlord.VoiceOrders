using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public static class TalkExits
{
    public static bool IsFarewell(string? optionId) => optionId is not null && KnownOptions.Find(optionId).Leads == OptionExit.Away;

    public static TalkOption? FindWayBack(IEnumerable<TalkOption> visible) =>
        visible.FirstOrDefault(option => KnownOptions.Find(option.Id).Leads == OptionExit.Back && option.Answer.IsAvailable);
}

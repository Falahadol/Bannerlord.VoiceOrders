using System;
using TaleWorlds.Library;

namespace Bannerlord.VoiceOrders;

public sealed class NoticesVM : ViewModel
{
    private const int MaxLines = 4;

    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(8);

    [DataSourceProperty]
    public MBBindingList<NoticeVM> Lines { get; } = new();

    public void Add(string text, TimeSpan now)
    {
        while (Lines.Count >= MaxLines)
        {
            Lines.RemoveAt(0);
        }

        Lines.Add(new NoticeVM(text, now + Lifetime));
    }

    public void Expire(TimeSpan now)
    {
        while (Lines.Count > 0 && Lines[0].ExpiresAt <= now)
        {
            Lines.RemoveAt(0);
        }
    }
}

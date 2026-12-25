using System;
using TaleWorlds.Library;

namespace Bannerlord.VoiceOrders;

public sealed class NoticeVM : ViewModel
{
    public NoticeVM(string text, TimeSpan expiresAt)
    {
        Text = text;
        ExpiresAt = expiresAt;
    }

    [DataSourceProperty]
    public string Text { get; }

    public TimeSpan ExpiresAt { get; }
}

using System;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public delegate void TalkRecord(string phrase, string outcome, TimeSpan? qwenTime);

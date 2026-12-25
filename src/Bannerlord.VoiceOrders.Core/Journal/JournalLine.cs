using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Bannerlord.VoiceOrders.Core.Journal;

internal static class JournalLine
{
    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.CultureInvariant);

    public static string Of(DateTime time, params string[] fields) =>
        string.Join("\t", fields.Prepend(time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Select(field => Whitespace.Replace(field, " ").Trim()));

    public static string Durations(SpeechTiming timing, TimeSpan? whisper, TimeSpan? qwen) =>
        $"speech {Seconds(timing.Duration)}, end of speech {Seconds(timing.WaitForEnd)}, Whisper {Seconds(whisper)}, Qwen {Seconds(qwen)}, total {Seconds(timing.SinceEnd)}";

    private static string Seconds(TimeSpan? time) => time is { } known ? $"{known.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture)} s" : "-";
}

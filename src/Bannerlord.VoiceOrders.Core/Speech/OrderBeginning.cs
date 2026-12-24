using System;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal sealed class OrderBeginning
{
    public const string Hint = "say the order";

    private static readonly char[] EndOfPhrase = [' ', '.', ',', '…', '?', '!'];

    private readonly TimeSpan _endedAt;

    private OrderBeginning(TimeSpan endedAt, Task<string?> words)
    {
        _endedAt = endedAt;
        Words = words;
    }

    public Task<string?> Words { get; }

    public static OrderBeginning Keyword(TimeSpan endedAt) => new(endedAt, Task.FromResult<string?>(""));

    public static OrderBeginning Of(Func<string?> order, Task<Interpretation<VoicePlan>?> interpretation, TimeSpan endedAt) =>
        new(endedAt, UnfinishedAsync(order, interpretation));

    public bool IsContinuedAt(TimeSpan startedAt) => startedAt - _endedAt <= CalledOrders.LongestPauseAfterKeyword;

    public static string Continue(string beginning, string rest) =>
        beginning.Length == 0 || SimpleOrders.NamesOnlyTroops(rest)
            ? rest
            : $"{beginning.TrimEnd(EndOfPhrase)}, {char.ToLowerInvariant(rest[0])}{rest.Substring(1)}";

    private static async Task<string?> UnfinishedAsync(Func<string?> order, Task<Interpretation<VoicePlan>?> interpretation)
    {
        await Task.WhenAny(interpretation).ConfigureAwait(false);
        return interpretation is { Status: TaskStatus.RanToCompletion, Result.IsUnfinished: true } ? order() : null;
    }
}

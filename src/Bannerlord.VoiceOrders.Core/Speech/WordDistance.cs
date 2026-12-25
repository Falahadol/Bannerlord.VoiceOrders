using System;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal static class WordDistance
{
    public static double Similarity(string left, string right) =>
        left.Length == 0 && right.Length == 0 ? 1 : 1 - (double)CountEdits(left, right) / Math.Max(left.Length, right.Length);

    private static int CountEdits(string left, string right)
    {
        var previous = Enumerable.Range(0, right.Length + 1).ToArray();
        for (var row = 1; row <= left.Length; row++)
        {
            var current = new int[right.Length + 1];
            current[0] = row;
            for (var column = 1; column <= right.Length; column++)
            {
                var replaced = previous[column - 1] + (left[row - 1] == right[column - 1] ? 0 : 1);
                current[column] = Math.Min(replaced, Math.Min(previous[column], current[column - 1]) + 1);
            }

            previous = current;
        }

        return previous[right.Length];
    }
}

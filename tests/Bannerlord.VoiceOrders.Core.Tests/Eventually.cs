using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace Bannerlord.VoiceOrders.Core.Tests;

internal static class Eventually
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(5);

    public static async Task<bool> IsTrue(Func<bool> condition)
    {
        var waiting = Stopwatch.StartNew();
        while (!condition())
        {
            if (waiting.Elapsed > Timeout)
            {
                return false;
            }

            await Task.Delay(Pause);
        }

        return true;
    }
}

using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public static class BarterOutcome
{
    private const int MaxListed = 6;

    public const string Failed = "торг сорвался, никто ничего не отдал";

    public static string Agreed(IReadOnlyList<string> fromPlayer, IReadOnlyList<string> fromLord)
    {
        var shares = new[] { DescribeShare("со стороны игрока", fromPlayer), DescribeShare("с твоей стороны", fromLord) };
        return string.Join("; ", shares.Where(share => share.Length > 0).Prepend("вы сторговались"));
    }

    private static string DescribeShare(string side, IReadOnlyList<string> goods) => goods.Count switch
    {
        0 => "",
        > MaxListed => $"{side}: {string.Join(", ", goods.Take(MaxListed))} и другое",
        _ => $"{side}: {string.Join(", ", goods)}"
    };
}

using System.Text.RegularExpressions;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public static class Admission
{
    private static readonly Regex Words = new(@"(?<!не )\bя (?:сам |сама |и )?(?:плачу|заплатил|назначил|нанял|наняла|заказал|послал)|\bэто (?:был |была )?я\b|\bплачу я\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    public static bool IsIn(string reply) => Words.IsMatch(reply);
}

using System;

namespace Bannerlord.VoiceOrders.Core.Events;

public static class ContractTerms
{
    public const int RestDays = 30;
    public const int SameCustomerRestDays = 84;

    private const int LeastPrice = 1000;
    private const int PurseShare = 3;
    private const int Round = 100;
    private const double EscapeStep = 0.04;
    private const double UsualHaggleChance = 0.35;
    private const double LeastHaggleChance = 0.1;
    private const double GreatestHaggleChance = 0.8;

    private static readonly int[] PriceByTier = { 1000, 3000, 5000, 10000, 15000, 25000, 40000 };

    public static int? PriceFor(int targetClanTier, int customerGold)
    {
        var usual = PriceByTier[Math.Max(0, Math.Min(targetClanTier, PriceByTier.Length - 1))];
        var price = Math.Min(usual, customerGold / PurseShare) / Round * Round;
        return price >= LeastPrice ? price : null;
    }

    public static double HaggleChance(int relation, int playerClanTier) =>
        Math.Max(LeastHaggleChance, Math.Min(GreatestHaggleChance, UsualHaggleChance + relation / 200.0 + playerClanTier * 0.05));

    public static double ExtraEscapeChance(int nightsBefore) => EscapeStep * nightsBefore;
}

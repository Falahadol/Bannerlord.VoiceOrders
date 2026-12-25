using System;
using Bannerlord.VoiceOrders.Core.Dialogue;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class SpelledNumberTests
{
    [Theory]
    [InlineData(0, "ноль")]
    [InlineData(9, "девять")]
    [InlineData(17, "семнадцать")]
    [InlineData(20, "двадцать")]
    [InlineData(48, "сорок восемь")]
    [InlineData(100, "сто")]
    [InlineData(111, "сто одиннадцать")]
    [InlineData(120, "сто двадцать")]
    [InlineData(312, "триста двенадцать")]
    [InlineData(1000, "одна тысяча")]
    [InlineData(1201, "одна тысяча двести один")]
    [InlineData(2002, "две тысячи два")]
    [InlineData(5040, "пять тысяч сорок")]
    [InlineData(12345, "двенадцать тысяч триста сорок пять")]
    [InlineData(21000, "двадцать одна тысяча")]
    [InlineData(999999, "девятьсот девяносто девять тысяч девятьсот девяносто девять")]
    public void Number_is_spelled(int number, string words) => SpelledNumber.Of(number).Should().Be(words);

    [Theory]
    [InlineData(-1)]
    [InlineData(1000000)]
    public void Impossible_troop_is_an_error(int number) => ((Action)(() => SpelledNumber.Of(number))).Should().Throw<ArgumentOutOfRangeException>();
}

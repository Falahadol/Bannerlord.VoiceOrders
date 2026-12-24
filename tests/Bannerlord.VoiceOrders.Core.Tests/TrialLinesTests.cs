using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class TrialLinesTests
{
    private readonly TrialLines _lines = new("короткая", "длинная");

    [Fact]
    public void Lines_go_in_turn_and_the_original_comes_back()
    {
        Replace("Что вам угодно?", 7).Should().Equal(
            "короткая", "длинная", "Что вам угодно?", "короткая", "длинная", "Что вам угодно?", "короткая");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void New_line_of_the_game_starts_over(int replacedBefore)
    {
        Replace("Что вам угодно?", replacedBefore);

        Replace("Что-нибудь ещё?", 3).Should().Equal(
            new[] { "короткая", "длинная", "Что-нибудь ещё?" }, "the line of the previous answers must not come back");
    }

    private string[] Replace(string line, int times) =>
        Enumerable.Range(0, times).Select(_ => line = _lines.Replace(line)).ToArray();
}

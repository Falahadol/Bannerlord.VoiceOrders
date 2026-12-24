using System.Linq;
using Bannerlord.VoiceOrders.Core.Plans;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class SpokenRetreatTests
{
    [Theory]
    [InlineData("отступаем")]
    [InlineData("Отступление")]
    [InlineData("общее отступление")]
    [InlineData("пропало, отступаем")]
    public void Falling_back_never_leaves_the_battle(string said)
    {
        Orders(Step(said, OrderKind.Retreat)).Should().Equal(OrderKind.FallBack);
    }

    [Fact]
    public void Reason_for_falling_back_is_not_an_order_to_flee()
    {
        Orders(Step("отступать", OrderKind.FallBack), Step("битва проиграна", OrderKind.Retreat))
            .Should().NotContain(OrderKind.Retreat, "the player only explained why the troops go back");
    }

    [Theory]
    [InlineData("бегите")]
    [InlineData("спасайтесь")]
    [InlineData("уносим ноги")]
    [InlineData("отступаем, бегите")]
    [InlineData("отступаем с поля боя")]
    [InlineData("отступаем, выходим из боя")]
    public void Troops_flee_when_told_to(string said)
    {
        Orders(Step(said, OrderKind.Retreat)).Should().Equal(OrderKind.Retreat);
    }

    [Fact]
    public void Troops_flee_when_told_to_after_falling_back()
    {
        Orders(Step("отступаем", OrderKind.FallBack), Step("потом бегите", OrderKind.Retreat))
            .Should().Equal(OrderKind.FallBack, OrderKind.Retreat);
    }

    [Fact]
    public void Other_orders_keep_their_meaning()
    {
        Orders(Step("отступите к холму", OrderKind.Move)).Should().Equal(OrderKind.Move);
    }

    private static OrderKind[] Orders(params string[] steps) =>
        VoicePlan.Parse($$"""{"groups":[{"formations":[],"steps":[{{string.Join(",", steps)}}]}]}""")
            .Groups.Single().Steps.Select(step => step.Order).ToArray();

    private static string Step(string said, OrderKind order) => $$"""{"said":"{{said}}","order":"{{order}}"}""";
}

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

    [Theory]
    [InlineData("Лучники, отступаем!", OrderKind.FallBack)]
    [InlineData("Лучники, бегом отступаем к холму!", OrderKind.FallBack)]
    [InlineData("Лучники, отступаем бегом с поля боя!", OrderKind.Retreat)]
    [InlineData("Лучники, отступаем, бегите!", OrderKind.Retreat)]
    [InlineData("Лучники, спасайтесь!", OrderKind.Retreat)]
    public void Whole_phrase_is_read_when_the_model_does_not_repeat_the_words(string phrase, OrderKind expected) =>
        OrdersWithoutWords(phrase, "Retreat").Should().Equal(expected);

    [Theory]
    [InlineData("Пехота, отступайте, конница, бейте бегущих.", OrderKind.FallBack, OrderKind.Charge)]
    [InlineData("Конница, бейте бегущих, пехота, отступайте.", OrderKind.Charge, OrderKind.FallBack)]
    [InlineData("Отступайте, пехота, а конница, вперёд.", OrderKind.FallBack, OrderKind.Charge)]
    public void Words_said_to_other_troops_are_not_read(string phrase, OrderKind first, OrderKind second)
    {
        var names = first == OrderKind.FallBack ? ("пехота", "конница") : ("конница", "пехота");
        var orders = new[] { first, second }.Select(order => order == OrderKind.FallBack ? "Retreat" : "Charge").ToArray();

        VoicePlan.Parse($$"""{"groups":[{"to":"{{names.Item1}}","formations":[],"steps":[{"order":"{{orders[0]}}"}]},{"to":"{{names.Item2}}","formations":[],"steps":[{"order":"{{orders[1]}}"}]}]}""", phrase)
            .Groups.Select(group => group.Steps.Single().Order).Should().Equal(first, second);
    }

    private static OrderKind[] OrdersWithoutWords(string phrase, string order) =>
        VoicePlan.Parse($$"""{"groups":[{"formations":["Ranged"],"steps":[{"order":"{{order}}"}]}]}""", phrase)
            .Groups.Single().Steps.Select(step => step.Order).ToArray();

    private static OrderKind[] Orders(params string[] steps) =>
        VoicePlan.Parse($$"""{"groups":[{"formations":[],"steps":[{{string.Join(",", steps)}}]}]}""")
            .Groups.Single().Steps.Select(step => step.Order).ToArray();

    private static string Step(string said, OrderKind order) => $$"""{"said":"{{said}}","order":"{{order}}"}""";
}

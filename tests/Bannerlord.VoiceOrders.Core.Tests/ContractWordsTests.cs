using System;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Events;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class ContractWordsTests
{
    [Fact]
    public void Lord_tells_the_reasons_himself_and_the_model_is_reminded_of_them()
    {
        var grudges = new[] { Because(GrudgeCause.Raid, "Марин"), Because(GrudgeCause.Defeat), Because(GrudgeCause.Defeat), Because(GrudgeCause.Betrayal) };

        GrudgeWords.Tell(grudges, false).Should().Be("Он сжёг мою деревню Марин и разбил мой отряд.");
        GrudgeWords.Remind(grudges, true).Should().Be("Она сожгла твою деревню Марин и разбила твой отряд.");
    }

    [Fact]
    public void Every_cause_can_be_told()
    {
        foreach (var cause in Enum.GetValues(typeof(GrudgeCause)).Cast<GrudgeCause>())
        {
            GrudgeWords.Tell(new[] { Because(cause) }, false).Should().NotBe(GrudgeWords.Tell(new[] { Because(cause) }, true));
        }
    }

    [Fact]
    public void Model_is_told_what_the_player_means()
    {
        var actions = new TalkActions(new[] { new TalkOption("vo_prey_sell", new AnswerOption("Сколько дашь?", true, "")) });

        actions.Describe().Should().Contain("1. Сколько дашь? (игрок отпустит тебя за деньги: откупись)");
    }

    private static Grudge Because(GrudgeCause cause, string about = "") => new("holder", "offender", cause, about, 2, 0);
}

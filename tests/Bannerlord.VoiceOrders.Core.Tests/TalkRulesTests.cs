using System;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Dialogue;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class TalkRulesTests
{
    private static readonly TalkOption[] Patrol =
    {
        Option("patrol_talk_start_ask_hideout", "Тогда, может быть, вы знаете, есть ли поблизости разбойничьи логова?"),
        Option("patrol_talk_start_ask_security", "Как дела в Марунате? Спокойны ли местные жители?"),
        Option("patrol_talk_start_leave", "Продолжайте.")
    };

    private static readonly TalkOption[] Bandits =
    {
        Option("common_encounter_ultimatum", "Это вряд ли, тварь. Сдавайся или умри!"),
        Option("common_encounter_fight", "Забудьте. Можете идти.")
    };

    [Theory]
    [InlineData("Как дела в Марунате?", 1)]
    [InlineData("Спокойные ли местные жители?", 1)]
    [InlineData("Может быть вы знаете, есть ли поблизости разбойничьи логово?", 0)]
    [InlineData("Как дела?", -1)]
    [InlineData("Сколько у вас людей?", -1)]
    public void Answer_read_aloud_with_mistakes_is_recognised(string phrase, int expected)
    {
        ReadAloud.Find(Patrol, phrase).Should().Be(expected < 0 ? null : Patrol[expected]);
    }

    [Fact]
    public void Threat_read_aloud_needs_no_second_question()
    {
        ReadAloud.Find(Bandits, "Это вряд ли тварь: \"ставайся или умри\".").Should().Be(Bandits[0]);
        ReadAloud.Find(Bandits, "Сдавайся или умри, тварь.").Should().BeNull("this is said in the player's own words");
    }

    [Fact]
    public void Denial_is_not_the_answer_it_resembles()
    {
        ReadAloud.Find(new[] { Option("main_option_discussions_3", "Я хочу кое-что обсудить.") }, "Я не хочу кое-что обсудить.").Should().BeNull();
    }

    [Theory]
    [InlineData("Спасибо.", true, true)]
    [InlineData("Ага, вас понял.", true, true)]
    [InlineData("Большое спасибо, милорд.", true, true)]
    [InlineData("Хорошо, дальше.", false, true)]
    [InlineData("Назад.", false, true)]
    [InlineData("Понятно?", false, false)]
    [InlineData("Спасибо за помощь в бою.", false, false)]
    [InlineData("Ну и.", false, false)]
    public void Words_that_only_turn_the_page_are_known(string phrase, bool isThanks, bool turnsThePage)
    {
        (TalkWords.IsThanks(phrase), TalkWords.TurnsThePage(phrase)).Should().Be((isThanks, turnsThePage));
    }

    [Theory]
    [InlineData("Не за что. Ты — мой человек. И пусть будет так.", "Не за что.")]
    [InlineData("Ты — мой человек. И пусть будет так.", "")]
    [InlineData("Земля нынче сырая.", "Земля нынче сырая.")]
    [InlineData("Да.", "Да.")]
    public void Lord_does_not_repeat_himself(string reply, string expected)
    {
        SaidBefore.Remove(reply, new[] { "Да. Ты — не король, Нэл. Ты — мой человек. И пусть будет так." }).Should().Be(expected);
    }

    [Theory]
    [InlineData(3, 4, true)]
    [InlineData(5.2, 6, true)]
    [InlineData(5.5, 6, false)]
    [InlineData(0, 0.9, false)]
    public void Speech_during_the_line_of_the_character_may_be_an_echo(double startedAt, double endedAt, bool expected)
    {
        var guard = new EchoGuard();
        for (var now = 1.0; now <= 5; now += 0.1)
        {
            guard.Mark(Array.Empty<SpokenPhrase>(), true, TimeSpan.FromSeconds(now));
        }

        var phrase = new SpokenPhrase(new Utterance(new byte[2]), TimeSpan.FromSeconds(startedAt), TimeSpan.FromSeconds(endedAt), TimeSpan.FromSeconds(0.5));

        guard.Mark(new[] { phrase }, false, TimeSpan.FromSeconds(7)).Single().MayBeEcho.Should().Be(expected);
    }

    private static TalkOption Option(string id, string text) => new(id, new AnswerOption(text, true, ""));
}

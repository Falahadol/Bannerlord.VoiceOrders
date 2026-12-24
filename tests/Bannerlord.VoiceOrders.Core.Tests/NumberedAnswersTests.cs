using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;
using FluentAssertions;
using FluentAssertions.Execution;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class NumberedAnswersTests
{
    private static readonly string[] Answers = ["Есть ли работа?", "Мне нужны рекруты.", "Покажите товар.", "До свидания."];

    [Fact]
    public void Every_number_of_the_phrase_set_is_understood()
    {
        var menus = PhraseSets.Read<JObject>("answers-numbers.ru.json")["menus"]!;

        using var scope = new AssertionScope();
        foreach (var menu in menus)
        {
            var options = menu["options"]!.Values<string>().Select(option => option!).ToList();
            foreach (var answer in menu["answers"]!)
            {
                var phrase = answer.Value<string>("text")!;
                NumberedAnswers.Find(options, phrase)?.Index.Should().Be(answer.Value<int>("option") - 1, phrase);
                NumberedAnswers.Find(options, phrase).Should().NotBeNull(phrase);
            }
        }
    }

    [Fact]
    public void Other_phrases_are_either_unknown_or_understood_as_expected()
    {
        using var scope = new AssertionScope();
        foreach (var (phrase, options, option) in PhraseSets.Answers())
        {
            if (NumberedAnswers.Find(options, phrase) is { } choice)
            {
                choice.Index.Should().Be(option - 1, phrase);
            }
        }
    }

    [Theory]
    [InlineData("Два.", 1)]
    [InlineData("2", 1)]
    [InlineData("2-й.", 1)]
    [InlineData("Второй!", 1)]
    [InlineData("вторая", 1)]
    [InlineData("Второе.", 1)]
    [InlineData("Вариант два.", 1)]
    [InlineData("Вариант 2.", 1)]
    [InlineData("Вариант номер два.", 1)]
    [InlineData("Второй вариант.", 1)]
    [InlineData("Номер три.", 2)]
    [InlineData("Третье.", 2)]
    [InlineData("Четвёртый.", 3)]
    [InlineData("Последний.", 3)]
    [InlineData("Последнее.", 3)]
    [InlineData("Последний вариант.", 3)]
    public void Number_chooses_the_answer(string phrase, int expected) => NumberedAnswers.Find(Answers, phrase)!.Index.Should().Be(expected);

    [Theory]
    [InlineData("Пять.")]
    [InlineData("Десятый.")]
    [InlineData("0")]
    [InlineData("25")]
    [InlineData("Вариант.")]
    [InlineData("Второй?")]
    [InlineData("Второй отряд.")]
    [InlineData("Два меча.")]
    [InlineData("Один, два, три.")]
    [InlineData("Ну, второй.")]
    [InlineData("До свидания.")]
    [InlineData("")]
    public void Anything_else_is_unknown(string phrase) => NumberedAnswers.Find(Answers, phrase).Should().BeNull();

    [Fact]
    public void Empty_menu_has_no_last_answer() => NumberedAnswers.Find([], "Последний.").Should().BeNull();

    [Theory]
    [InlineData("Два.", 2)]
    [InlineData("два", 2)]
    [InlineData("Последний.", 0)]
    [InlineData("Один.", 0)]
    public void Text_of_an_answer_is_stronger_than_its_number(string phrase, int expected) =>
        NumberedAnswers.Find(["Последний", "Три.", "Два!"], phrase)!.Index.Should().Be(expected);
}

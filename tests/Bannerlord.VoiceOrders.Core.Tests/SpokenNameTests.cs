using Bannerlord.VoiceOrders.Core.Dialogue;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class SpokenNameTests
{
    [Theory]
    [InlineData("Платил мне Дертерт.", "Дертерт", true)]
    [InlineData("Меня нанял человек Дертерта, вот и всё.", "Дертерт", true)]
    [InlineData("Спроси у Сеоры сам.", "Сеора", true)]
    [InlineData("Имени не назову.", "Дертерт", false)]
    [InlineData("Это Дертертвальд, город.", "Дертерт", false)]
    public void Name_is_found_in_any_case(string reply, string name, bool isThere) => SpokenName.IsIn(reply, name).Should().Be(isThere);

    [Theory]
    [InlineData("Да, это я.", true)]
    [InlineData("Я плачу за твою голову.", true)]
    [InlineData("Да, я назначил цену.", true)]
    [InlineData("Не я плачу за это.", false)]
    [InlineData("Первый раз слышу.", false)]
    [InlineData("Это ямщик.", false)]
    public void Admission_is_heard(string reply, bool isAdmitted) => Admission.IsIn(reply).Should().Be(isAdmitted);
}

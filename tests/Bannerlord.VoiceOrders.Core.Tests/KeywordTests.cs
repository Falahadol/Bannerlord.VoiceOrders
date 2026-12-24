using System;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class KeywordTests
{
    [Theory]
    [InlineData("Приказ, пехота, стена щитов.", "Пехота, стена щитов.")]
    [InlineData("приказ пехота стена щитов", "Пехота стена щитов")]
    [InlineData("ПРИКАЗ! Огонь!", "Огонь!")]
    [InlineData("Приказ – не стрелять.", "Не стрелять.")]
    [InlineData("«Приказ: в атаку»", "В атаку»")]
    [InlineData("- Приказ. Всадники. Клином.", "Всадники. Клином.")]
    [InlineData("Приказ, приказ, за мной.", "За мной.")]
    [InlineData("Прикас, лучники, огонь.", "Лучники, огонь.")]
    [InlineData("Пиказ, лучники, огонь.", "Лучники, огонь.")]
    [InlineData("Прииказ, лучники, огонь.", "Лучники, огонь.")]
    [InlineData("При каз, лучники, огонь.", "Лучники, огонь.")]
    [InlineData("Приказ 20 секунд ждать", "20 секунд ждать")]
    [InlineData("Приказ.", "")]
    [InlineData(" приказ... ", "")]
    [InlineData("Приказ, приказ!", "")]
    public void Takes_what_follows_the_keyword(string phrase, string order)
    {
        new Keyword("приказ").FindOrder(phrase).Should().Be(order);
    }

    [Theory]
    [InlineData("Он приказал отступать.")]
    [InlineData("Приказал бы раньше, успели бы.")]
    [InlineData("По приказу короля закрыли ворота.")]
    [InlineData("Это приказ короля.")]
    [InlineData("Я жду приказ.")]
    [InlineData("Приказы не обсуждают.")]
    [InlineData("Приказа не было.")]
    [InlineData("Приказу не верю.")]
    [InlineData("Приказом не накормишь.")]
    [InlineData("Прикажи им уйти.")]
    [InlineData("Приказчик опять обсчитал.")]
    [InlineData("Прикол, он упал с лошади.")]
    [InlineData("Прицел сбился.")]
    [InlineData("Показ доспехов будет завтра.")]
    [InlineData("Отказ, они не согласились.")]
    [InlineData("Указ короля читали на площади.")]
    [InlineData("При отказе всем стоять.")]
    [InlineData("Пехота, стена щитов.")]
    [InlineData("Продолжение следует...")]
    [InlineData("...")]
    [InlineData("")]
    public void Ignores_a_phrase_without_the_keyword_at_its_start(string phrase)
    {
        new Keyword("Приказ").FindOrder(phrase).Should().BeNull();
    }

    [Theory]
    [InlineData("Слушай мою команду", "Слушай мою команду: в атаку", "В атаку")]
    [InlineData("Слушай мою команду", "Слушай мою, в атаку", null)]
    [InlineData("Отряд", "Отряды, в атаку", null)]
    [InlineData("Бой", "Вой, в атаку", null)]
    [InlineData("Бой", "Бой! В атаку", "В атаку")]
    [InlineData("Вперёд", "Вперед, лучники", "Лучники")]
    public void Keyword_can_be_anything(string keyword, string phrase, string? order)
    {
        new Keyword(keyword).FindOrder(phrase).Should().Be(order);
    }

    [Fact]
    public void Keyword_without_letters_is_rejected()
    {
        FluentActions.Invoking(() => new Keyword(" , ")).Should().Throw<ArgumentException>();
    }
}

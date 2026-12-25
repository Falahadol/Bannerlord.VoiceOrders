using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class KnownNamesTests
{
    private static readonly KnownNames Names = new(new[]
    {
        "Каладог", "Нэл", "фен Дернгиль", "Дертерт", "Раганвад", "Мончуг", "Эргеон", "Вландия", "Марунат", "Сеонон", "Барихаль", "Балтаиты", "Бриган", "Бранок", "Дилья", "Корта"
    });

    [Theory]
    [InlineData("Каладок, как поживает ваша жена?", "Каладог, как поживает ваша жена?")]
    [InlineData("Кто такой Манчук?", "Кто такой Мончуг?")]
    [InlineData("Где сейчас Эргион?", "Где сейчас Эргеон?")]
    [InlineData("Я слушаю ураган в аду.", "Я слушаю Раганваду.")]
    [InlineData("Что слышно о кланах Фендернгиль?", "Что слышно о кланах фен Дернгиль?")]
    [InlineData("Я видел его возле Сеонана.", "Я видел его возле Сеонона.")]
    [InlineData("Вы воюете с Вландией?", "Вы воюете с Вландией?")]
    [InlineData("Как дела в Марунате?", "Как дела в Марунате?")]
    [InlineData("Отряд хузаидов и катафрактов.", "Отряд хузаитов и катафрактов.")]
    [InlineData("Дай мне сто денаров.", "Дай мне сто динаров.")]
    [InlineData("Вы стургеец?", "Вы стургиец?")]
    [InlineData("Котафракт сильнее?", "Катафракт сильнее?")]
    [InlineData("Дай мне эфиот.", "Дай мне феод.")]
    [InlineData("У меня нет ни одного Фиода.", "У меня нет ни одного феода.")]
    [InlineData("Мне нужен ботанский лук.", "Мне нужен баттанский лук.")]
    public void Misheard_name_is_restored(string heard, string expected)
    {
        Names.Restore(heard).Should().Be(expected);
    }

    [Theory]
    [InlineData("Это был приказ, а не просьба.")]
    [InlineData("Смотри, какая у него броня.")]
    [InlineData("У меня есть дело, покажи на карте.")]
    [InlineData("Вы приехали на турнир?")]
    [InlineData("Хватит болтать, этот парень у тебя.")]
    [InlineData("Нет, спасибо.")]
    [InlineData("")]
    public void Ordinary_words_are_left_alone(string heard)
    {
        Names.Restore(heard).Should().Be(heard);
    }

    [Fact]
    public void Ordinary_phrases_do_not_turn_into_names()
    {
        var phrases = PhraseSets.Orders.Select(order => order.Phrase).Concat(PhraseSets.Answers().Select(answer => answer.Phrase)).ToList();

        phrases.Where(phrase => Names.Restore(phrase) != phrase).Should().BeEmpty();
    }

    [Theory]
    [InlineData("en")]
    [InlineData(null)]
    public async Task Whisper_listens_in_the_language_of_the_game(string? language)
    {
        var server = new StubServer().Answer("/inference", _ => Task.FromResult(new HttpResponseMessage { Content = new StringContent("""{"text":"Charge!"}""") }));
        var whisper = new WhisperClient(new HttpClient(server), new Uri("http://models.test/"), () => language);

        await whisper.TranscribeAsync(new Utterance(new byte[SpeechFormat.BytesPerSecond]), CancellationToken.None);

        server.LastRequestTo("/inference").Contains("name=language").Should().Be(language is not null, "the server keeps its own language when the game names none");
    }

    [Fact]
    public async Task Whisper_is_told_the_names()
    {
        var server = new StubServer().Answer("/inference", _ => Task.FromResult(new HttpResponseMessage { Content = new StringContent(new JObject { ["text"] = "Кто такой Манчук?" }.ToString()) }));
        var http = new HttpClient(server);
        var url = new Uri("http://models.test/");
        var interpreter = new SpeechInterpreter(new WhisperClient(http, url), new QwenClient(http, url), TimeSpan.FromSeconds(30)) { Names = Names };

        var transcript = await interpreter.TranscribeAsync(new Utterance(new byte[SpeechFormat.BytesPerSecond]), CancellationToken.None);

        transcript.Meaning.Should().Be("Кто такой Мончуг?");
        server.LastRequestTo("/inference").Should().Contain("name=prompt").And.Contain("фен Дернгиль, Нэл, Каладог", "Whisper forgets the beginning of a long hint, so the most important names come last");
    }
}

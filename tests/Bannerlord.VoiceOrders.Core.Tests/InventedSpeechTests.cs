using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class InventedSpeechTests
{
    [Theory]
    [InlineData("Продолжение следует...")]
    [InlineData("Продолжение следует.")]
    [InlineData("Продолжение следует... Продолжение следует...")]
    [InlineData("Субтитры сделал DimaTorzok")]
    [InlineData("Субтитры создавал DimaTorzok")]
    [InlineData("Добавил субтитры DimaTorzok")]
    [InlineData("Редактор субтитров А.Семкин")]
    [InlineData("Редактор субтитров: Дорога")]
    [InlineData("Редактор субтитров А.Семкин Корректор А.Егорова")]
    [InlineData("ДИНАМИЧНАЯ МУЗЫКА")]
    [InlineData("ТРЕВОЖНАЯ МУЗЫКА")]
    [InlineData("Звучит музыка.")]
    [InlineData("КОНЕЦ")]
    [InlineData("*поп*")]
    [InlineData("*белый пехот*")]
    [InlineData("БЕЕЕЕЕЕЕЕЕЕЕЕЕЕЕЕЕЕЕЕ")]
    public async Task Text_invented_for_noise_is_no_speech(string invention)
    {
        (await Transcribe(invention)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("Продолжение следует, лучники, огонь.")]
    [InlineData("Лучники, огонь. Продолжение следует...")]
    [InlineData("Продолжение отступления запрещаю.")]
    [InlineData("Следует отступить.")]
    [InlineData("Редактор субтитров А.Семкин. Пехота, стена щитов, все за мной.")]
    [InlineData("Музыка, играй.")]
    [InlineData("Конец в атаку.")]
    [InlineData("Конец.")]
    [InlineData("ОГОНЬ!")]
    [InlineData("В АТАКУ")]
    [InlineData("Аааа!")]
    [InlineData("*свист* В атаку *свист*")]
    [InlineData("Поехали.")]
    [InlineData("Спасибо.")]
    [InlineData("Держи.")]
    [InlineData("Все")]
    public async Task Words_the_player_may_say_are_kept(string phrase)
    {
        (await Transcribe(phrase)).Should().Be(phrase);
    }

    private static Task<string> Transcribe(string text)
    {
        var answer = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(new JObject { ["text"] = $" {text}\n" }.ToString()) };
        var server = new StubServer().Answer("/inference", _ => Task.FromResult(answer));
        var whisper = new WhisperClient(new HttpClient(server), new Uri("http://models.test/"));
        return whisper.TranscribeAsync(new Utterance(new byte[SpeechFormat.BytesPerSecond]), CancellationToken.None);
    }
}

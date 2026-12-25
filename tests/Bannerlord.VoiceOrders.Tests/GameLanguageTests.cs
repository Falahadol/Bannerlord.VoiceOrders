using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class GameLanguageTests
{
    [Theory]
    [InlineData("ru", "ru")]
    [InlineData("en-GB", "en")]
    [InlineData("zh-HANS", "zh")]
    [InlineData("tr-TR", "tr")]
    [InlineData("jp", "ja")]
    public void Language_of_the_game_is_named_as_the_recognizer_expects(string subtitles, string code)
    {
        GameLanguage.CodeOf(subtitles).Should().Be(code);
    }
}

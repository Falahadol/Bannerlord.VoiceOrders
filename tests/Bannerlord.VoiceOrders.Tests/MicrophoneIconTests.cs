using System.Linq;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class MicrophoneIconTests
{
    private const float BottomOfTheMessageLog = GameScreen.Height - 32;

    private readonly MicrophoneIconVM _state = new();
    private readonly GameScreen _screen;

    public MicrophoneIconTests()
    {
        _screen = new GameScreen("VoiceOrdersMicrophone", _state);
    }

    [Fact]
    public void On_and_off_look_different()
    {
        _state.IsOn = true;
        _screen.Refresh();
        var on = _screen.Drawn;

        _state.IsOn = false;
        _screen.Refresh();
        var off = _screen.Drawn;

        off[0].Color.Should().NotBe(on[0].Color, "the background tells the state at a glance");
        on.Should().NotContain(part => part.Rotation != 0);
        off.Should().Contain(part => part.Rotation != 0, "a switched off microphone is crossed out");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Icon_fits_under_the_message_log(bool isOn)
    {
        _state.IsOn = isOn;
        _screen.Refresh();

        foreach (var part in _screen.Drawn)
        {
            part.GlobalPosition.Y.Should().BeGreaterThanOrEqualTo(BottomOfTheMessageLog - 1);
            (part.GlobalPosition.Y + part.Size.Y).Should().BeLessThanOrEqualTo(GameScreen.Height);
        }
    }

    [Fact]
    public void Mouse_does_not_notice_the_icon()
    {
        foreach (var part in _screen.Drawn)
        {
            _screen.IsHit(part).Should().BeFalse();
        }
    }

    [Fact]
    public void Pictures_are_always_loaded_by_the_game() =>
        _screen.Drawn.Select(part => part.Sprite.Name).Distinct()
            .Should().OnlyContain(name => _screen.Sprites.SpriteCategories["ui_group1"].AlwaysLoad && _screen.Sprites.SpriteCategories["ui_group1"].SpriteParts.Any(part => part.Name == name));
}

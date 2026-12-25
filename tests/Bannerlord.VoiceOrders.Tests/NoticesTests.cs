using System;
using System.Linq;
using FluentAssertions;
using TaleWorlds.GauntletUI.BaseTypes;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class NoticesTests
{
    private readonly NoticesVM _state = new();

    [Fact]
    public void Only_the_last_lines_stay_and_they_disappear_in_time()
    {
        for (var second = 1; second <= 6; second++)
        {
            _state.Add($"line {second}", TimeSpan.FromSeconds(second));
        }

        _state.Lines.Select(line => line.Text).Should().Equal("line 3", "line 4", "line 5", "line 6");

        _state.Expire(TimeSpan.FromSeconds(12));
        _state.Lines.Select(line => line.Text).Should().Equal("line 5", "line 6");
    }

    [Fact]
    public void Text_is_at_the_top_of_the_screen_and_does_not_catch_the_mouse()
    {
        _state.Add("heard \"Как дела?\"", TimeSpan.Zero);
        _state.Add("the lord replies", TimeSpan.Zero);

        var screen = new GameScreen("VoiceOrdersNotices", _state);

        screen.Widgets.OfType<TextWidget>().Select(widget => widget.Text).Should().Equal("heard \"Как дела?\"", "the lord replies");
        foreach (var line in screen.Drawn)
        {
            (line.GlobalPosition.Y + line.Size.Y).Should().BeLessThan(GameScreen.Height / 4, "the talk is drawn below");
            screen.IsHit(line).Should().BeFalse();
        }
    }
}

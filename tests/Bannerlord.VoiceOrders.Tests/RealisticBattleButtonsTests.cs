using System;
using System.Linq;
using FluentAssertions;
using TaleWorlds.ScreenSystem;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class RealisticBattleButtonsTests : IDisposable
{
    private readonly MainMenu _menu = new();

    public void Dispose() => Internals.SetStatic(typeof(ScreenManager), "TopScreen", null);

    [Fact]
    public void Buttons_of_realistic_battle_leave_the_main_menu()
    {
        Show("MainMenu", "RBMChangelogBadge");

        RealisticBattleButtons.Hide();
        RealisticBattleButtons.Hide();

        Shown.Should().Equal("MainMenu");
    }

    [Fact]
    public void Menu_without_realistic_battle_stays_as_it_is()
    {
        Show("MainMenu");

        RealisticBattleButtons.Hide();

        Shown.Should().Equal("MainMenu");
    }

    [Fact]
    public void Nothing_happens_while_no_screen_is_shown() =>
        FluentActions.Invoking(RealisticBattleButtons.Hide).Should().NotThrow();

    private string[] Shown => _menu.Layers.Select(layer => layer.Name).ToArray();

    private void Show(params string[] layers)
    {
        foreach (var name in layers)
        {
            _menu.AddLayer(new Layer(name));
        }

        Internals.SetStatic(typeof(ScreenManager), "TopScreen", _menu);
    }

    private sealed class MainMenu : ScreenBase
    {
    }

    private sealed class Layer : ScreenLayer
    {
        public Layer(string name)
            : base(name, 1)
        {
        }
    }
}

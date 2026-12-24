using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.GauntletUI.Data;
using TaleWorlds.GauntletUI.PrefabSystem;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class MicrophoneIconTests
{
    private const float ScreenWidth = 1920;
    private const float ScreenHeight = 1080;
    private const float BottomOfTheMessageLog = ScreenHeight - 32;

    private readonly MicrophoneIconVM _state = new();
    private readonly UIContext _context;
    private readonly IGauntletMovie _movie;

    public MicrophoneIconTests()
    {
        Debug.DebugManager = (IDebugManager)Stub.Of(typeof(IDebugManager), new() { ["Print"] = _ => null });
        var depot = new ResourceDepot();
        depot.AddLocation(AppDomain.CurrentDomain.BaseDirectory, "/GUI/");
        depot.CollectResources();
        var sprites = new SpriteData("SpriteData");
        sprites.Load(depot);
        WidgetInfo.Refresh();
        var widgets = new WidgetFactory(depot, "Prefabs");
        widgets.PrefabExtensionContext.AddExtension(new PrefabDatabindingExtension());
        widgets.Initialize();
        var platform = (ITwoDimensionPlatform)Stub.Of(typeof(ITwoDimensionPlatform), new()
        {
            ["get_Width"] = _ => ScreenWidth,
            ["get_Height"] = _ => ScreenHeight,
            ["get_ReferenceWidth"] = _ => ScreenWidth,
            ["get_ReferenceHeight"] = _ => ScreenHeight,
            ["get_ApplicationTime"] = _ => 0f
        });
        _context = new UIContext(new TwoDimensionContext(platform, null, depot), new InputContext(), sprites, new FontFactory(depot), new BrushFactory(depot, "Brushes", sprites, new FontFactory(depot)));
        _context.Initialize();
        _movie = GauntletMovie.Load(_context, widgets, "VoiceOrdersMicrophone", _state, true, false);
        Refresh();
    }

    [Fact]
    public void On_and_off_look_different()
    {
        _state.IsOn = true;
        Refresh();
        var on = Drawn();

        _state.IsOn = false;
        Refresh();
        var off = Drawn();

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
        Refresh();

        foreach (var part in Drawn())
        {
            part.GlobalPosition.Y.Should().BeGreaterThanOrEqualTo(BottomOfTheMessageLog - 1);
            (part.GlobalPosition.Y + part.Size.Y).Should().BeLessThanOrEqualTo(ScreenHeight);
        }
    }

    [Fact]
    public void Mouse_does_not_notice_the_icon()
    {
        foreach (var part in Drawn())
        {
            _context.HitTest(_movie.RootWidget, part.GlobalPosition + part.Size / 2).Should().BeFalse();
        }
    }

    [Fact]
    public void Pictures_are_always_loaded_by_the_game() =>
        Drawn().Select(part => part.Sprite.Name).Distinct()
            .Should().OnlyContain(name => _context.SpriteData.SpriteCategories["ui_group1"].AlwaysLoad && _context.SpriteData.SpriteCategories["ui_group1"].SpriteParts.Any(part => part.Name == name));

    private static IEnumerable<Widget> WithChildren(Widget widget) => widget.Children.SelectMany(WithChildren).Prepend(widget);

    private List<Widget> Drawn() => WithChildren(_movie.RootWidget).Where(widget => widget.Sprite is not null && widget.IsRecursivelyVisible()).ToList();

    private void Refresh()
    {
        for (var frame = 0; frame < 3; frame++)
        {
            _context.Update(0.1f);
            _movie.Update();
            _context.LateUpdate(0.1f);
        }
    }
}

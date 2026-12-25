using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.GauntletUI.Data;
using TaleWorlds.GauntletUI.PrefabSystem;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;

namespace Bannerlord.VoiceOrders.Tests;

internal sealed class GameScreen
{
    public const float Width = 1920;
    public const float Height = 1080;

    private readonly UIContext _context;
    private readonly IGauntletMovie _movie;

    public GameScreen(string movie, ViewModel state)
    {
        Debug.DebugManager = (IDebugManager)Stub.Of(typeof(IDebugManager), new() { ["Print"] = _ => null,
            ["SetCrashReportCustomString"] = _ => null,
            ["SetCrashReportCustomStack"] = _ => null });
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
            ["get_Width"] = _ => Width,
            ["get_Height"] = _ => Height,
            ["get_ReferenceWidth"] = _ => Width,
            ["get_ReferenceHeight"] = _ => Height,
            ["get_ApplicationTime"] = _ => 0f
        });
        var fonts = new FontFactory(depot);
        fonts.LoadAllFonts(sprites);
        _context = new UIContext(new TwoDimensionContext(platform, null, depot), new InputContext(), sprites, fonts, new BrushFactory(depot, "Brushes", sprites, fonts));
        _context.Initialize();
        _context.BrushFactory.Initialize();
        _movie = GauntletMovie.Load(_context, widgets, movie, state, true, false);
        Refresh();
    }

    public SpriteData Sprites => _context.SpriteData;

    public List<Widget> Widgets => WithChildren(_movie.RootWidget).Where(widget => widget.IsRecursivelyVisible()).ToList();

    public List<Widget> Drawn => Widgets.Where(widget => widget.Sprite is not null).ToList();

    public bool IsHit(Widget part) => _context.HitTest(_movie.RootWidget, part.GlobalPosition + part.Size / 2);

    public void Refresh()
    {
        for (var frame = 0; frame < 3; frame++)
        {
            _context.Update(0.1f);
            _movie.Update();
            _context.LateUpdate(0.1f);
        }
    }

    private static IEnumerable<Widget> WithChildren(Widget widget) => widget.Children.SelectMany(WithChildren).Prepend(widget);
}

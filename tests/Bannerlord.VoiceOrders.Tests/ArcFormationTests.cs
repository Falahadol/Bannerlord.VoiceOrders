using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using FluentAssertions;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class ArcFormationTests
{
    private readonly IFormation _owner;
    private IReadOnlyList<Vec2> _places = [];

    public ArcFormationTests() =>
        _owner = (IFormation)Stub.Of(typeof(IFormation), new()
        {
            ["get_Interval"] = _ => 0.5f,
            ["get_Distance"] = _ => 0.8f,
            ["get_UnitDiameter"] = _ => 1f,
            ["get_MinimumInterval"] = _ => 0.5f,
            ["get_MaximumInterval"] = _ => 0.5f,
            ["get_MinimumDistance"] = _ => 0.8f,
            ["get_MaximumDistance"] = _ => 0.8f,
            ["get_OverridenUnitCount"] = _ => null,
            ["BatchUnitPositions"] = call =>
            {
                _places = Enumerable.ToList((IEnumerable<Vec2>)call[1]!);
                return false;
            }
        });

    [Fact]
    public void The_game_places_the_men_along_the_arc()
    {
        _ = new ArcFormation(_owner, Arc.HalfCircle) { FlankWidth = 30 };

        var fromLeftToRight = _places.OrderBy(place => place.x).ToList();
        fromLeftToRight.Should().HaveCountGreaterThan(10);
        fromLeftToRight[0].y.Should().BeGreaterThan(5, "the wings reach for the enemy");
        fromLeftToRight[fromLeftToRight.Count / 2].y.Should().BeLessThan(0.5f, "the middle stays behind");
    }

    [Fact]
    public void Copy_of_the_arc_has_the_same_bend() =>
        new ArcFormation(_owner, Arc.Wide).Clone(_owner).Should().BeOfType<ArcFormation>().Which.Arc.Should().BeSameAs(Arc.Wide);
}

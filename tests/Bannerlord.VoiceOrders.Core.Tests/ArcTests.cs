using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class ArcTests
{
    private const float FileSpacing = 1.5f;
    private const float RankSpacing = 1.8f;

    [Theory]
    [InlineData(OrderKind.ArrangementArc)]
    [InlineData(OrderKind.ArrangementWideArc)]
    [InlineData(OrderKind.ArrangementConvexArc)]
    public void Every_place_is_found_by_its_position(OrderKind order)
    {
        foreach (var files in new[] { 1, 2, 5, 17, 64 })
        {
            var places = Arc.Of(order).PlacesFor(files, FileSpacing, RankSpacing);
            foreach (var (file, rank) in Enumerable.Range(0, files).SelectMany(file => Enumerable.Range(0, 3).Select(rank => (file, rank))))
            {
                places.NearestTo(places.PlaceOf(file, rank)).Should().Be((file, rank));
            }
        }
    }

    [Theory]
    [InlineData(OrderKind.ArrangementArc, false)]
    [InlineData(OrderKind.ArrangementWideArc, false)]
    [InlineData(OrderKind.ArrangementConvexArc, true)]
    public void Wings_reach_for_the_enemy_unless_the_arc_is_convex(OrderKind order, bool isBulging)
    {
        const int files = 51;
        var places = Arc.Of(order).PlacesFor(files, FileSpacing, RankSpacing);
        var left = places.PlaceOf(0, 0);
        var right = places.PlaceOf(files - 1, 0);

        places.PlaceOf(files / 2, 0).Length.Should().BeLessThan(0.01f, "the middle keeps the ordered place");
        left.X.Should().BeNegative();
        right.X.Should().BeApproximately(-left.X, 0.01f);
        (left.Y < -5).Should().Be(isBulging);
        (left.Y > 5).Should().Be(!isBulging);
        (places.FacingOf(0, 0).X < 0).Should().Be(isBulging, "everyone looks along the radius");
        places.PlaceOf(1, 0).DistanceTo(left).Should().BeApproximately(FileSpacing, 0.05f, "neighbours do not get in each other's way");
    }

    [Fact]
    public void Usual_arc_is_a_half_circle()
    {
        var places = Arc.HalfCircle.PlacesFor(51, FileSpacing, RankSpacing);
        var left = places.PlaceOf(0, 0);

        (-left.X).Should().BeApproximately(left.Y, 0.1f, "the enemy runs into it and is shot at from three sides");
        Arc.Wide.PlacesFor(51, FileSpacing, RankSpacing).PlaceOf(0, 0).Y.Should().BeLessThan(left.Y, "the wide arc is flatter");
    }

    [Theory]
    [InlineData(100, 50)]
    [InlineData(31, 16)]
    [InlineData(1, 1)]
    public void Men_stand_in_two_ranks(int units, int files) => Arc.FrontOf(units, FileSpacing).Should().Be(files * FileSpacing);

    [Fact]
    public void Few_men_do_not_crowd_in_the_second_rank()
    {
        var places = Arc.HalfCircle.PlacesFor(4, FileSpacing, RankSpacing);

        places.PlaceOf(0, 1).DistanceTo(places.PlaceOf(1, 1)).Should().BeGreaterThan(1.1f);
    }
}

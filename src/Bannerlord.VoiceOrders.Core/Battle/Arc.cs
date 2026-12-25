using System;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Battle;

public sealed class Arc
{
    private const int Ranks = 2;
    private const float HalfFile = 0.5f;
    private const float SmallestRadiusInRanks = 6;

    private readonly float _angle;
    private readonly int _bulge;

    private Arc(double angle, int bulge)
    {
        _angle = (float)angle;
        _bulge = bulge;
    }

    public static Arc HalfCircle { get; } = new(Math.PI, -1);

    public static Arc Wide { get; } = new(Math.PI / 2, -1);

    public static Arc Convex { get; } = new(Math.PI * 2 / 3, 1);

    public static Arc Of(OrderKind order) =>
        order switch
        {
            OrderKind.ArrangementArc => HalfCircle,
            OrderKind.ArrangementWideArc => Wide,
            OrderKind.ArrangementConvexArc => Convex,
            _ => throw new ArgumentOutOfRangeException(nameof(order), order, "The order is not about an arc.")
        };

    public static float FrontOf(int units, float fileSpacing) => Math.Max(1, (units + Ranks - 1) / Ranks) * fileSpacing;

    public ArcPlaces PlacesFor(int files, float fileSpacing, float rankSpacing) =>
        new(_bulge, Math.Max((files - 1) * fileSpacing / _angle, SmallestRadiusInRanks * rankSpacing), files, fileSpacing, rankSpacing);

    public readonly struct ArcPlaces
    {
        private readonly int _bulge;
        private readonly float _radius;
        private readonly int _files;
        private readonly float _fileSpacing;
        private readonly float _rankSpacing;

        internal ArcPlaces(int bulge, float radius, int files, float fileSpacing, float rankSpacing)
        {
            _bulge = bulge;
            _radius = radius;
            _files = files;
            _fileSpacing = fileSpacing;
            _rankSpacing = rankSpacing;
        }

        private FieldVector Center => new(0, -_bulge * _radius);

        public FieldVector PlaceOf(int file, int rank) => Center + FacingOf(file, rank) * (_bulge * _radius - rank * _rankSpacing);

        public FieldVector FacingOf(int file, int rank)
        {
            var turn = (file + ShiftOf(rank) - (_files - 1) / 2f) * _fileSpacing / _radius;
            return new FieldVector(_bulge * (float)Math.Sin(turn), (float)Math.Cos(turn));
        }

        public (int File, int Rank) NearestTo(FieldVector place)
        {
            var fromCenter = place - Center;
            var rank = (int)Math.Round(_bulge * (_radius - fromCenter.Length) / _rankSpacing);
            var turn = Math.Atan2(fromCenter.X, _bulge * fromCenter.Y);
            return ((int)Math.Round(turn * _radius / _fileSpacing + (_files - 1) / 2f - ShiftOf(rank)), rank);
        }

        private static float ShiftOf(int rank) => rank % 2 == 0 ? 0 : HalfFile;
    }
}

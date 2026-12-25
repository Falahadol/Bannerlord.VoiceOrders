using Bannerlord.VoiceOrders.Core.Battle;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders;

internal sealed class ArcFormation : LineFormation
{
    public ArcFormation(IFormation formation, Arc arc)
        : base(formation) => Arc = arc;

    public Arc Arc { get; }

    private Arc.ArcPlaces Places => PlacesWith(0);

    public override IFormationArrangement Clone(IFormation formation) => new ArcFormation(formation, Arc);

    public override Vec2? GetLocalDirectionOfUnitOrDefault(IFormationUnit unit) =>
        unit.FormationFileIndex >= 0 ? GetLocalDirectionOfUnit(unit.FormationFileIndex, unit.FormationRankIndex) : Vec2.Forward;

    protected override Vec2 GetLocalDirectionOfUnit(int fileIndex, int rankIndex) => Places.FacingOf(fileIndex, rankIndex).ToGame();

    protected override Vec2 GetLocalPositionOfUnit(int fileIndex, int rankIndex) => Places.PlaceOf(fileIndex, rankIndex).ToGame();

    protected override Vec2 GetLocalPositionOfUnitWithAdjustment(int fileIndex, int rankIndex, float distanceBetweenAgentsAdjustment) =>
        PlacesWith(distanceBetweenAgentsAdjustment).PlaceOf(fileIndex, rankIndex).ToGame();

    protected override bool TryGetUnitPositionIndexFromLocalPosition(Vec2 localPosition, out int fileIndex, out int rankIndex)
    {
        (fileIndex, rankIndex) = Places.NearestTo(localPosition.ToField());
        return fileIndex >= 0 && fileIndex < FileCount && rankIndex >= 0 && rankIndex < RankCount;
    }

    private Arc.ArcPlaces PlacesWith(float additionalSpacing) =>
        Arc.PlacesFor(FileCount, Interval + UnitDiameter + additionalSpacing, Distance + UnitDiameter);
}

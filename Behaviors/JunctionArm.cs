using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace KingdomBorders.Behaviors;

/// <summary>
/// Stores information about a segment endpoint arriving at a junction,
/// including which side each kingdom is on and the actual strip endpoint positions.
/// </summary>
internal class JunctionArm(BorderSegment segment, bool isHead)
{
    public BorderSegment Segment = segment;
    public bool IsHead = isHead; // true = segment's first point is at junction, false = last point
    public Kingdom? LeftKingdom;
    public Kingdom? RightKingdom;

    // Actual strip endpoint positions at the junction end, filled during segment processing.
    // "Left" strip = the strip on the left side of the smoothed polyline (positive offset).
    public Vec2 LeftInnerPt;
    public Vec2 LeftOuterPt;
    public Vec2 RightInnerPt;
    public Vec2 RightOuterPt;

    // Direction the segment travels AWAY from the junction (outward direction).
    public Vec2 OutwardDir;
}

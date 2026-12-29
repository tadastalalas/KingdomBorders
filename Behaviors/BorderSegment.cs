using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace KingdomBorders.Behaviors;

internal class BorderSegment
{
    public List<Vec2> Points = [];
    public Kingdom? KingdomA;
    public Kingdom? KingdomB;

    /// <summary>
    /// True if this segment forms a closed loop (exclave border).
    /// Closed loops get special smoothing and no endpoint trimming.
    /// </summary>
    public bool IsClosedLoop;

    /// <summary>
    /// For exclave segments, the kingdom that owns the exclave territory.
    /// </summary>
    public Kingdom? ExclaveKingdom;
}

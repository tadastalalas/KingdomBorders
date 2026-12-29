using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace KingdomBorders.Behaviors;

/// <summary>
/// Represents a disconnected territory blob (exclave) that has been separated
/// from the main grid so its borders can be drawn as a clean closed loop.
/// </summary>
internal class ExclaveBlob(Kingdom originalKingdom, Kingdom surroundingKingdom, List<(int x, int y)> cells)
{
    public Kingdom OriginalKingdom = originalKingdom;
    public Kingdom SurroundingKingdom = surroundingKingdom;
    public List<(int x, int y)> Cells = cells;
}

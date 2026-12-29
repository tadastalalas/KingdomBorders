using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace KingdomBorders.Behaviors;

/// <summary>
/// Collects strip geometry for a kingdom before creating the final meshes.
/// Each strip becomes its own GameEntity/Mesh so partial rebuilds can
/// touch only the strips whose region actually changed.
/// </summary>
internal class KingdomMeshBuilder(Kingdom kingdom, uint color)
{
    public Kingdom Kingdom = kingdom;
    public uint Color = color;
    public List<(List<Vec2> inner, List<Vec2> outer, Kingdom? other)> Strips = [];
}

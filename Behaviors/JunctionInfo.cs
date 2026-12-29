using System.Collections.Generic;
using TaleWorlds.Library;

namespace KingdomBorders.Behaviors;

/// <summary>
/// A point where 2 or more border segments from different kingdom pairs terminate.
/// A third border segment may pass straight through the junction without ending here.
/// </summary>
internal class JunctionInfo
{
    public Vec2 Position;
    public List<JunctionArm> Arms = [];
}

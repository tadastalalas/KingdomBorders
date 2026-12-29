using TaleWorlds.CampaignSystem;
using TaleWorlds.Engine;

namespace KingdomBorders.Behaviors;

internal class BorderEntityEntry(GameEntity entity, Kingdom kingdom)
{
    public GameEntity Entity = entity;
    public Kingdom Kingdom = kingdom;

    public long IdentityKey;

    // Set while queued in a chunked clear pass. Lets ContinueClearing() purge everything
    // that's actually been removed from the scene in one sweep once the queue drains.
    internal bool PendingRemoval;

    internal Kingdom? Other;
    internal bool IsWar;
    internal bool IsHalo;
    internal CampaignTime GlowUntil;

    internal float LastAlpha = -1f;
}

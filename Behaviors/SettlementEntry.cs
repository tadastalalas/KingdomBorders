using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace KingdomBorders.Behaviors;

/// <summary>
/// Pre-cached settlement data to avoid repeated property lookups during grid building.
/// </summary>
internal struct SettlementEntry
{
    public float X;
    public float Y;
    public Kingdom? Kingdom;

    // Identity of the settlement this entry represents, so PatchSettlementCacheForSettlements
    // can find and update one entry's Kingdom in place without rebuilding the whole cache.
    public Settlement Settlement;
}

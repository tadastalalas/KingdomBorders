using System.Collections.Generic;
using KingdomBorders.Core;
using KingdomBorders.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;

namespace KingdomBorders.Behaviors;

// Rebuilds only the borders of the kingdoms that won or lost land.
public partial class BorderRendererBehavior
{
    // Queued regeneration — accumulated while builds may be in progress
    private HashSet<Settlement>? _pendingRegenSettlements;

    // Explicitly tracked kingdoms that must be rebuilt (captured directly from events,
    // since after the event fires the settlement/clan references no longer point at the
    // old kingdom and we'd otherwise lose that side of the border).
    private HashSet<Kingdom>? _pendingRegenKingdoms;
    private bool _regenRequested;

    /// <summary>
    /// Processes any queued regeneration requests once the build pipeline is idle.
    /// Full rebuilds take priority over partial ones. Multiple events that arrive
    /// during an active build are coalesced and handled in a single pass here.
    /// </summary>
    private void ProcessQueuedRegeneration()
    {
        if (_fullRebuildRequested)
        {
            _fullRebuildRequested = false;
            _regenRequested = false;
            _pendingRegenSettlements = null;
            _pendingRegenKingdoms = null;

            KbLog.Debug("Processing queued full rebuild");
            FullRebuild();
            return;
        }

        if (_regenRequested)
        {
            _regenRequested = false;
            HashSet<Settlement>? settlements = _pendingRegenSettlements;
            HashSet<Kingdom>? kingdoms = _pendingRegenKingdoms;
            _pendingRegenSettlements = null;
            _pendingRegenKingdoms = null;

            bool hasSettlements = settlements != null && settlements.Count > 0;
            bool hasKingdoms = kingdoms != null && kingdoms.Count > 0;

            if (hasSettlements || hasKingdoms)
            {
                RegenerateForSettlements(settlements, kingdoms);
            }
            return;
        }

        if (_isInitialized)
        {
            CheckSettingsChanged();
            CheckPlayerKingdomChanged();
            if (_labelInfoDirty)
            {
                _labelInfoDirty = false;
                Labels?.RefreshInfo();
            }
        }
    }

    /// <summary>
    /// Adds a kingdom to the pending regen set if non-null. Called from event handlers
    /// to explicitly capture both the old and new kingdom sides of a border change,
    /// since after the event fires the settlement/clan references no longer point
    /// at the old kingdom.
    /// </summary>
    private void QueueAffectedKingdom(Kingdom? kingdom)
    {
        if (kingdom == null)
            return;

        if (_pendingRegenKingdoms == null)
            _pendingRegenKingdoms = new HashSet<Kingdom>();

        _pendingRegenKingdoms.Add(kingdom);
    }

    private void OnSettlementOwnerChanged(Settlement settlement, bool openToClaim,
        Hero newOwner, Hero oldOwner, Hero capturerHero,
        ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
    {
        if (!_isInitialized)
            return;

        // Verified against BLSource ChangeKingdomAction.ApplyInternal:
        // ByLeaveFaction only fires during LeaveKingdom, transferring the fief from the
        // leaving clan to the ruler clan of the SAME kingdom. Territory doesn't change,
        // so any regen is pure waste.
        if (detail == ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByLeaveFaction)
            return;

        Kingdom? oldKingdom = oldOwner?.Clan?.Kingdom;
        Kingdom? newKingdom = newOwner?.Clan?.Kingdom;

        // Skip if neither side belongs to a kingdom — no visible borders affected
        if (oldKingdom == null && newKingdom == null)
            return;

        // Skip same-kingdom transfers (ByKingDecision after siege, gifts within a realm,
        // same-kingdom barters, etc.). The fief stays inside the same kingdom's territory
        // so no border line moves.
        if (oldKingdom != null && newKingdom != null && oldKingdom == newKingdom)
            return;

        // Skip villages — their bound town/castle changing hands already covers them,
        // and we add bound villages explicitly below when tracking a town/castle.
        // Verified against BLSource: ChangeOwnerOfSettlementAction.ApplyInternal fires
        // a single OnSettlementOwnerChanged for the target settlement only — bound
        // villages get SetVisualAsDirty() but no event, so we must re-add them here.
        if (settlement.IsVillage)
            return;

        if (_pendingRegenSettlements == null)
            _pendingRegenSettlements = new HashSet<Settlement>();

        _pendingRegenSettlements.Add(settlement);

        if (settlement.BoundVillages != null)
        {
            foreach (Village? village in settlement.BoundVillages)
            {
                if (village?.Settlement != null)
                    _pendingRegenSettlements.Add(village.Settlement);
            }
        }

        // Capture BOTH sides explicitly. The old kingdom may have lost its only
        // adjacency with the new kingdom, so segment-neighbor expansion in
        // RegenerateForSettlements might not rediscover it.
        QueueAffectedKingdom(oldKingdom);
        QueueAffectedKingdom(newKingdom);

        _regenRequested = true;
        _labelInfoDirty = true; // fief counts changed even when the grid (and so the labels) does not
    }

    private void OnClanChangedKingdom(Clan clan, Kingdom? oldKingdom, Kingdom? newKingdom,
        ChangeKingdomAction.ChangeKingdomActionDetail detail, bool showNotification)
    {
        if (!_isInitialized)
            return;

        _labelInfoDirty = true;

        // --- Filter out events that don't affect borders ---
        // Verified against BLSource ChangeKingdomAction.ApplyInternal:

        // Mercenary clans never own fiefs, so joining/leaving as mercenary changes no borders.
        if (detail == ChangeKingdomAction.ChangeKingdomActionDetail.JoinAsMercenary ||
            detail == ChangeKingdomAction.ChangeKingdomActionDetail.LeaveAsMercenary)
        {
            return;
        }

        // LeaveKingdom: game loops clan.Settlements and calls
        // ChangeOwnerOfSettlementAction.ApplyByLeaveFaction(kingdom.Leader, fief) for each.
        // Ownership moves within the same kingdom (to the ruler's clan), so borders don't
        // change. We also explicitly filter ByLeaveFaction in OnSettlementOwnerChanged.
        if (detail == ChangeKingdomAction.ChangeKingdomActionDetail.LeaveKingdom)
            return;

        // LeaveByClanDestruction: fiefs are transferred earlier by DestroyClanAction via
        // ChangeOwnerOfSettlementAction.ApplyByDestroyClan, so OnSettlementOwnerChanged
        // already covered each fief before this event fires.
        if (detail == ChangeKingdomAction.ChangeKingdomActionDetail.LeaveByClanDestruction)
            return;

        // LeaveByKingdomDestruction: fiefs are transferred earlier via DestroyClanAction
        // on every clan of the dying kingdom (see DestroyKingdomAction.ApplyInternal).
        // OnSettlementOwnerChanged already handled every affected fief.
        if (detail == ChangeKingdomAction.ChangeKingdomActionDetail.LeaveByKingdomDestruction)
            return;

        // --- Remaining cases that DO affect borders and have NO ChangeOwnerOfSettlementAction ---
        // JoinKingdom:           clan with fiefs joins another kingdom (fiefs move with them).
        // JoinKingdomByDefection: same as JoinKingdom.
        // LeaveWithRebellion:    clan keeps fiefs but becomes independent (Kingdom=null).
        // CreateKingdom:         founding clan's fiefs become territory of the new kingdom.

        if (oldKingdom == null && newKingdom == null)
            return;

        bool hasRelevantFiefs = false;
        foreach (Settlement? s in clan.Settlements)
        {
            if (s.IsTown || s.IsCastle)
            {
                hasRelevantFiefs = true;
                break;
            }
        }

        if (!hasRelevantFiefs)
            return;

        if (_pendingRegenSettlements == null)
            _pendingRegenSettlements = new HashSet<Settlement>();

        int fiefCount = 0;
        foreach (Settlement? s in clan.Settlements)
        {
            if (s.IsTown || s.IsCastle)
            {
                _pendingRegenSettlements.Add(s);
                fiefCount++;
                if (s.BoundVillages != null)
                {
                    foreach (Village? village in s.BoundVillages)
                    {
                        if (village?.Settlement != null)
                            _pendingRegenSettlements.Add(village.Settlement);
                    }
                }
            }
        }

        // Capture BOTH kingdoms from the event parameters. At this point clan.Settlements
        // all report the NEW kingdom (for joins / CreateKingdom) or null (for rebellion),
        // so oldKingdom has to come from the event.
        QueueAffectedKingdom(oldKingdom);
        QueueAffectedKingdom(newKingdom);

        _regenRequested = true;
        KbLog.Debug($"Clan {clan.Name} changed kingdom ({detail}) with {fiefCount} fiefs — queued regen");
    }

    private void RegenerateForSettlements(HashSet<Settlement>? changedSettlements, HashSet<Kingdom>? explicitlyAffectedKingdoms)
    {
        if (Renderer == null || _calculator == null)
            return;

        DiagBeginRebuild();

        if (_cachedKingdoms == null)
        {
            KbLog.Debug("No cached builders — falling back to full rebuild");
            FullRebuild();
            return;
        }

        int settlementCount = changedSettlements?.Count ?? 0;
        int explicitKingdomCount = explicitlyAffectedKingdoms?.Count ?? 0;
        KbLog.Debug($"Regenerating borders for {settlementCount} changed settlements " +
                   $"and {explicitKingdomCount} explicitly queued kingdoms...");

        _diagSw.Restart();
        bool gridChanged;
        if (settlementCount > 0)
        {
            gridChanged = _calculator.RebuildTerritoryGridAroundSettlements(changedSettlements);
        }
        else
        {
            gridChanged = _calculator.RebuildTerritoryGridForKingdoms(explicitlyAffectedKingdoms);
        }
        DiagEnd(ref _diagGridMs, ref _diagGridMax);

        if (!gridChanged)
        {
            KbLog.Debug("Grid unchanged after partial rebuild — skipping regen");
            _preservedStripKeys = null;

            DiagLogIfRebuildComplete();

            _phase = BuildPhase.Idle;
            return;
        }

        // --- Identify directly affected kingdoms ---
        HashSet<Kingdom> directlyAffected = [];
        if (explicitlyAffectedKingdoms != null)
        {
            foreach (Kingdom k in explicitlyAffectedKingdoms)
            {
                if (k != null)
                    directlyAffected.Add(k);
            }
        }

        HashSet<Kingdom>? glow = null;
        if (changedSettlements != null)
        {
            foreach (Settlement s in changedSettlements)
            {
                Kingdom? kingdom = s.IsVillage ? s.Village?.Bound?.OwnerClan?.Kingdom : s.OwnerClan?.Kingdom;
                if (kingdom == null) continue;
                directlyAffected.Add(kingdom);
                glow ??= [];
                glow.Add(kingdom); // current owner = gaining side
            }
        }
        Renderer.GlowKingdoms = glow;

        // Safety net for the scoped edge search below: with zero directly-affected kingdoms
        // there's nothing to look for, and an empty result there would otherwise be
        // mistaken for "no borders exist anywhere on the map" a few lines down.
        if (directlyAffected.Count == 0)
        {
            KbLog.Debug("No directly affected kingdoms resolved — skipping regen");
            _preservedStripKeys = null;

            DiagLogIfRebuildComplete();

            _phase = BuildPhase.Idle;
            return;
        }

        _diagSw.Restart();

        // Pass 1: scoped to directly-affected kingdoms, just to discover which OTHER
        // kingdoms are adjacent to them.
        List<BorderEdge> initialEdges = _calculator.FindBorderEdgesForKingdoms(directlyAffected);
        List<BorderEdge> initialExclaveEdges = _calculator.FindExclaveBorderEdgesForKingdoms(directlyAffected);
        initialEdges.AddRange(initialExclaveEdges);

        if (initialEdges.Count == 0)
        {
            // The directly affected kingdoms have no cells left (e.g. a kingdom's last fief went to a
            // kingdomless clan). That says nothing about the rest of the map, so rebuild all of it
            // instead of clearing it; a map that really has no border ends in FindEdgesAndChain.
            KbLog.Debug("No border edges for the affected kingdoms — falling back to full rebuild");
            FullRebuild();
            return;
        }

        List<BorderSegment> initialSegments = _calculator.ChainEdges(initialEdges);

        _affectedKingdoms = new HashSet<Kingdom>(directlyAffected);
        foreach (BorderSegment seg in initialSegments)
        {
            if (seg.KingdomA == null || seg.KingdomB == null)
                continue;

            bool aAffected = directlyAffected.Contains(seg.KingdomA);
            bool bAffected = directlyAffected.Contains(seg.KingdomB);

            if (aAffected && seg.KingdomB != null)
                _affectedKingdoms.Add(seg.KingdomB);
            if (bAffected && seg.KingdomA != null)
                _affectedKingdoms.Add(seg.KingdomA);
        }

        // Pass 2: re-search scoped to the now-final _affectedKingdoms set. Required for
        // correct junction reconstruction — a junction where an affected kingdom meets two
        // OTHER kingdoms needs the segment between those two others as well, even though
        // neither side of it changed ownership, or that corner join ends up with a single
        // arm instead of two and gets silently skipped.
        List<BorderEdge> edges = _calculator.FindBorderEdgesForKingdoms(_affectedKingdoms);
        List<BorderEdge> exclaveEdges = _calculator.FindExclaveBorderEdgesForKingdoms(_affectedKingdoms);
        edges.AddRange(exclaveEdges);

        List<BorderSegment> segments = _calculator.ChainEdges(edges);

        _junctions = _calculator.FindJunctions(segments);
        _junctionKeys = _calculator.GetJunctionKeys(_junctions);

        DiagEnd(ref _diagEdgeChainMs, ref _diagEdgeChainMax);

        KbLog.Debug($"Affected kingdoms: {_affectedKingdoms.Count} " +
                   $"(directly: {directlyAffected.Count}, expanded with neighbors: {_affectedKingdoms.Count - directlyAffected.Count})");
        if (ModSettings.LoggingEnabled)
        {
            foreach (Kingdom k in _affectedKingdoms)
                KbLog.Debug($"  - {k.Name}");
        }

        foreach (Kingdom k in _affectedKingdoms)
            _cachedKingdoms.Remove(k);

        KbLog.Debug($"Queuing {segments.Count} border segments...");

        _pendingSegments = segments;
        _pendingIndex = 0;
        _renderedCount = 0;
        _skippedCount = 0;
        _kingdomBuilders = new Dictionary<Kingdom, KingdomMeshBuilder>();
        // Old strips are not removed yet — the content-hash diff at the end of ProcessPendingSegments
        // decides which are stale once the new geometry exists.
        _phase = BuildPhase.ProcessingSegments;
    }
}

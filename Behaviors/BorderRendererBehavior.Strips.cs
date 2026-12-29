using System;
using System.Collections.Generic;
using KingdomBorders.Core;
using KingdomBorders.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace KingdomBorders.Behaviors;

// Turns border segments into one strip per kingdom, in small steps.
public partial class BorderRendererBehavior
{
    // Incremental generation state
    private List<BorderSegment> _pendingSegments = [];
    private int _pendingIndex;
    private int _renderedCount;
    private int _skippedCount;

    // Per-kingdom mesh builders collected during incremental processing
    private Dictionary<Kingdom, KingdomMeshBuilder> _kingdomBuilders = [];

    // Junction data for the current build
    private List<JunctionInfo>? _junctions;
    private HashSet<long>? _junctionKeys;

    private KingdomMeshBuilder GetBuilder(Kingdom kingdom)
    {
        if (!_kingdomBuilders.TryGetValue(kingdom, out KingdomMeshBuilder? builder))
        {
            builder = new KingdomMeshBuilder(kingdom, BorderCalculator.GetKingdomColor(kingdom));
            _kingdomBuilders[kingdom] = builder;
        }
        return builder;
    }

    /// <summary>
    /// Returns true if the given segment should be processed in the current build.
    /// During a partial rebuild, only segments touching at least one affected kingdom
    /// are processed. During a full rebuild (_affectedKingdoms is null), all are processed.
    /// </summary>
    private bool ShouldProcessSegment(BorderSegment segment)
    {
        if (ModSettings.OnlyPlayerBorders)
        {
            Kingdom? pk = Clan.PlayerClan?.Kingdom;
            if (pk != null && segment.KingdomA != pk && segment.KingdomB != pk && segment.ExclaveKingdom != pk)
                return false;
        }

        if (_affectedKingdoms == null)
            return true; // Full rebuild — process everything

        // Closed-loop (exclave) segments: the surrounding kingdom can legitimately be null
        // when the exclave borders kingdomless territory. Trust ExclaveKingdom in that case
        // so we don't silently drop the exclave's own border during partial rebuilds.
        if (segment.IsClosedLoop && segment.ExclaveKingdom != null)
        {
            return _affectedKingdoms.Contains(segment.ExclaveKingdom);
        }

        // Process if either side of the segment belongs to an affected kingdom
        bool aAffected = segment.KingdomA != null && _affectedKingdoms.Contains(segment.KingdomA);
        bool bAffected = segment.KingdomB != null && _affectedKingdoms.Contains(segment.KingdomB);

        return aAffected || bAffected;
    }

    /// <summary>
    /// Returns true if the given kingdom should have its strip geometry rebuilt.
    /// During a full rebuild, all kingdoms are rebuilt. During a partial rebuild,
    /// only affected kingdoms get new strips — unaffected kingdoms retain their
    /// existing cached mesh entities in the scene.
    /// </summary>
    private bool IsKingdomAffected(Kingdom kingdom)
    {
        if (_affectedKingdoms == null)
            return true; // Full rebuild — all kingdoms are affected

        return _affectedKingdoms.Contains(kingdom);
    }

    private void ProcessPendingSegments()
    {
        int processed = 0;

        // Border dimensions
        float borderGap = ModSettings.BorderGap;
        float borderWidth = ModSettings.BorderWidth;
        int cornerSmoothing = ModSettings.CornerSmoothing;
        float innerOffset = borderGap * 0.5f;
        float outerOffset = innerOffset + borderWidth;

        while (_pendingIndex < _pendingSegments.Count && processed < Balance.SegmentsPerTick)
        {
            BorderSegment segment = _pendingSegments[_pendingIndex];
            _pendingIndex++;
            processed++;

            if (segment.Points.Count < 2)
            {
                _skippedCount++;
                continue;
            }

            // Both sides null can't occur (an edge needs differing cells). One null side means a kingdom
            // borders kingdomless territory (independent / rebel clan): draw that kingdom's strip only.
            if (segment.KingdomA == null && segment.KingdomB == null)
            {
                _skippedCount++;
                continue;
            }

            // Skip segments that don't involve any affected kingdom (partial rebuild only)
            if (!ShouldProcessSegment(segment))
            {
                _skippedCount++;
                continue;
            }

            // === Closed loop (exclave) processing ===
            if (segment.IsClosedLoop)
            {
                ProcessClosedLoopSegment(segment, innerOffset, outerOffset, cornerSmoothing);
                continue;
            }

            // === Open segment processing ===
            List<Vec2> smoothed = _calculator.SmoothChaikin(segment.Points, iterations: cornerSmoothing);

            // Determine trim amount per endpoint:
            // - At a junction: trim by outerOffset to make room for the join
            // - Not at junction: trim by innerOffset (original behavior)
            JunctionArm? headArm = _calculator.FindArmAtJunction(segment, true, _junctions, _junctionKeys);
            JunctionArm? tailArm = _calculator.FindArmAtJunction(segment, false, _junctions, _junctionKeys);

            float headTrim = headArm != null ? outerOffset : innerOffset;
            float tailTrim = tailArm != null ? outerOffset : innerOffset;

            smoothed = BorderCalculator.TrimPolylineEnds(smoothed, headTrim, tailTrim);

            if (smoothed.Count < 2)
            {
                _skippedCount++;
                continue;
            }

            (Kingdom? leftKingdom, Kingdom? rightKingdom) = _calculator.DetermineKingdomSides(
                smoothed, segment.KingdomA, segment.KingdomB);

            List<Vec2> leftLineInner = BorderCalculator.OffsetPolyline(smoothed, innerOffset);
            List<Vec2> leftLineOuter = BorderCalculator.OffsetPolyline(smoothed, outerOffset);
            List<Vec2> rightLineInner = BorderCalculator.OffsetPolyline(smoothed, -innerOffset);
            List<Vec2> rightLineOuter = BorderCalculator.OffsetPolyline(smoothed, -outerOffset);

            // Only add strips for kingdoms that are being rebuilt.
            // Unaffected kingdoms already have their mesh entities in the scene.
            if (leftKingdom != null && IsKingdomAffected(leftKingdom))
            {
                GetBuilder(leftKingdom).Strips.Add((leftLineInner, leftLineOuter, rightKingdom));
                _renderedCount++;
            }

            if (rightKingdom != null && IsKingdomAffected(rightKingdom))
            {
                GetBuilder(rightKingdom).Strips.Add((rightLineInner, rightLineOuter, leftKingdom));
                _renderedCount++;
            }

            // Compute outward direction at each junction endpoint.
            // "Outward" = direction the segment travels AWAY from the junction.
            if (headArm != null)
            {
                headArm.LeftKingdom = leftKingdom;
                headArm.RightKingdom = rightKingdom;
                headArm.LeftInnerPt = leftLineInner[0];
                headArm.LeftOuterPt = leftLineOuter[0];
                headArm.RightInnerPt = rightLineInner[0];
                headArm.RightOuterPt = rightLineOuter[0];
                // Head is at index 0, so outward = from index 0 toward index 1
                Vec2 headDir = (smoothed[1] - smoothed[0]).Normalized();
                headArm.OutwardDir = headDir;
            }

            if (tailArm != null)
            {
                tailArm.LeftKingdom = leftKingdom;
                tailArm.RightKingdom = rightKingdom;
                int lastIdx = leftLineInner.Count - 1;
                tailArm.LeftInnerPt = leftLineInner[lastIdx];
                tailArm.LeftOuterPt = leftLineOuter[lastIdx];
                tailArm.RightInnerPt = rightLineInner[lastIdx];
                tailArm.RightOuterPt = rightLineOuter[lastIdx];
                // Tail is at last index, so outward = from last-1 toward last
                int lastSmoothed = smoothed.Count - 1;
                Vec2 tailDir = (smoothed[lastSmoothed] - smoothed[lastSmoothed - 1]).Normalized();
                tailArm.OutwardDir = tailDir;
            }
        }

        if (_pendingIndex >= _pendingSegments.Count)
        {
            GenerateJunctionJoins(innerOffset, outerOffset, cornerSmoothing);

            _pendingSegments = null!;
            _junctions = null;
            _junctionKeys = null;

            _pendingFlush = new List<KingdomMeshBuilder>(_kingdomBuilders.Values);
            _flushIndex = 0;
            _flushStripIndex = 0;
            _flushCreated = 0;
            _flushPoints = 0;
            _flushFailed = 0;
            _kingdomBuilders = null!;

            if (_affectedKingdoms != null)
            {
                // Partial rebuild: keep every old strip whose geometry is unchanged, remove the rest.
                _preservedStripKeys = Renderer!.BeginClearDiff(_affectedKingdoms, _pendingFlush);
                _phase = BuildPhase.ClearingEntities;
            }
            else
            {
                _preservedStripKeys = null;
                _phase = BuildPhase.FlushingMeshes;
            }

            KbLog.Debug($"Processed {_renderedCount} strips, skipped {_skippedCount} segments. Flushing {_pendingFlush.Count} kingdom meshes...");
        }
    }

    /// <summary>
    /// Processes a closed-loop exclave segment. Uses closed-loop smoothing and
    /// closed-loop offset so all corners are smooth with no gap at the seam.
    ///
    /// Always draws BOTH sides of the loop (same as open segments). The earlier
    /// "exclave kingdom only" optimization was incorrect: after exclave detection
    /// rewrites the grid, the surrounding kingdom's main border traces only the
    /// outer extent of its territory and does NOT cover the exclave hole inside
    /// it — so the closed loop is the only place that boundary is drawn. Drawing
    /// just one side produced a single floating strip that visually overlapped
    /// nearby strips. Both sides → consistent double border everywhere.
    ///
    /// Partial-rebuild gating (IsKingdomAffected) is kept per side so we don't
    /// re-render strips for kingdoms outside the affected set.
    /// </summary>
    private void ProcessClosedLoopSegment(BorderSegment segment, float innerOffset, float outerOffset, int cornerSmoothing)
    {
        List<Vec2> smoothed = _calculator.SmoothChaikinClosed(segment.Points, iterations: cornerSmoothing);

        if (smoothed.Count < 3)
        {
            _skippedCount++;
            return;
        }

        // No trimming for closed loops — they have no endpoints

        (Kingdom? leftKingdom, Kingdom? rightKingdom) = _calculator.DetermineKingdomSides(
            smoothed, segment.KingdomA, segment.KingdomB);

        // Use closed-loop offset so the seam point gets properly averaged perpendiculars
        List<Vec2> leftLineInner = BorderCalculator.OffsetPolylineClosed(smoothed, innerOffset);
        List<Vec2> leftLineOuter = BorderCalculator.OffsetPolylineClosed(smoothed, outerOffset);
        List<Vec2> rightLineInner = BorderCalculator.OffsetPolylineClosed(smoothed, -innerOffset);
        List<Vec2> rightLineOuter = BorderCalculator.OffsetPolylineClosed(smoothed, -outerOffset);

        // Close the loops by appending the first point at the end
        leftLineInner.Add(leftLineInner[0]);
        leftLineOuter.Add(leftLineOuter[0]);
        rightLineInner.Add(rightLineInner[0]);
        rightLineOuter.Add(rightLineOuter[0]);

        // Always draw both sides (subject to null and partial-rebuild gating).
        if (leftKingdom != null && IsKingdomAffected(leftKingdom))
        {
            GetBuilder(leftKingdom).Strips.Add((leftLineInner, leftLineOuter, rightKingdom));
            _renderedCount++;
        }
        if (rightKingdom != null && IsKingdomAffected(rightKingdom))
        {
            GetBuilder(rightKingdom).Strips.Add((rightLineInner, rightLineOuter, leftKingdom));
            _renderedCount++;
        }
    }

    /// <summary>
    /// For each junction, finds pairs of arms that share a kingdom and generates
    /// a smooth bevel/miter join connecting their strip endpoints.
    /// During partial rebuilds, only junctions touching an affected kingdom are processed.
    /// </summary>
    private void GenerateJunctionJoins(float innerOffset, float outerOffset, int cornerSmoothing)
    {
        if (_junctions == null || _junctions.Count == 0)
            return;

        int curveSegments = Math.Max(Balance.MinJoinCurve, cornerSmoothing * Balance.JoinCurvePointsPerSmoothing);
        int joinsGenerated = 0;

        Kingdom? playerKingdom = Clan.PlayerClan?.Kingdom;
        bool onlyPlayer = ModSettings.OnlyPlayerBorders && playerKingdom != null;

        foreach (JunctionInfo junction in _junctions)
        {
            if (junction.Arms.Count < 2)
                continue;

            // During partial rebuild, skip junctions that don't touch any affected kingdom
            if (_affectedKingdoms != null)
            {
                bool junctionAffected = false;
                foreach (JunctionArm arm in junction.Arms)
                {
                    if ((arm.LeftKingdom != null && _affectedKingdoms.Contains(arm.LeftKingdom)) ||
                        (arm.RightKingdom != null && _affectedKingdoms.Contains(arm.RightKingdom)))
                    {
                        junctionAffected = true;
                        break;
                    }
                }
                if (!junctionAffected)
                    continue;
            }

            // Collect all kingdoms present at this junction
            HashSet<Kingdom> kingdomsAtJunction = [];
            foreach (JunctionArm arm in junction.Arms)
            {
                if (arm.LeftKingdom != null) kingdomsAtJunction.Add(arm.LeftKingdom);
                if (arm.RightKingdom != null) kingdomsAtJunction.Add(arm.RightKingdom);
            }

            foreach (Kingdom kingdom in kingdomsAtJunction)
            {
                if (kingdom == null)
                    continue;

                if (onlyPlayer && kingdom != playerKingdom)
                    continue;

                if (!IsKingdomAffected(kingdom))
                    continue;

                List<(Vec2 inner, Vec2 outer, Vec2 outwardDir, float angle)> stripEnds = [];

                foreach (JunctionArm arm in junction.Arms)
                {
                    if (arm.LeftKingdom == kingdom)
                    {
                        Vec2 mid = (arm.LeftInnerPt + arm.LeftOuterPt) * 0.5f;
                        float angle = (float)Math.Atan2(
                            mid.y - junction.Position.y,
                            mid.x - junction.Position.x);
                        stripEnds.Add((arm.LeftInnerPt, arm.LeftOuterPt, arm.OutwardDir, angle));
                    }
                    else if (arm.RightKingdom == kingdom)
                    {
                        Vec2 mid = (arm.RightInnerPt + arm.RightOuterPt) * 0.5f;
                        float angle = (float)Math.Atan2(
                            mid.y - junction.Position.y,
                            mid.x - junction.Position.x);
                        stripEnds.Add((arm.RightInnerPt, arm.RightOuterPt, arm.OutwardDir, angle));
                    }
                }

                if (stripEnds.Count < 2)
                    continue;

                stripEnds.Sort((a, b) => a.angle.CompareTo(b.angle));

                if (stripEnds.Count == 2)
                {
                    (List<Vec2> inner, List<Vec2> outer) join = BorderCalculator.GenerateJunctionJoin(
                        stripEnds[0].inner, stripEnds[0].outer, stripEnds[0].outwardDir,
                        stripEnds[1].inner, stripEnds[1].outer, stripEnds[1].outwardDir,
                        curveSegments);

                    if (join.inner != null && join.inner.Count >= 2)
                    {
                        GetBuilder(kingdom).Strips.Add((join.inner, join.outer, null));
                        joinsGenerated++;
                    }
                }
                else
                {
                    for (int i = 0; i < stripEnds.Count; i++)
                    {
                        int next = (i + 1) % stripEnds.Count;

                        (List<Vec2> inner, List<Vec2> outer) join = BorderCalculator.GenerateJunctionJoin(
                            stripEnds[i].inner, stripEnds[i].outer, stripEnds[i].outwardDir,
                            stripEnds[next].inner, stripEnds[next].outer, stripEnds[next].outwardDir,
                            curveSegments);

                        if (join.inner != null && join.inner.Count >= 2)
                        {
                            GetBuilder(kingdom).Strips.Add((join.inner, join.outer, null));
                            joinsGenerated++;
                        }
                    }
                }
            }
        }
        KbLog.Debug($"Generated {joinsGenerated} junction join strips");
    }
}

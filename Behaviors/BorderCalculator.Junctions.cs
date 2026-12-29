using System;
using System.Collections.Generic;
using KingdomBorders.Core;
using KingdomBorders.Diagnostics;
using TaleWorlds.Library;

namespace KingdomBorders.Behaviors;

// Points where the borders of three or more kingdoms meet.
internal partial class BorderCalculator
{
    /// <summary>
    /// Detects junctions where 2 or more border segments from different kingdom pairs
    /// terminate at the same point. The pass-through border (if any) chains straight
    /// through and doesn't have an endpoint here — only the turning borders do.
    /// </summary>
    public List<JunctionInfo> FindJunctions(List<BorderSegment> segments)
    {
        // Group segment endpoints by quantized position
        Dictionary<long, List<(BorderSegment segment, bool isHead)>> endpointMap = [];

        foreach (BorderSegment seg in segments)
        {
            if (seg.Points.Count < 2)
                continue;

            // Closed loops have no endpoints — skip them for junction detection
            if (seg.IsClosedLoop)
                continue;

            Vec2 head = seg.Points[0];
            Vec2 tail = seg.Points[seg.Points.Count - 1];

            long headKey = HashPoint(head);
            long tailKey = HashPoint(tail);

            if (!endpointMap.ContainsKey(headKey))
                endpointMap[headKey] = [];
            endpointMap[headKey].Add((seg, true));

            if (!endpointMap.ContainsKey(tailKey))
                endpointMap[tailKey] = [];
            endpointMap[tailKey].Add((seg, false));
        }

        List<JunctionInfo> junctions = [];
        int turningArms = 0;

        foreach (KeyValuePair<long, List<(BorderSegment segment, bool isHead)>> kvp in endpointMap)
        {
            // A junction needs at least 2 segment endpoints from different kingdom pairs.
            // The pass-through border doesn't end here — it chains straight through.
            if (kvp.Value.Count < 2)
                continue;

            // Verify at least 2 different kingdom pairs meet here
            HashSet<long> pairs = [];
            foreach ((BorderSegment seg, bool _) in kvp.Value)
            {
                // Create a canonical pair key from the two kingdom hash codes
                int hA = seg.KingdomA?.GetHashCode() ?? 0;
                int hB = seg.KingdomB?.GetHashCode() ?? 0;
                long pairKey = hA < hB
                    ? ((long)hA << 32) | (uint)hB
                    : ((long)hB << 32) | (uint)hA;
                pairs.Add(pairKey);
            }

            if (pairs.Count < 2)
                continue;

            // Compute average position of all endpoints at this junction
            Vec2 avgPos = Vec2.Zero;
            foreach ((BorderSegment seg, bool isHead) in kvp.Value)
            {
                Vec2 pt = isHead ? seg.Points[0] : seg.Points[seg.Points.Count - 1];
                avgPos += pt;
            }
            avgPos *= (1f / kvp.Value.Count);

            JunctionInfo junction = new JunctionInfo { Position = avgPos };

            foreach ((BorderSegment seg, bool isHead) in kvp.Value)
            {
                junction.Arms.Add(new JunctionArm(seg, isHead));
            }

            junctions.Add(junction);
            turningArms += junction.Arms.Count;
        }

        KbLog.Debug($"Found {junctions.Count} junctions ({turningArms} turning arms)");
        return junctions;
    }

    /// <summary>
    /// Generates a smooth bevel/miter join strip connecting two strip endpoints at a junction.
    /// Uses the actual inner→outer perpendicular of each strip endpoint to correctly
    /// determine which side is concave vs convex, independent of the segment's centerline
    /// direction. This ensures both kingdoms at a junction get correct rounded corners.
    /// </summary>
    public static (List<Vec2> inner, List<Vec2> outer) GenerateJunctionJoin(
        Vec2 ptA_inner, Vec2 ptA_outer, Vec2 dirA,
        Vec2 ptB_inner, Vec2 ptB_outer, Vec2 dirB,
        int curveSegments)
    {
        curveSegments = Math.Max(Balance.MinJoinCurvePoints, curveSegments);

        // Determine which side is concave vs convex by checking whether the outer
        // points are farther from or closer to the midpoint between the two strip centers.
        // This works correctly regardless of which side of the border centerline the
        // kingdom's strip is on.
        Vec2 midA = (ptA_inner + ptA_outer) * 0.5f;
        Vec2 midB = (ptB_inner + ptB_outer) * 0.5f;
        Vec2 junctionMid = (midA + midB) * 0.5f;

        // The "outer" points of the strip face AWAY from the border centerline.
        // At a convex (outside) turn, outer points are farther from the junction center.
        // At a concave (inside) turn, outer points are closer to the junction center.
        float outerDistA = (ptA_outer - junctionMid).LengthSquared;
        float innerDistA = (ptA_inner - junctionMid).LengthSquared;

        // If outer is farther from junction center → this strip is on the convex (outside)
        // of the turn → outer gets the Bezier curve, inner gets the miter.
        // If outer is closer → this strip is on the concave (inside) → swap roles.
        bool outerIsConvex = outerDistA >= innerDistA;

        Vec2 concaveA, concaveB, convexA, convexB;

        if (outerIsConvex)
        {
            // Normal case: inner=concave (miter), outer=convex (curve)
            concaveA = ptA_inner;
            concaveB = ptB_inner;
            convexA = ptA_outer;
            convexB = ptB_outer;
        }
        else
        {
            // Flipped case: outer=concave (miter), inner=convex (curve)
            concaveA = ptA_outer;
            concaveB = ptB_outer;
            convexA = ptA_inner;
            convexB = ptB_inner;
        }

        // --- Concave side: miter intersection ---
        Vec2 miterPt;
        if (!TryLineIntersection(concaveA, dirA, concaveB, dirB, out miterPt))
        {
            miterPt = (concaveA + concaveB) * 0.5f;
        }

        // Clamp miter to avoid extremely long spikes on near-parallel segments
        float miterDistA = (miterPt - concaveA).Length;
        float miterDistB = (miterPt - concaveB).Length;
        float stripWidth = (ptA_outer - ptA_inner).Length;
        float maxMiter = stripWidth * Balance.MaxMiterInStripWidths;

        if (miterDistA > maxMiter || miterDistB > maxMiter)
        {
            miterPt = (concaveA + concaveB) * 0.5f;
        }

        List<Vec2> concavePts = new(3) { concaveA, miterPt, concaveB };

        // --- Convex side: smooth rounded curve ---
        Vec2 controlPt;
        if (!TryLineIntersection(convexA, dirA, convexB, dirB, out controlPt))
        {
            controlPt = (convexA + convexB) * 0.5f;
        }

        float ctrlDistA = (controlPt - convexA).Length;
        float ctrlDistB = (controlPt - convexB).Length;
        if (ctrlDistA > maxMiter || ctrlDistB > maxMiter)
        {
            controlPt = (convexA + convexB) * 0.5f;
        }

        List<Vec2> convexPts = new(curveSegments + 1);
        for (int i = 0; i <= curveSegments; i++)
        {
            float t = (float)i / curveSegments;
            float oneMinusT = 1f - t;
            Vec2 pt = convexA * (oneMinusT * oneMinusT)
                     + controlPt * (2f * oneMinusT * t)
                     + convexB * (t * t);
            convexPts.Add(pt);
        }

        // Resample concave side to match convex point count for the mesh renderer
        List<Vec2> concaveResampled = ResamplePolyline(concavePts, convexPts.Count);

        // Return in correct inner/outer order
        if (outerIsConvex)
            return (concaveResampled, convexPts);   // inner=concave, outer=convex
        else
            return (convexPts, concaveResampled);   // inner=convex, outer=concave
    }

    /// <summary>
    /// Checks if a segment endpoint (head or tail) is at any known junction.
    /// Returns the JunctionArm if found, null otherwise.
    /// </summary>
    public JunctionArm? FindArmAtJunction(BorderSegment segment, bool checkHead,
        List<JunctionInfo>? junctions, HashSet<long>? junctionKeys)
    {
        if (junctions == null || junctionKeys == null)
            return null;

        Vec2 pt = checkHead ? segment.Points[0] : segment.Points[segment.Points.Count - 1];
        if (!junctionKeys.Contains(HashPoint(pt)))
            return null;

        foreach (JunctionInfo junction in junctions)
        {
            foreach (JunctionArm arm in junction.Arms)
            {
                if (arm.Segment == segment && arm.IsHead == checkHead)
                    return arm;
            }
        }
        return null;
    }

    /// <summary>
    /// Checks if a segment endpoint (head or tail) is at any known junction.
    /// </summary>
    public bool IsEndpointAtJunction(BorderSegment segment, bool checkHead,
        HashSet<long> junctionKeys)
    {
        if (junctionKeys == null)
            return false;

        Vec2 pt = checkHead ? segment.Points[0] : segment.Points[segment.Points.Count - 1];
        return junctionKeys.Contains(HashPoint(pt));
    }

    /// <summary>
    /// Returns a set of hash keys for all junction positions, using the raw
    /// segment endpoint positions (not the averaged junction center). This ensures
    /// FindArmAtJunction can match segment endpoints that might hash differently
    /// from the averaged position due to hash cell boundaries.
    /// </summary>
    public HashSet<long> GetJunctionKeys(List<JunctionInfo> junctions)
    {
        HashSet<long> keys = [];
        foreach (JunctionInfo j in junctions)
        {
            foreach (JunctionArm arm in j.Arms)
            {
                Vec2 pt = arm.IsHead
                    ? arm.Segment.Points[0]
                    : arm.Segment.Points[arm.Segment.Points.Count - 1];
                keys.Add(HashPoint(pt));
            }
        }
        return keys;
    }
}

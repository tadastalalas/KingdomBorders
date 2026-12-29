using System;
using System.Collections.Generic;
using KingdomBorders.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace KingdomBorders.Behaviors;

// Smooths, offsets, trims and resamples border lines.
internal partial class BorderCalculator
{
    /// <summary>
    /// Chaikin's corner-cutting algorithm for smoothing polylines.
    /// Open polylines pin their first and last points.
    /// Double-buffered: allocates exactly 2 backing lists regardless of iteration count.
    /// </summary>
    public List<Vec2> SmoothChaikin(List<Vec2> points, int iterations)
    {
        if (points.Count < 3 || iterations <= 0)
            return new List<Vec2>(points);

        // Final size after N iterations of open-polyline Chaikin: roughly points.Count * 2^N
        int finalCap = points.Count << iterations;

        List<Vec2> bufA = new(finalCap);
        List<Vec2> bufB = new(finalCap);
        bufA.AddRange(points);

        for (int iter = 0; iter < iterations; iter++)
        {
            bool srcIsA = (iter & 1) == 0;
            List<Vec2> src = srcIsA ? bufA : bufB;
            List<Vec2> dst = srcIsA ? bufB : bufA;

            dst.Clear();
            dst.Add(src[0]);

            int last = src.Count - 1;
            for (int i = 0; i < last; i++)
            {
                Vec2 p0 = src[i];
                Vec2 p1 = src[i + 1];
                dst.Add(p0 * 0.75f + p1 * 0.25f);
                dst.Add(p0 * 0.25f + p1 * 0.75f);
            }

            dst.Add(src[last]);
        }

        // Result lives in bufB if iterations is odd, bufA if even
        return ((iterations & 1) == 1) ? bufB : bufA;
    }

    /// <summary>
    /// Chaikin's corner-cutting for closed loops. All corners are smoothed uniformly
    /// with no pinned endpoints, producing a continuous smooth ring.
    /// Double-buffered: allocates exactly 2 backing lists regardless of iteration count.
    /// </summary>
    public List<Vec2> SmoothChaikinClosed(List<Vec2> points, int iterations)
    {
        if (points.Count < 3 || iterations <= 0)
            return new List<Vec2>(points);

        int finalCap = points.Count << iterations;

        List<Vec2> bufA = new(finalCap);
        List<Vec2> bufB = new(finalCap);
        bufA.AddRange(points);

        for (int iter = 0; iter < iterations; iter++)
        {
            bool srcIsA = (iter & 1) == 0;
            List<Vec2> src = srcIsA ? bufA : bufB;
            List<Vec2> dst = srcIsA ? bufB : bufA;

            dst.Clear();
            int count = src.Count;
            for (int i = 0; i < count; i++)
            {
                Vec2 p0 = src[i];
                Vec2 p1 = src[(i + 1) % count];
                dst.Add(p0 * 0.75f + p1 * 0.25f);
                dst.Add(p0 * 0.25f + p1 * 0.75f);
            }
        }

        return ((iterations & 1) == 1) ? bufB : bufA;
    }

    /// <summary>
    /// Determines which kingdom is on the left vs right side of the polyline.
    /// </summary>
    public (Kingdom? left, Kingdom? right) DetermineKingdomSides(
        List<Vec2> linePoints, Kingdom? kingdomA, Kingdom? kingdomB)
    {
        if (linePoints.Count < 2)
            return (kingdomA, kingdomB);

        int midIndex = linePoints.Count / 2;
        Vec2 p0 = linePoints[Math.Max(0, midIndex - 1)];
        Vec2 p1 = linePoints[Math.Min(linePoints.Count - 1, midIndex + 1)];

        Vec2 dir = (p1 - p0).Normalized();
        Vec2 leftPerpendicular = new(-dir.y, dir.x);

        Vec2 midPoint = linePoints[midIndex];
        Vec2 samplePoint = midPoint + leftPerpendicular * Balance.SideSampleDistance;

        Kingdom? leftKingdom = GetKingdomAtPosition(samplePoint);

        if (leftKingdom == kingdomA)
            return (kingdomA, kingdomB);
        else if (leftKingdom == kingdomB)
            return (kingdomB, kingdomA);
        else
            return (kingdomA, kingdomB);
    }

    public static List<Vec2> OffsetPolyline(List<Vec2> points, float offset)
    {
        if (points.Count < 2)
            return new List<Vec2>(points);

        List<Vec2> result = new(points.Count);

        for (int i = 0; i < points.Count; i++)
        {
            Vec2 perpendicular;

            if (i == 0)
            {
                Vec2 dir = (points[1] - points[0]).Normalized();
                perpendicular = new Vec2(-dir.y, dir.x);
            }
            else if (i == points.Count - 1)
            {
                Vec2 dir = (points[i] - points[i - 1]).Normalized();
                perpendicular = new Vec2(-dir.y, dir.x);
            }
            else
            {
                Vec2 dir1 = (points[i] - points[i - 1]).Normalized();
                Vec2 dir2 = (points[i + 1] - points[i]).Normalized();
                Vec2 avgDir = (dir1 + dir2).Normalized();
                perpendicular = new Vec2(-avgDir.y, avgDir.x);
            }

            result.Add(points[i] + perpendicular * offset);
        }

        return result;
    }

    /// <summary>
    /// Offsets a closed-loop polyline. Wraps around at both ends so the first
    /// and last vertices get properly averaged perpendiculars.
    /// </summary>
    public static List<Vec2> OffsetPolylineClosed(List<Vec2> points, float offset)
    {
        if (points.Count < 3)
            return OffsetPolyline(points, offset);

        List<Vec2> result = new(points.Count);
        int count = points.Count;

        for (int i = 0; i < count; i++)
        {
            Vec2 prev = points[(i - 1 + count) % count];
            Vec2 curr = points[i];
            Vec2 next = points[(i + 1) % count];

            Vec2 dir1 = (curr - prev).Normalized();
            Vec2 dir2 = (next - curr).Normalized();
            Vec2 avgDir = (dir1 + dir2).Normalized();
            Vec2 perpendicular = new(-avgDir.y, avgDir.x);

            result.Add(curr + perpendicular * offset);
        }

        return result;
    }

    public static List<Vec2> TrimPolyline(List<Vec2> points, float trimDistance)
    {
        if (points.Count < 2 || trimDistance <= 0f)
            return new List<Vec2>(points);

        List<Vec2> result = new(points);

        // Trim from start
        float remaining = trimDistance;
        while (result.Count >= 2 && remaining > 0f)
        {
            Vec2 a = result[0];
            Vec2 b = result[1];
            float segLen = a.Distance(b);

            if (segLen <= remaining)
            {
                remaining -= segLen;
                result.RemoveAt(0);
            }
            else
            {
                Vec2 dir = (b - a).Normalized();
                result[0] = a + dir * remaining;
                remaining = 0f;
            }
        }

        // Trim from end
        remaining = trimDistance;
        while (result.Count >= 2 && remaining > 0f)
        {
            int last = result.Count - 1;
            Vec2 a = result[last];
            Vec2 b = result[last - 1];
            float segLen = a.Distance(b);

            if (segLen <= remaining)
            {
                remaining -= segLen;
                result.RemoveAt(last);
            }
            else
            {
                Vec2 dir = (b - a).Normalized();
                result[last] = a + dir * remaining;
                remaining = 0f;
            }
        }

        return result;
    }

    /// <summary>
    /// Trims a polyline by independent amounts at each end.
    /// </summary>
    public static List<Vec2> TrimPolylineEnds(List<Vec2> points, float headTrim, float tailTrim)
    {
        if (points.Count < 2)
            return new List<Vec2>(points);

        List<Vec2> result = new(points);

        // Trim from start
        if (headTrim > 0f)
        {
            float remaining = headTrim;
            while (result.Count >= 2 && remaining > 0f)
            {
                Vec2 a = result[0];
                Vec2 b = result[1];
                float segLen = a.Distance(b);

                if (segLen <= remaining)
                {
                    remaining -= segLen;
                    result.RemoveAt(0);
                }
                else
                {
                    Vec2 dir = (b - a).Normalized();
                    result[0] = a + dir * remaining;
                    remaining = 0f;
                }
            }
        }

        // Trim from end
        if (tailTrim > 0f)
        {
            float remaining = tailTrim;
            while (result.Count >= 2 && remaining > 0f)
            {
                int last = result.Count - 1;
                Vec2 a = result[last];
                Vec2 b = result[last - 1];
                float segLen = a.Distance(b);

                if (segLen <= remaining)
                {
                    remaining -= segLen;
                    result.RemoveAt(last);
                }
                else
                {
                    Vec2 dir = (b - a).Normalized();
                    result[last] = a + dir * remaining;
                    remaining = 0f;
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Attempts to find the intersection point of two lines defined by point+direction.
    /// Returns false if the lines are nearly parallel.
    /// The directions point AWAY from the junction (outward along the segment).
    /// We negate them so lines extend TOWARD each other for intersection.
    /// </summary>
    private static bool TryLineIntersection(Vec2 p1, Vec2 d1, Vec2 p2, Vec2 d2, out Vec2 intersection)
    {
        float dx1 = -d1.x, dy1 = -d1.y;
        float dx2 = -d2.x, dy2 = -d2.y;

        float denom = dx1 * dy2 - dy1 * dx2;

        if (Math.Abs(denom) < Balance.NearlyZero)
        {
            intersection = Vec2.Zero;
            return false;
        }

        float diffX = p2.x - p1.x;
        float diffY = p2.y - p1.y;
        float t = (diffX * dy2 - diffY * dx2) / denom;

        intersection = new Vec2(p1.x + dx1 * t, p1.y + dy1 * t);
        return true;
    }

    /// <summary>
    /// Resamples a polyline to have exactly targetCount evenly-spaced points.
    /// </summary>
    private static List<Vec2> ResamplePolyline(List<Vec2> points, int targetCount)
    {
        if (points.Count == 0 || targetCount <= 0)
            return [];

        if (targetCount == 1)
            return new List<Vec2> { points[points.Count / 2] };

        float totalLength = 0f;
        List<float> cumLengths = new(points.Count) { 0f };
        for (int i = 1; i < points.Count; i++)
        {
            totalLength += points[i].Distance(points[i - 1]);
            cumLengths.Add(totalLength);
        }

        if (totalLength < Balance.NearlyZero)
        {
            List<Vec2> result = new(targetCount);
            for (int i = 0; i < targetCount; i++)
                result.Add(points[0]);
            return result;
        }

        List<Vec2> resampled = new(targetCount);
        for (int i = 0; i < targetCount; i++)
        {
            float targetDist = (float)i / (targetCount - 1) * totalLength;

            int seg = 0;
            for (int j = 1; j < cumLengths.Count; j++)
            {
                if (cumLengths[j] >= targetDist)
                {
                    seg = j - 1;
                    break;
                }
                seg = j - 1;
            }

            float segLen = cumLengths[seg + 1] - cumLengths[seg];
            float t = segLen > Balance.NearlyZero ? (targetDist - cumLengths[seg]) / segLen : 0f;
            t = Math.Max(0f, Math.Min(1f, t));

            resampled.Add(points[seg] * (1f - t) + points[seg + 1] * t);
        }

        return resampled;
    }
}

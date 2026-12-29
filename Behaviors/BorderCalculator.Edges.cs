using System;
using System.Collections.Generic;
using KingdomBorders.Core;
using KingdomBorders.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace KingdomBorders.Behaviors;

// Finds the edges between cells of two kingdoms and chains them into border segments.
internal partial class BorderCalculator
{
    public List<BorderEdge> FindBorderEdges()
    {
        List<BorderEdge> edges = [];
        Dictionary<long, Kingdom>? blobs = _blobCellMap is { Count: > 0 } ? _blobCellMap : null;

        for (int x = 0; x < _gridResolution - 1; x++)
        {
            for (int y = 0; y < _gridResolution - 1; y++)
            {
                Kingdom? current = _territoryGrid[x, y];

                Kingdom? right = _territoryGrid[x + 1, y];
                if (current != right && (current != null || right != null))
                {
                    // Skip if either cell is a blob cell — the exclave pass owns
                    // this boundary and knows the true (pre-rewrite) neighbour.
                    bool skip = false;
                    if (blobs != null)
                    {
                        long curKey = ((long)x << 32) | (uint)y;
                        long rightKey = ((long)(x + 1) << 32) | (uint)y;
                        if (blobs.ContainsKey(curKey) || blobs.ContainsKey(rightKey))
                            skip = true;
                    }

                    if (!skip)
                    {
                        edges.Add(new BorderEdge
                        {
                            Start = GridToWorld(x + 1, y),
                            End = GridToWorld(x + 1, y + 1),
                            KingdomA = current,
                            KingdomB = right
                        });
                    }
                }

                Kingdom? top = _territoryGrid[x, y + 1];
                if (current != top && (current != null || top != null))
                {
                    bool skip = false;
                    if (blobs != null)
                    {
                        long curKey = ((long)x << 32) | (uint)y;
                        long topKey = ((long)x << 32) | (uint)(y + 1);
                        if (blobs.ContainsKey(curKey) || blobs.ContainsKey(topKey))
                            skip = true;
                    }

                    if (!skip)
                    {
                        edges.Add(new BorderEdge
                        {
                            Start = GridToWorld(x, y + 1),
                            End = GridToWorld(x + 1, y + 1),
                            KingdomA = current,
                            KingdomB = top
                        });
                    }
                }
            }
        }

        KbLog.Debug($"Found {edges.Count} border edges");
        return edges;
    }

    public List<BorderEdge> FindBorderEdgesForKingdoms(HashSet<Kingdom> kingdoms)
    {
        List<BorderEdge> edges = [];
        Dictionary<long, Kingdom>? blobs = _blobCellMap is { Count: > 0 } ? _blobCellMap : null;

        for (int x = 0; x < _gridResolution - 1; x++)
        {
            for (int y = 0; y < _gridResolution - 1; y++)
            {
                Kingdom? current = _territoryGrid[x, y];

                Kingdom? right = _territoryGrid[x + 1, y];
                if (current != right && (current != null || right != null))
                {
                    if ((current != null && kingdoms.Contains(current)) || (right != null && kingdoms.Contains(right)))
                    {
                        bool skip = false;
                        if (blobs != null)
                        {
                            long curKey = ((long)x << 32) | (uint)y;
                            long rightKey = ((long)(x + 1) << 32) | (uint)y;
                            if (blobs.ContainsKey(curKey) || blobs.ContainsKey(rightKey))
                                skip = true;
                        }

                        if (!skip)
                        {
                            edges.Add(new BorderEdge
                            {
                                Start = GridToWorld(x + 1, y),
                                End = GridToWorld(x + 1, y + 1),
                                KingdomA = current,
                                KingdomB = right
                            });
                        }
                    }
                }

                Kingdom? top = _territoryGrid[x, y + 1];
                if (current != top && (current != null || top != null))
                {
                    if ((current != null && kingdoms.Contains(current)) || (top != null && kingdoms.Contains(top)))
                    {
                        bool skip = false;
                        if (blobs != null)
                        {
                            long curKey = ((long)x << 32) | (uint)y;
                            long topKey = ((long)x << 32) | (uint)(y + 1);
                            if (blobs.ContainsKey(curKey) || blobs.ContainsKey(topKey))
                                skip = true;
                        }

                        if (!skip)
                        {
                            edges.Add(new BorderEdge
                            {
                                Start = GridToWorld(x, y + 1),
                                End = GridToWorld(x + 1, y + 1),
                                KingdomA = current,
                                KingdomB = top
                            });
                        }
                    }
                }
            }
        }

        KbLog.Debug($"Found {edges.Count} border edges for {kingdoms.Count} affected kingdoms");
        return edges;
    }

    /// <summary>
    /// Chains edges into segments using spatial hashing for fast endpoint lookup.
    /// After chaining, detects closed loops where head ≈ tail and marks them.
    /// Also tags exclave segments with their owning kingdom.
    /// </summary>
    public List<BorderSegment> ChainEdges(List<BorderEdge> edges)
    {
        Dictionary<long, List<BorderEdge>> pointToEdges = [];

        foreach (BorderEdge edge in edges)
        {
            long startKey = HashPoint(edge.Start);
            long endKey = HashPoint(edge.End);

            if (!pointToEdges.ContainsKey(startKey))
                pointToEdges[startKey] = [];
            pointToEdges[startKey].Add(edge);

            if (!pointToEdges.ContainsKey(endKey))
                pointToEdges[endKey] = [];
            pointToEdges[endKey].Add(edge);
        }

        List<BorderSegment> segments = [];
        HashSet<BorderEdge> used = [];
        int closedLoops = 0;

        foreach (BorderEdge seed in edges)
        {
            if (used.Contains(seed))
                continue;

            used.Add(seed);

            BorderSegment segment = new BorderSegment
            {
                KingdomA = seed.KingdomA,
                KingdomB = seed.KingdomB
            };
            segment.Points.Add(seed.Start);
            segment.Points.Add(seed.End);

            ExtendChain(segment, false, pointToEdges, used);
            ExtendChain(segment, true, pointToEdges, used);

            // Detect closed loops: head and tail are the same point
            if (segment.Points.Count >= 4 &&
                ApproxEqual(segment.Points[0], segment.Points[segment.Points.Count - 1]))
            {
                // Remove the duplicate closing point — smoothing will handle the wrap
                segment.Points.RemoveAt(segment.Points.Count - 1);
                segment.IsClosedLoop = true;
                closedLoops++;
            }

            segments.Add(segment);
        }

        // Tag exclave segments with the exclave kingdom
        if (_exclaveBlobs != null && _exclaveBlobs.Count > 0)
        {
            foreach (BorderSegment seg in segments)
            {
                foreach (ExclaveBlob blob in _exclaveBlobs)
                {
                    bool matchA = (seg.KingdomA == blob.OriginalKingdom && seg.KingdomB == blob.SurroundingKingdom);
                    bool matchB = (seg.KingdomA == blob.SurroundingKingdom && seg.KingdomB == blob.OriginalKingdom);

                    if ((matchA || matchB) && seg.IsClosedLoop)
                    {
                        seg.ExclaveKingdom = blob.OriginalKingdom;
                        break;
                    }
                }
            }
        }

        KbLog.Debug($"Chained into {segments.Count} segments ({closedLoops} closed loops)");
        return segments;
    }

    private void ExtendChain(BorderSegment segment, bool fromHead,
        Dictionary<long, List<BorderEdge>> pointToEdges, HashSet<BorderEdge> used)
    {
        bool extended = true;
        while (extended)
        {
            extended = false;
            Vec2 tip = fromHead ? segment.Points[0] : segment.Points[segment.Points.Count - 1];
            long tipKey = HashPoint(tip);

            if (!pointToEdges.TryGetValue(tipKey, out List<BorderEdge>? candidates))
                break;

            foreach (BorderEdge edge in candidates)
            {
                if (used.Contains(edge))
                    continue;
                if (!SameKingdomPair(edge, segment))
                    continue;

                if (ApproxEqual(edge.Start, tip))
                {
                    if (fromHead)
                        segment.Points.Insert(0, edge.End);
                    else
                        segment.Points.Add(edge.End);
                    used.Add(edge);
                    extended = true;
                    break;
                }
                else if (ApproxEqual(edge.End, tip))
                {
                    if (fromHead)
                        segment.Points.Insert(0, edge.Start);
                    else
                        segment.Points.Add(edge.Start);
                    used.Add(edge);
                    extended = true;
                    break;
                }
            }
        }
    }

    private long HashPoint(Vec2 p)
    {
        int qx = (int)Math.Round(p.x / Balance.SamePointCellSize);
        int qy = (int)Math.Round(p.y / Balance.SamePointCellSize);
        return ((long)qx << 32) | (uint)qy;
    }

    private bool ApproxEqual(Vec2 a, Vec2 b)
    {
        return a.Distance(b) < Balance.SamePointDistance;
    }

    private bool SameKingdomPair(BorderEdge edge, BorderSegment segment)
    {
        return (edge.KingdomA == segment.KingdomA && edge.KingdomB == segment.KingdomB) ||
                (edge.KingdomA == segment.KingdomB && edge.KingdomB == segment.KingdomA);
    }
}

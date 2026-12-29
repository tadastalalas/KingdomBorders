using System;
using System.Collections.Generic;
using KingdomBorders.Diagnostics;
using TaleWorlds.CampaignSystem;

namespace KingdomBorders.Behaviors;

// Land of a kingdom that is cut off from its main land.
internal partial class BorderCalculator
{
    // Exclave data: stored after DetectAndSeparateExclaves, used to generate extra border segments
    private List<ExclaveBlob>? _exclaveBlobs;

    // Maps every blob cell key → that blob's OriginalKingdom.
    // Lets the main edge pass skip blob-perimeter edges (they are owned by the
    // exclave pass, which knows the true neighbour kingdom) and lets the exclave
    // pass resolve a neighbour cell that happens to belong to another blob.
    private Dictionary<long, Kingdom>? _blobCellMap;

    // Reused across DetectAndSeparateExclaves calls to avoid a fresh 150x150 (22,500-element)
    // allocation on every single regen — that method runs unconditionally on every ownership change.
    private bool[,]? _exclaveVisitedBuffer;

    // ===== Exclave Detection & Separation =====

    /// <summary>
    /// Detects disconnected territory blobs (exclaves) for each kingdom.
    /// The largest blob is kept as the mainland. Smaller blobs are replaced
    /// in the grid with the surrounding kingdom, and their original boundaries
    /// are stored so they can be drawn as separate closed-loop borders.
    /// This prevents the border-flipping bug where a thin Voronoi corridor
    /// causes left/right kingdom assignment to invert along the entire border.
    /// </summary>
    private void DetectAndSeparateExclaves()
    {
        _exclaveBlobs = new List<ExclaveBlob>();

        // visited[x,y] tracks whether each cell has been flood-filled already.
        // Reused across calls (cleared, not reallocated) since this runs on every regen.
        if (_exclaveVisitedBuffer == null)
            _exclaveVisitedBuffer = new bool[_gridResolution, _gridResolution];
        else
            Array.Clear(_exclaveVisitedBuffer, 0, _exclaveVisitedBuffer.Length);

        bool[,] visited = _exclaveVisitedBuffer;

        // Collect all blobs via flood fill
        List<(Kingdom kingdom, List<(int x, int y)> cells)> allBlobs = [];

        for (int x = 0; x < _gridResolution; x++)
        {
            for (int y = 0; y < _gridResolution; y++)
            {
                if (visited[x, y])
                    continue;

                Kingdom? kingdom = _territoryGrid[x, y];
                if (kingdom == null)
                {
                    visited[x, y] = true;
                    continue;
                }

                // Flood fill this blob
                List<(int x, int y)> blob = FloodFill(x, y, kingdom, visited);
                allBlobs.Add((kingdom, blob));
            }
        }

        // Group blobs by kingdom and find exclaves (non-largest blobs)
        Dictionary<Kingdom, List<List<(int x, int y)>>> blobsByKingdom = [];
        foreach ((Kingdom kingdom, List<(int x, int y)> cells) in allBlobs)
        {
            if (!blobsByKingdom.ContainsKey(kingdom))
                blobsByKingdom[kingdom] = new List<List<(int x, int y)>>();
            blobsByKingdom[kingdom].Add(cells);
        }

        int totalExclaves = 0;
        int totalCellsReplaced = 0;

        foreach (KeyValuePair<Kingdom, List<List<(int x, int y)>>> kvp in blobsByKingdom)
        {
            Kingdom kingdom = kvp.Key;
            List<List<(int x, int y)>> blobs = kvp.Value;

            if (blobs.Count <= 1)
                continue; // Only one blob — no exclaves

            // Find the largest blob (mainland)
            int largestIndex = 0;
            int largestSize = blobs[0].Count;
            for (int i = 1; i < blobs.Count; i++)
            {
                if (blobs[i].Count > largestSize)
                {
                    largestSize = blobs[i].Count;
                    largestIndex = i;
                }
            }

            // Process each exclave (non-largest blob)
            for (int i = 0; i < blobs.Count; i++)
            {
                if (i == largestIndex)
                    continue;

                List<(int x, int y)> exclaveCells = blobs[i];

                // Find the surrounding kingdom: the most common non-null, non-self
                // kingdom in the cells adjacent to this blob's boundary
                Kingdom? surroundingKingdom = FindSurroundingKingdom(exclaveCells, kingdom);

                if (surroundingKingdom == null)
                    continue; // Edge case: blob at map edge surrounded by null

                _exclaveBlobs.Add(new ExclaveBlob(kingdom, surroundingKingdom, exclaveCells));

                // Replace exclave cells in the grid with the surrounding kingdom.
                // This eliminates the corridor so the main border stays clean.
                foreach ((int cx, int cy) in exclaveCells)
                {
                    _territoryGrid[cx, cy] = surroundingKingdom;
                }

                totalExclaves++;
                totalCellsReplaced += exclaveCells.Count;
            }
        }

        RebuildBlobCellMap();

        if (totalExclaves > 0)
        {
            KbLog.Debug($"Exclave fix: found {totalExclaves} exclaves, replaced {totalCellsReplaced} grid cells");
        }
    }

    /// <summary>
    /// Flood fills from a starting cell, collecting all connected cells belonging
    /// to the same kingdom. Uses a stack-based iterative approach (no recursion)
    /// to avoid stack overflows on large blobs.
    /// </summary>
    private List<(int x, int y)> FloodFill(int startX, int startY, Kingdom kingdom, bool[,] visited)
    {
        List<(int x, int y)> cells = [];
        Stack<(int x, int y)> stack = new();
        stack.Push((startX, startY));
        visited[startX, startY] = true;

        while (stack.Count > 0)
        {
            (int cx, int cy) = stack.Pop();
            cells.Add((cx, cy));

            // Check 4 neighbors (4-connectivity for grid cells)
            for (int d = 0; d < 4; d++)
            {
                int nx = cx + _dx4[d];
                int ny = cy + _dy4[d];

                if (nx < 0 || nx >= _gridResolution || ny < 0 || ny >= _gridResolution)
                    continue;
                if (visited[nx, ny])
                    continue;
                if (_territoryGrid[nx, ny] != kingdom)
                    continue;

                visited[nx, ny] = true;
                stack.Push((nx, ny));
            }
        }

        return cells;
    }

    // 4-directional neighbor offsets
    private static readonly int[] _dx4 = { 1, -1, 0, 0 };
    private static readonly int[] _dy4 = { 0, 0, 1, -1 };

    /// <summary>
    /// Finds the most common neighboring kingdom around an exclave blob,
    /// excluding null and the exclave's own kingdom.
    /// </summary>
    private Kingdom? FindSurroundingKingdom(List<(int x, int y)> cells, Kingdom selfKingdom)
    {
        // Use a HashSet for fast membership checks on the blob
        // No capacity argument: HashSet<T>(int) does not exist in netstandard2.0.
        HashSet<long> cellSet = [];
        foreach ((int x, int y) in cells)
        {
            cellSet.Add((long)x << 32 | (uint)y);
        }

        Dictionary<Kingdom, int> neighborCounts = [];

        foreach ((int cx, int cy) in cells)
        {
            for (int d = 0; d < 4; d++)
            {
                int nx = cx + _dx4[d];
                int ny = cy + _dy4[d];

                if (nx < 0 || nx >= _gridResolution || ny < 0 || ny >= _gridResolution)
                    continue;

                // Skip cells that are part of this blob
                if (cellSet.Contains((long)nx << 32 | (uint)ny))
                    continue;

                Kingdom? neighbor = _territoryGrid[nx, ny];
                if (neighbor == null || neighbor == selfKingdom)
                    continue;

                if (!neighborCounts.ContainsKey(neighbor))
                    neighborCounts[neighbor] = 0;
                neighborCounts[neighbor]++;
            }
        }

        // Return the kingdom with the most adjacent cells
        Kingdom? best = null;
        int bestCount = 0;
        foreach (KeyValuePair<Kingdom, int> kvp in neighborCounts)
        {
            if (kvp.Value > bestCount)
            {
                bestCount = kvp.Value;
                best = kvp.Key;
            }
        }

        return best;
    }

    /// <summary>
    /// Generates border edges for all exclaves. These edges represent the boundary
    /// between the exclave's original kingdom and whichever kingdom is actually on
    /// the other side of each cell — looked up from _blobCellMap (for cells of
    /// other blobs) or from the territory grid otherwise. Map-edge implicit edges
    /// fall back to the blob's stored SurroundingKingdom because there is no
    /// neighbour cell to consult.
    /// </summary>
    public List<BorderEdge> FindExclaveBorderEdges()
    {
        if (_exclaveBlobs == null || _exclaveBlobs.Count == 0)
            return [];

        List<BorderEdge> edges = [];

        foreach (ExclaveBlob blob in _exclaveBlobs)
        {
            HashSet<long> cellSet = []; // no capacity ctor in netstandard2.0
            foreach ((int x, int y) in blob.Cells)
                cellSet.Add(((long)x << 32) | (uint)y);

            foreach ((int cx, int cy) in blob.Cells)
            {
                long curKey = ((long)cx << 32) | (uint)cy;

                // Right neighbour
                if (cx + 1 < _gridResolution && !cellSet.Contains(((long)(cx + 1) << 32) | (uint)cy))
                {
                    long nKey = ((long)(cx + 1) << 32) | (uint)cy;
                    if (!IsNeighbourInOtherBlobAndOwnedByThem(curKey, nKey))
                    {
                        Kingdom? neighbour = ResolveTrueKingdom(cx + 1, cy);
                        if (neighbour != blob.OriginalKingdom)
                        {
                            edges.Add(new BorderEdge
                            {
                                Start = GridToWorld(cx + 1, cy),
                                End = GridToWorld(cx + 1, cy + 1),
                                KingdomA = blob.OriginalKingdom,
                                KingdomB = neighbour
                            });
                        }
                    }
                }

                // Left neighbour
                if (cx - 1 >= 0 && !cellSet.Contains(((long)(cx - 1) << 32) | (uint)cy))
                {
                    long nKey = ((long)(cx - 1) << 32) | (uint)cy;
                    if (!IsNeighbourInOtherBlobAndOwnedByThem(curKey, nKey))
                    {
                        Kingdom? neighbour = ResolveTrueKingdom(cx - 1, cy);
                        if (neighbour != blob.OriginalKingdom)
                        {
                            edges.Add(new BorderEdge
                            {
                                Start = GridToWorld(cx, cy),
                                End = GridToWorld(cx, cy + 1),
                                KingdomA = neighbour,
                                KingdomB = blob.OriginalKingdom
                            });
                        }
                    }
                }

                // Top neighbour
                if (cy + 1 < _gridResolution && !cellSet.Contains(((long)cx << 32) | (uint)(cy + 1)))
                {
                    long nKey = ((long)cx << 32) | (uint)(cy + 1);
                    if (!IsNeighbourInOtherBlobAndOwnedByThem(curKey, nKey))
                    {
                        Kingdom? neighbour = ResolveTrueKingdom(cx, cy + 1);
                        if (neighbour != blob.OriginalKingdom)
                        {
                            edges.Add(new BorderEdge
                            {
                                Start = GridToWorld(cx, cy + 1),
                                End = GridToWorld(cx + 1, cy + 1),
                                KingdomA = blob.OriginalKingdom,
                                KingdomB = neighbour
                            });
                        }
                    }
                }

                // Bottom neighbour
                if (cy - 1 >= 0 && !cellSet.Contains(((long)cx << 32) | (uint)(cy - 1)))
                {
                    long nKey = ((long)cx << 32) | (uint)(cy - 1);
                    if (!IsNeighbourInOtherBlobAndOwnedByThem(curKey, nKey))
                    {
                        Kingdom? neighbour = ResolveTrueKingdom(cx, cy - 1);
                        if (neighbour != blob.OriginalKingdom)
                        {
                            edges.Add(new BorderEdge
                            {
                                Start = GridToWorld(cx, cy),
                                End = GridToWorld(cx + 1, cy),
                                KingdomA = neighbour,
                                KingdomB = blob.OriginalKingdom
                            });
                        }
                    }
                }

                // Map-edge implicit edges — UNCHANGED, still use SurroundingKingdom fallback.
                if (cx == 0)
                {
                    edges.Add(new BorderEdge
                    {
                        Start = GridToWorld(cx, cy),
                        End = GridToWorld(cx, cy + 1),
                        KingdomA = blob.SurroundingKingdom,
                        KingdomB = blob.OriginalKingdom
                    });
                }
                if (cx == _gridResolution - 1)
                {
                    edges.Add(new BorderEdge
                    {
                        Start = GridToWorld(cx + 1, cy),
                        End = GridToWorld(cx + 1, cy + 1),
                        KingdomA = blob.OriginalKingdom,
                        KingdomB = blob.SurroundingKingdom
                    });
                }
                if (cy == 0)
                {
                    edges.Add(new BorderEdge
                    {
                        Start = GridToWorld(cx, cy),
                        End = GridToWorld(cx + 1, cy),
                        KingdomA = blob.SurroundingKingdom,
                        KingdomB = blob.OriginalKingdom
                    });
                }
                if (cy == _gridResolution - 1)
                {
                    edges.Add(new BorderEdge
                    {
                        Start = GridToWorld(cx, cy + 1),
                        End = GridToWorld(cx + 1, cy + 1),
                        KingdomA = blob.OriginalKingdom,
                        KingdomB = blob.SurroundingKingdom
                    });
                }
            }
        }

        if (edges.Count > 0)
            KbLog.Debug($"Exclave border edges: {edges.Count}");

        return edges;
    }

    /// <summary>
    /// Returns the true (pre-rewrite) kingdom of a grid cell. If the cell belongs
    /// to another exclave blob, returns that blob's OriginalKingdom; otherwise
    /// returns the current grid value (which was never rewritten for non-blob cells).
    /// </summary>
    private Kingdom? ResolveTrueKingdom(int x, int y)
    {
        if (_blobCellMap != null)
        {
            long key = ((long)x << 32) | (uint)y;
            if (_blobCellMap.TryGetValue(key, out Kingdom? k))
                return k;
        }
        return _territoryGrid[x, y];
    }

    /// <summary>
    /// Returns true when the neighbour cell belongs to another blob AND that other
    /// blob is the canonical "owner" of the shared edge — meaning the current blob
    /// should NOT emit it (the other blob will). Canonical owner is whichever cell
    /// has the lower key, so each shared edge is emitted exactly once.
    /// </summary>
    private bool IsNeighbourInOtherBlobAndOwnedByThem(long currentCellKey, long neighbourCellKey)
    {
        if (_blobCellMap == null)
            return false;
        if (!_blobCellMap.ContainsKey(neighbourCellKey))
            return false; // Neighbour is regular grid territory — always emit from this side.

        // Both cells are in (different) blobs. Lower key wins.
        return neighbourCellKey < currentCellKey;
    }

    /// <summary>
    /// Generates exclave border edges only for the specified kingdoms.
    /// </summary>
    public List<BorderEdge> FindExclaveBorderEdgesForKingdoms(HashSet<Kingdom> kingdoms)
    {
        if (_exclaveBlobs == null || _exclaveBlobs.Count == 0)
            return [];

        // Filter to blobs that involve any of the affected kingdoms
        List<ExclaveBlob> relevantBlobs = [];
        foreach (ExclaveBlob blob in _exclaveBlobs)
        {
            if (kingdoms.Contains(blob.OriginalKingdom) || kingdoms.Contains(blob.SurroundingKingdom))
                relevantBlobs.Add(blob);
        }

        if (relevantBlobs.Count == 0)
            return [];

        // Temporarily store and swap blobs so we can reuse FindExclaveBorderEdges logic
        List<ExclaveBlob> saved = _exclaveBlobs;
        _exclaveBlobs = relevantBlobs;
        List<BorderEdge> edges = FindExclaveBorderEdges();
        _exclaveBlobs = saved;

        return edges;
    }

    /// <summary>
    /// Returns the set of exclave kingdom owners, so the behavior layer
    /// knows which kingdoms are involved in exclave segments.
    /// </summary>
    public HashSet<Kingdom> GetExclaveKingdoms()
    {
        HashSet<Kingdom> kingdoms = [];
        if (_exclaveBlobs != null)
        {
            foreach (ExclaveBlob blob in _exclaveBlobs)
            {
                kingdoms.Add(blob.OriginalKingdom);
            }
        }
        return kingdoms;
    }

    /// <summary>
    /// Restores all previously-detected exclave cells back to their original kingdom
    /// in the territory grid. This must be called before any grid rebuild so that
    /// DetectAndSeparateExclaves can re-discover exclaves from clean data.
    /// </summary>
    private void RestoreExclaveCells()
    {
        if (_exclaveBlobs == null || _exclaveBlobs.Count == 0)
            return;

        int restored = 0;
        foreach (ExclaveBlob blob in _exclaveBlobs)
        {
            foreach ((int cx, int cy) in blob.Cells)
            {
                _territoryGrid[cx, cy] = blob.OriginalKingdom;
            }
            restored += blob.Cells.Count;
        }

        if (restored > 0)
            KbLog.Debug($"Restored {restored} exclave cells before rebuild");
    }

    /// <summary>
    /// Builds a lookup from every blob cell key to that blob's OriginalKingdom.
    /// Must be called whenever _exclaveBlobs changes.
    /// </summary>
    private void RebuildBlobCellMap()
    {
        if (_exclaveBlobs == null || _exclaveBlobs.Count == 0)
        {
            _blobCellMap = null;
            return;
        }

        int total = 0;
        for (int b = 0; b < _exclaveBlobs.Count; b++)
            total += _exclaveBlobs[b].Cells.Count;

        Dictionary<long, Kingdom> map = new(total);
        foreach (ExclaveBlob blob in _exclaveBlobs)
        {
            foreach ((int x, int y) in blob.Cells)
            {
                long key = ((long)x << 32) | (uint)y;
                map[key] = blob.OriginalKingdom;
            }
        }
        _blobCellMap = map;
    }
}

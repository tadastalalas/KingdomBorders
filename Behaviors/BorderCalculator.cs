using System;
using System.Collections.Generic;
using KingdomBorders.Core;
using KingdomBorders.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace KingdomBorders.Behaviors;

// Turns the towns, castles and villages of the map into a grid of cells, one owner kingdom per cell.
internal partial class BorderCalculator
{
    private const uint NoKingdomColor = 0x80808080;
    internal const uint OpaqueAlpha = 0xFF000000;

    private readonly int _gridResolution;
    private Vec2 _mapMin;
    private Vec2 _mapMax;

    // Set by BeginBuildTerritoryGrid, which every build calls first.
    private Kingdom?[,] _territoryGrid = null!;

    // Pre-cached settlement data for fast grid building
    private SettlementEntry[] _settlementCache = null!;

    // Spatial lookup grid for settlements — limits comparisons per cell
    private List<int>[,] _spatialBuckets = null!;
    private float _bucketCellW;
    private float _bucketCellH;

    // Incremental grid building state
    private int _gridBuildRow;
    private bool _gridBuildComplete;

    public BorderCalculator(int resolution)
    {
        _gridResolution = resolution;
    }

    public void CalculateMapBounds()
    {
        List<Settlement> allSettlements = CollectFiefsAndVillages();

        float minX = float.MaxValue, maxX = float.MinValue;
        float minY = float.MaxValue, maxY = float.MinValue;

        foreach (Settlement? s in allSettlements)
        {
            Vec2 pos = s.Position.ToVec2();
            if (pos.x < minX) minX = pos.x;
            if (pos.x > maxX) maxX = pos.x;
            if (pos.y < minY) minY = pos.y;
            if (pos.y > maxY) maxY = pos.y;
        }

        _mapMin = new Vec2(minX - Balance.MapPadding, minY - Balance.MapPadding);
        _mapMax = new Vec2(maxX + Balance.MapPadding, maxY + Balance.MapPadding);

        KbLog.Debug($"Map bounds: ({_mapMin.x:F2}, {_mapMin.y:F2}) to ({_mapMax.x:F2}, {_mapMax.y:F2})");
    }

    private static List<Settlement> CollectFiefsAndVillages()
    {
        List<Settlement> found = [];
        MBReadOnlyList<Settlement> all = Settlement.All;
        for (int i = 0; i < all.Count; i++)
        {
            Settlement settlement = all[i];
            if (settlement.IsTown || settlement.IsCastle || settlement.IsVillage) found.Add(settlement);
        }

        return found;
    }

    private void BuildSettlementCache()
    {
        List<Settlement> fiefs = CollectFiefsAndVillages();

        if (_settlementCache == null || _settlementCache.Length != fiefs.Count)
            _settlementCache = new SettlementEntry[fiefs.Count];

        for (int i = 0; i < fiefs.Count; i++)
        {
            Settlement s = fiefs[i];
            Vec2 pos = s.Position.ToVec2();
            Kingdom? kingdom;
            if (s.IsVillage)
                kingdom = s.Village.Bound?.OwnerClan?.Kingdom;
            else
                kingdom = s.OwnerClan?.Kingdom;

            _settlementCache[i] = new SettlementEntry
            {
                X = pos.x,
                Y = pos.y,
                Kingdom = kingdom,
                Settlement = s
            };
        }

        // Build spatial buckets
        float mapW = _mapMax.x - _mapMin.x;
        float mapH = _mapMax.y - _mapMin.y;
        _bucketCellW = mapW / Balance.SpatialBuckets;
        _bucketCellH = mapH / Balance.SpatialBuckets;

        if (_spatialBuckets == null)
        {
            _spatialBuckets = new List<int>[Balance.SpatialBuckets, Balance.SpatialBuckets];
            for (int bx = 0; bx < Balance.SpatialBuckets; bx++)
                for (int by = 0; by < Balance.SpatialBuckets; by++)
                    _spatialBuckets[bx, by] = new List<int>();
        }
        else
        {
            for (int bx = 0; bx < Balance.SpatialBuckets; bx++)
                for (int by = 0; by < Balance.SpatialBuckets; by++)
                    _spatialBuckets[bx, by].Clear();
        }

        // Insert each settlement into its bucket and all neighboring buckets
        // so that edge cells can still find the nearest settlement across bucket boundaries
        for (int i = 0; i < _settlementCache.Length; i++)
        {
            int bx = (int)((_settlementCache[i].X - _mapMin.x) / _bucketCellW);
            int by = (int)((_settlementCache[i].Y - _mapMin.y) / _bucketCellH);
            bx = Math.Max(0, Math.Min(Balance.SpatialBuckets - 1, bx));
            by = Math.Max(0, Math.Min(Balance.SpatialBuckets - 1, by));

            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    int nx = bx + dx;
                    int ny = by + dy;
                    if (nx >= 0 && nx < Balance.SpatialBuckets && ny >= 0 && ny < Balance.SpatialBuckets)
                        _spatialBuckets[nx, ny].Add(i);
                }
            }
        }

        KbLog.Debug($"Settlement cache: {_settlementCache.Length} entries, {Balance.SpatialBuckets}x{Balance.SpatialBuckets} spatial grid");
    }

    /// <summary>
    /// Updates only the Kingdom field of the given settlements' existing cache entries, in
    /// place, without rebuilding the array or spatial buckets. Positions never change and
    /// bucket membership depends only on position, so a full BuildSettlementCache() call
    /// (LINQ scan over every settlement in the campaign + full bucket rebuild) is unnecessary
    /// when ownership is the only thing that changed. Falls back to a full rebuild if the
    /// cache/buckets don't exist yet, or a settlement can't be found (e.g. it didn't exist
    /// when the cache was last built — such as one created at runtime by another mod).
    /// </summary>
    private void PatchSettlementCacheForSettlements(HashSet<Settlement> changedSettlements)
    {
        if (_settlementCache == null || _spatialBuckets == null)
        {
            BuildSettlementCache();
            return;
        }

        foreach (Settlement changed in changedSettlements)
        {
            bool found = false;
            for (int i = 0; i < _settlementCache.Length; i++)
            {
                if (_settlementCache[i].Settlement != changed)
                    continue;

                Kingdom? kingdom = changed.IsVillage
                    ? changed.Village.Bound?.OwnerClan?.Kingdom
                    : changed.OwnerClan?.Kingdom;

                _settlementCache[i].Kingdom = kingdom;
                found = true;
                break;
            }

            if (!found)
            {
                BuildSettlementCache();
                return;
            }
        }
    }

    /// <summary>
    /// Finds the nearest settlement kingdom for a world position using spatial buckets
    /// and squared distances (no sqrt).
    /// </summary>
    private Kingdom? FindNearestKingdom(float worldX, float worldY)
    {
        int bx = (int)((worldX - _mapMin.x) / _bucketCellW);
        int by = (int)((worldY - _mapMin.y) / _bucketCellH);
        bx = Math.Max(0, Math.Min(Balance.SpatialBuckets - 1, bx));
        by = Math.Max(0, Math.Min(Balance.SpatialBuckets - 1, by));

        List<int> candidates = _spatialBuckets[bx, by];
        float bestDistSq = float.MaxValue;
        Kingdom? bestKingdom = null;

        for (int i = 0; i < candidates.Count; i++)
        {
            ref SettlementEntry entry = ref _settlementCache[candidates[i]];
            float dx = worldX - entry.X;
            float dy = worldY - entry.Y;
            float distSq = dx * dx + dy * dy;

            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bestKingdom = entry.Kingdom;
            }
        }

        // Fallback: if bucket was empty (shouldn't happen with 3x3 spread), brute force
        if (bestKingdom == null && _settlementCache.Length > 0)
        {
            for (int i = 0; i < _settlementCache.Length; i++)
            {
                ref SettlementEntry entry = ref _settlementCache[i];
                float dx = worldX - entry.X;
                float dy = worldY - entry.Y;
                float distSq = dx * dx + dy * dy;

                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    bestKingdom = entry.Kingdom;
                }
            }
        }

        return bestKingdom;
    }

    /// <summary>
    /// Prepares for incremental grid building. Call BuildTerritoryGridIncremental() each tick.
    /// </summary>
    public void BeginBuildTerritoryGrid()
    {
        _territoryGrid = new Kingdom?[_gridResolution, _gridResolution];
        _exclaveBlobs = null;
        BuildSettlementCache();
        _gridBuildRow = 0;
        _gridBuildComplete = false;
    }

    /// <summary>
    /// Builds a limited number of grid rows per call. Returns true when complete.
    /// </summary>
    public bool BuildTerritoryGridIncremental(int rowsPerTick)
    {
        if (_gridBuildComplete)
            return true;

        int endRow = Math.Min(_gridBuildRow + rowsPerTick, _gridResolution);
        float mapW = _mapMax.x - _mapMin.x;
        float mapH = _mapMax.y - _mapMin.y;
        float invResX = 1f / (_gridResolution - 1);
        float invResY = 1f / (_gridResolution - 1);

        for (int x = _gridBuildRow; x < endRow; x++)
        {
            float worldX = _mapMin.x + (x * invResX) * mapW;

            for (int y = 0; y < _gridResolution; y++)
            {
                float worldY = _mapMin.y + (y * invResY) * mapH;
                _territoryGrid[x, y] = FindNearestKingdom(worldX, worldY);
            }
        }

        _gridBuildRow = endRow;

        if (_gridBuildRow >= _gridResolution)
        {
            _gridBuildComplete = true;
            // _spatialBuckets intentionally kept alive — reused by PatchSettlementCacheForSettlements
            // on the next partial regen instead of being rebuilt from scratch every time.
            KbLog.Debug("Territory grid build complete");

            // Detect and fix exclaves immediately after grid is complete
            DetectAndSeparateExclaves();

            return true;
        }

        return false;
    }

    public bool RebuildTerritoryGridForKingdoms(HashSet<Kingdom>? affectedKingdoms)
    {
        if (_territoryGrid == null || affectedKingdoms == null || affectedKingdoms.Count == 0)
            return false;

        // Restore exclave-overwritten cells so the fresh DetectAndSeparateExclaves
        // pass at the end can re-discover all exclaves from clean grid data.
        RestoreExclaveCells();

        // "Before" footprint: cells still assigned to an affected kingdom, read before the
        // rebuild loop below overwrites anything.
        float minX = float.MaxValue, maxX = float.MinValue;
        float minY = float.MaxValue, maxY = float.MinValue;
        bool anyFootprint = false;

        for (int x = 0; x < _gridResolution; x++)
        {
            for (int y = 0; y < _gridResolution; y++)
            {
                Kingdom? owner = _territoryGrid[x, y];
                if (owner == null || !affectedKingdoms.Contains(owner))
                    continue;

                Vec2 world = GridToWorld(x, y);
                if (world.x < minX) minX = world.x;
                if (world.x > maxX) maxX = world.x;
                if (world.y < minY) minY = world.y;
                if (world.y > maxY) maxY = world.y;
                anyFootprint = true;
            }
        }

        // Rebuild cache to pick up new ownership
        BuildSettlementCache();
        // _spatialBuckets intentionally kept alive for reuse by the next partial regen.

        // "After" footprint: settlements the affected kingdoms currently own.
        for (int i = 0; i < _settlementCache.Length; i++)
        {
            ref SettlementEntry entry = ref _settlementCache[i];
            if (entry.Kingdom == null || !affectedKingdoms.Contains(entry.Kingdom))
                continue;

            if (entry.X < minX) minX = entry.X;
            if (entry.X > maxX) maxX = entry.X;
            if (entry.Y < minY) minY = entry.Y;
            if (entry.Y > maxY) maxY = entry.Y;
            anyFootprint = true;
        }

        if (!anyFootprint)
            return false; // Affected kingdoms have no old or new territory anywhere.

        // No per-settlement neighbor distance available here (unlike RebuildTerritoryGridAroundSettlements) — a generous flat margin instead.
        minX -= Balance.KingdomRebuildMargin;
        minY -= Balance.KingdomRebuildMargin;
        maxX += Balance.KingdomRebuildMargin;
        maxY += Balance.KingdomRebuildMargin;

        float mapW = _mapMax.x - _mapMin.x;
        float mapH = _mapMax.y - _mapMin.y;
        int gridMinX = Math.Max(0, (int)(((minX - _mapMin.x) / mapW) * (_gridResolution - 1)));
        int gridMaxX = Math.Min(_gridResolution - 1, (int)(((maxX - _mapMin.x) / mapW) * (_gridResolution - 1)));
        int gridMinY = Math.Max(0, (int)(((minY - _mapMin.y) / mapH) * (_gridResolution - 1)));
        int gridMaxY = Math.Min(_gridResolution - 1, (int)(((maxY - _mapMin.y) / mapH) * (_gridResolution - 1)));

        bool anyChanged = false;
        float invResX = 1f / (_gridResolution - 1);
        float invResY = 1f / (_gridResolution - 1);

        for (int x = gridMinX; x <= gridMaxX; x++)
        {
            float worldX = _mapMin.x + (x * invResX) * mapW;

            for (int y = gridMinY; y <= gridMaxY; y++)
            {
                float worldY = _mapMin.y + (y * invResY) * mapH;
                Kingdom? newKingdom = FindNearestKingdom(worldX, worldY);

                if (_territoryGrid[x, y] != newKingdom)
                {
                    _territoryGrid[x, y] = newKingdom;
                    anyChanged = true;
                }
            }
        }

        // Re-detect exclaves after partial rebuild
        DetectAndSeparateExclaves();

        return anyChanged;
    }

    /// <summary>
    /// Rebuilds only the grid cells within a region around the changed settlements.
    /// Finds the max distance to the nearest neighboring settlement to determine
    /// how far the ownership change could ripple, then only re-evaluates that area.
    /// </summary>
    public bool RebuildTerritoryGridAroundSettlements(HashSet<Settlement>? changedSettlements)
    {
        if (_territoryGrid == null || changedSettlements == null || changedSettlements.Count == 0)
            return false;

        // Restore exclave-overwritten cells so the fresh DetectAndSeparateExclaves
        // pass at the end can re-discover all exclaves from clean grid data.
        RestoreExclaveCells();

        // Patch only the changed settlements' Kingdom field in place — positions never
        // change, so a full BuildSettlementCache() rebuild is unnecessary for an
        // ownership-only change.
        PatchSettlementCacheForSettlements(changedSettlements);

        // Compute bounding box of changed settlements
        float minX = float.MaxValue, maxX = float.MinValue;
        float minY = float.MaxValue, maxY = float.MinValue;

        foreach (Settlement s in changedSettlements)
        {
            Vec2 pos = s.Position.ToVec2();
            if (pos.x < minX) minX = pos.x;
            if (pos.x > maxX) maxX = pos.x;
            if (pos.y < minY) minY = pos.y;
            if (pos.y > maxY) maxY = pos.y;
        }

        // Expand the changed-settlement AABB by an upper bound on the Voronoi cell radius.
        // Using only the *nearest* neighbor distance undershoots in sparse map regions
        // (e.g. desert / steppe edges), where a settlement's Voronoi cell extends much
        // farther than its closest neighbor. We instead take the K-nearest neighbors
        // and use the MAX of those distances — this conservatively bounds the cell radius
        // in practice without computing the full Voronoi adjacency.
        const int K = Balance.NeighboursForCellRadius;
        float[] kBestSq = new float[K];

        float maxNeighborDist = 0f;
        foreach (Settlement s in changedSettlements)
        {
            Vec2 pos = s.Position.ToVec2();
            for (int k = 0; k < K; k++)
                kBestSq[k] = float.MaxValue;

            for (int i = 0; i < _settlementCache.Length; i++)
            {
                ref SettlementEntry entry = ref _settlementCache[i];
                float dx = pos.x - entry.X;
                float dy = pos.y - entry.Y;
                float distSq = dx * dx + dy * dy;

                // Skip self
                if (distSq < Balance.SameSettlementDistanceSquared)
                    continue;

                // Insertion into a small ascending top-K array
                if (distSq < kBestSq[K - 1])
                {
                    int k = K - 1;
                    while (k > 0 && kBestSq[k - 1] > distSq)
                    {
                        kBestSq[k] = kBestSq[k - 1];
                        k--;
                    }
                    kBestSq[k] = distSq;
                }
            }

            // The K-th nearest distance is a safe overestimate of the Voronoi cell radius
            // for typical settlement layouts. If fewer than K other settlements exist
            // (tiny scenarios), the slot stays MaxValue and we just fall back to whatever
            // smaller K we actually populated.
            float worstSq = kBestSq[K - 1];
            if (worstSq >= float.MaxValue)
            {
                // Walk back to the largest populated entry
                for (int k = K - 2; k >= 0; k--)
                {
                    if (kBestSq[k] < float.MaxValue)
                    {
                        worstSq = kBestSq[k];
                        break;
                    }
                }
            }

            if (worstSq < float.MaxValue)
            {
                float dist = (float)Math.Sqrt(worstSq);
                if (dist > maxNeighborDist)
                    maxNeighborDist = dist;
            }
        }

        // Expand bounding box by neighbor distance + margin
        float expand = maxNeighborDist + Balance.SettlementRebuildMargin;
        minX -= expand;
        maxX += expand;
        minY -= expand;
        maxY += expand;

        // Convert to grid coordinates
        float mapW = _mapMax.x - _mapMin.x;
        float mapH = _mapMax.y - _mapMin.y;
        int gridMinX = (int)(((minX - _mapMin.x) / mapW) * (_gridResolution - 1));
        int gridMaxX = (int)(((maxX - _mapMin.x) / mapW) * (_gridResolution - 1));
        int gridMinY = (int)(((minY - _mapMin.y) / mapH) * (_gridResolution - 1));
        int gridMaxY = (int)(((maxY - _mapMin.y) / mapH) * (_gridResolution - 1));

        // Clamp to grid bounds
        gridMinX = Math.Max(0, gridMinX);
        gridMaxX = Math.Min(_gridResolution - 1, gridMaxX);
        gridMinY = Math.Max(0, gridMinY);
        gridMaxY = Math.Min(_gridResolution - 1, gridMaxY);

        int cellsUpdated = 0;
        bool anyChanged = false;
        float invResX = 1f / (_gridResolution - 1);
        float invResY = 1f / (_gridResolution - 1);

        for (int x = gridMinX; x <= gridMaxX; x++)
        {
            float worldX = _mapMin.x + (x * invResX) * mapW;

            for (int y = gridMinY; y <= gridMaxY; y++)
            {
                float worldY = _mapMin.y + (y * invResY) * mapH;
                Kingdom? newKingdom = FindNearestKingdom(worldX, worldY);

                if (_territoryGrid[x, y] != newKingdom)
                {
                    _territoryGrid[x, y] = newKingdom;
                    anyChanged = true;
                }
                cellsUpdated++;
            }
        }

        // _spatialBuckets intentionally kept alive for reuse by the next partial regen.

        int totalCells = _gridResolution * _gridResolution;
        KbLog.Debug($"Partial grid rebuild: {cellsUpdated}/{totalCells} cells ({100f * cellsUpdated / totalCells:F1}%), " +
                   $"AABB=({minX:F1},{minY:F1})-({maxX:F1},{maxY:F1})");

        // Re-detect exclaves after partial rebuild
        DetectAndSeparateExclaves();

        return anyChanged;
    }

    public Vec2 MapMin => _mapMin;

    public Vec2 MapMax => _mapMax;

    public int GridResolution => _gridResolution;

    public Kingdom? GetKingdomAtPosition(Vec2 position)
    {
        int x = (int)(((position.x - _mapMin.x) / (_mapMax.x - _mapMin.x)) * (_gridResolution - 1));
        int y = (int)(((position.y - _mapMin.y) / (_mapMax.y - _mapMin.y)) * (_gridResolution - 1));

        x = Math.Max(0, Math.Min(_gridResolution - 1, x));
        y = Math.Max(0, Math.Min(_gridResolution - 1, y));

        // Honour the blob map: cells inside a detected exclave were rewritten to the
        // surrounding kingdom in the grid, but their TRUE kingdom (for side-of-border
        // determination, junction matching, colour selection) is the blob's
        // OriginalKingdom. Without this, DetermineKingdomSides samples that land
        // inside an exclave produce the wrong side assignment and junctions fail
        // to match by kingdom.
        return ResolveTrueKingdom(x, y);
    }

    public static uint GetKingdomColor(Kingdom? kingdom)
    {
        if (kingdom == null)
            return NoKingdomColor;

        uint color = kingdom.PrimaryBannerColor;
        return color | OpaqueAlpha;
    }

    internal Vec2 GridToWorld(int x, int y)
    {
        float worldX = _mapMin.x + (x / (float)(_gridResolution - 1)) * (_mapMax.x - _mapMin.x);
        float worldY = _mapMin.y + (y / (float)(_gridResolution - 1)) * (_mapMax.y - _mapMin.y);
        return new Vec2(worldX, worldY);
    }

    internal Kingdom? GetCellKingdom(int x, int y) => _territoryGrid != null ? ResolveTrueKingdom(x, y) : null;

    internal Vec2 CellSize => new Vec2((_mapMax.x - _mapMin.x) / (_gridResolution - 1), (_mapMax.y - _mapMin.y) / (_gridResolution - 1));
}

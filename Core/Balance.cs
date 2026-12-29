namespace KingdomBorders.Core;

// Every fixed number of the borders, the territory tint and the labels. What players may change is in ModConfiguration.
internal static class Balance
{
    #region Work per frame while the borders are rebuilt
    internal const int GridRowsPerTick = 25;
    internal const int SegmentsPerTick = 15;
    internal const int MaxRemovalsPerTick = 40;

    // About 3 µs per vertex → 1.2 ms per frame.
    internal const int MaxSampleVerticesPerTick = 400;

    // About 15 µs per quad in meshes of 64 quads → 3 ms per frame.
    internal const int MaxQuadsPerTick = 192;

    // The cost of Mesh.AddTriangle grows with the square of the triangles in the mesh (231 quads = 12 ms, 1042 quads = 250 ms).
    // Small meshes keep the total linear.
    internal const int MaxQuadsPerMesh = 64;
    internal const int TintRowsPerTick = 4;

    // One row of cells per mesh: about 6 ms per mesh at grid resolution 150.
    internal const int TintRowsPerChunk = 1;
    internal const double SlowChunkLogMs = 5.0;
    #endregion

    #region Territory grid (distances in map units)
    internal const float MapPadding = 30f;
    internal const int SpatialBuckets = 20;
    internal const float KingdomRebuildMargin = 40f;
    internal const float SettlementRebuildMargin = 10f;
    internal const int NeighboursForCellRadius = 6;
    internal const float SameSettlementDistanceSquared = 0.1f;
    #endregion

    #region Border lines
    internal const float SamePointCellSize = 0.05f;
    internal const float SamePointDistance = 0.1f;
    internal const float SideSampleDistance = 5f;
    internal const float MaxMiterInStripWidths = 3f;
    internal const int MinJoinCurve = 3;
    internal const int JoinCurvePointsPerSmoothing = 3;
    internal const int MinJoinCurvePoints = 2;
    internal const float NearlyZero = 1e-6f;

    // Points are compared in 1/100 of a map unit to find strips that did not change.
    internal const float PointPrecision = 100f;
    internal const float SettingChangeStep = 0.001f;
    #endregion

    #region Look of the borders
    internal const float MaxBorderAlpha = 0.7f;
    internal const float DimmedAlphaFactor = 0.55f;
    internal const float SmallestAlphaStep = 0.002f;

    // War and glow pulse: opacity 0.3 to 1.0, once in about 1.6 seconds.
    internal const float PulseMiddle = 0.65f;
    internal const float PulseSwing = 0.35f;
    internal const float PulseSpeed = 4f;

    internal const float PlayerStripWidening = 1.6f;
    internal const float PlayerLightening = 0.25f;
    internal const float GlowWidening = 1.8f;
    internal const float GlowLightening = 0.6f;
    internal const float GlowDays = 1f;

    // In border widths. Dashed: 3 on, 2 off. Dotted: 1 on, 1 off.
    internal const float DashLength = 3f;
    internal const float DashPeriod = 5f;
    internal const float DotLength = 1f;
    internal const float DotPeriod = 2f;
    #endregion

    #region Kingdom labels
    internal const int LabelLayerOrder = 100;
    internal const float LabelFadeSeconds = 0.4f;
    internal const float LabelHiddenAlpha = 0.01f;
    internal const float LabelGroundOffset = 1f;
    #endregion
}

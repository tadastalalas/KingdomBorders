namespace KingdomBorders.Behaviors;

internal enum BuildPhase
{
    Idle,
    BuildingGrid,
    FindingEdges,
    ClearingEntities,
    ProcessingSegments,
    FlushingMeshes,
    BuildingTint
}

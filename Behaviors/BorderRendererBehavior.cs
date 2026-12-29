using System;
using System.Collections.Generic;
using System.Diagnostics;
using KingdomBorders.Core;
using KingdomBorders.Diagnostics;
using KingdomBorders.UI;
using SandBox;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace KingdomBorders.Behaviors;

// KB-FEATURE: kingdom borders, territory tint and kingdom names on the campaign map | gate: view mode (hotkey)
public partial class BorderRendererBehavior : CampaignBehaviorBase
{
    private const int AllViews = 4;
    private const int ViewsWithoutTint = 2;

    private bool _isInitialized;

    // Set by every full build before its first phase.
    private BorderCalculator _calculator = null!;

    // Deferred build: set by BeginBuildBorders(), consumed by ApplicationTick()
    // once the map screen is actually active.
    private bool _buildRequested;

    // State machine
    private BuildPhase _phase = BuildPhase.Idle;
    private bool _fullRebuildRequested;
    private bool _labelInfoDirty;

    // === Built kingdoms ===
    // Kingdoms whose strips are in the scene. null = nothing built yet, so a partial
    // regeneration falls back to a full rebuild. The strip geometry itself is not kept:
    // the scene entities and their content keys (BorderRenderer) are all a partial rebuild needs.
    private HashSet<Kingdom>? _cachedKingdoms;

    // Kingdoms whose borders need regeneration in the current partial build.
    // null means full rebuild (all kingdoms processed).
    private HashSet<Kingdom>? _affectedKingdoms;

    // Identity keys of strips whose geometry is unchanged (content-hash diff); the flush skips re-creating them.
    private HashSet<long>? _preservedStripKeys;

    internal BorderRenderer? Renderer { get; private set; }
    internal Scene? MapScene { get; private set; }
    internal TerritoryTintRenderer? Tint { get; private set; }
    internal KingdomLabelRenderer? Labels { get; private set; }
    internal ViewMode ViewMode { get; private set; } = ViewMode.Borders;

    internal bool IsVisible => ViewMode is ViewMode.Borders or ViewMode.BordersAndTint;

    internal bool IsTintVisible => ViewMode >= ViewMode.BordersAndTint;

    internal bool AreLabelsVisible => ViewMode != ViewMode.Off && ModSettings.ShowKingdomLabels;

    internal void CycleViewMode()
    {
        ViewMode = (ViewMode)(((int)ViewMode + 1) % (ModSettings.ShowTerritoryTint ? AllViews : ViewsWithoutTint));
        TextObject text = ViewMode switch
        {
            ViewMode.Off => Texts.ModeOff,
            ViewMode.Borders => Texts.ModeOn,
            ViewMode.BordersAndTint => Texts.ModeTint,
            _ => Texts.ModeTintOnly
        };
        InformationManager.DisplayMessage(new InformationMessage(text.ToString()));

        if (ModSettings.LoggingEnabled && MapScene != null)
            KbLog.Debug($"View: {ViewMode}, camera height {MapScene.LastFinalRenderCameraPosition.z:F0}");
    }

    public override void RegisterEvents()
    {
        CampaignEvents.OnGameLoadFinishedEvent.AddNonSerializedListener(this, OnGameLoadFinished);
        CampaignEvents.OnNewGameCreatedEvent.AddNonSerializedListener(this, OnNewGameCreated);
        CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, OnSettlementOwnerChanged);
        CampaignEvents.OnClanChangedKingdomEvent.AddNonSerializedListener(this, OnClanChangedKingdom);
        CampaignEvents.WarDeclared.AddNonSerializedListener(this, OnWarDeclared);
        CampaignEvents.MakePeace.AddNonSerializedListener(this, OnMakePeace);

        // KingdomCreatedEvent / KingdomDestroyedEvent are intentionally NOT subscribed:
        //  - KingdomDestroyed fires AFTER every fief has already been transferred via
        //    ChangeOwnerOfSettlementAction, so OnSettlementOwnerChanged has already
        //    handled all border changes by the time this would fire.
        //  - KingdomCreated is handled via OnClanChangedKingdom(detail=CreateKingdom),
        //    which gives us the founder clan + both old/new kingdoms for a surgical
        //    partial rebuild instead of a full-map rebuild.
    }

    public override void SyncData(IDataStore dataStore)
    {
    }

    private void OnGameLoadFinished()
    {
        BeginBuildBorders();
    }

    private void OnNewGameCreated(CampaignGameStarter starter)
    {
        BeginBuildBorders();
    }

    private void OnWarDeclared(IFaction a, IFaction b, DeclareWarAction.DeclareWarDetail detail) => Renderer?.RefreshWarFlags();

    private void OnMakePeace(IFaction a, IFaction b, MakePeaceAction.MakePeaceDetail detail) => Renderer?.RefreshWarFlags();

    internal void ApplicationTick()
    {
        if (_buildRequested)
        {
            if (MapScreen.Instance == null)
                return;
            _buildRequested = false;
            StartBuildPipeline();
        }

        long frameStart = Stopwatch.GetTimestamp();

        switch (_phase)
        {
            case BuildPhase.BuildingGrid:
                _diagSw.Restart();
                if (_calculator.BuildTerritoryGridIncremental(Balance.GridRowsPerTick))
                    _phase = BuildPhase.FindingEdges;
                DiagEnd(ref _diagGridMs, ref _diagGridMax);
                break;

            case BuildPhase.FindingEdges:
                _diagSw.Restart();
                FindEdgesAndChain();
                DiagEnd(ref _diagEdgeChainMs, ref _diagEdgeChainMax);
                if (_phase == BuildPhase.Idle)
                    DiagLogIfRebuildComplete();
                break;

            case BuildPhase.ClearingEntities:
                _diagSw.Restart();
                if (Renderer!.ContinueClearing(Balance.MaxRemovalsPerTick))
                    _phase = BuildPhase.FlushingMeshes;
                DiagEnd(ref _diagCullMs, ref _diagCullMax);
                break;

            case BuildPhase.ProcessingSegments:
                _diagSw.Restart();
                ProcessPendingSegments();
                DiagEnd(ref _diagSegmentMs, ref _diagSegmentMax);
                break;

            case BuildPhase.FlushingMeshes:
                _diagSw.Restart();
                FlushKingdomMeshesIncremental();
                DiagEnd(ref _diagFlushMs, ref _diagFlushMax);
                if (_phase == BuildPhase.Idle)
                    DiagLogIfRebuildComplete();
                break;

            case BuildPhase.BuildingTint:
                _diagSw.Restart();
                bool tintDone = Tint!.Continue(Balance.TintRowsPerTick);
                DiagEnd(ref _diagTintMs, ref _diagTintMax);
                if (tintDone)
                {
                    _phase = BuildPhase.Idle;
                    DiagLogIfRebuildComplete();
                }
                break;

            case BuildPhase.Idle:
                ProcessQueuedRegeneration();
                break;
        }

        // Whole-tick time of this behavior while a rebuild is active — this is the number the player "feels".
        if (_diagInRebuild || _diagLogPending)
        {
            double frameMs = (Stopwatch.GetTimestamp() - frameStart) * MsPerSecond / Stopwatch.Frequency;
            _diagFrames++;
            if (frameMs > _diagWorstFrameMs) _diagWorstFrameMs = frameMs;
        }

        if (_diagLogPending)
            DiagEmit();
    }

    private BuildPhase BeginTintOrIdle()
    {
        if (!ModSettings.ShowTerritoryTint || Tint == null || _calculator == null)
            return BuildPhase.Idle;
        Tint.Begin(_calculator);
        return BuildPhase.BuildingTint;
    }

    /// <summary>
    /// Clears all existing borders and starts a full rebuild from scratch.
    /// </summary>
    private void FullRebuild()
    {
        if (Renderer == null)
            return;

        DiagBeginRebuild();

        Renderer.ClearAll();
        Renderer.GlowKingdoms = null;
        Tint?.ClearAll();
        _cachedKingdoms = null;
        _affectedKingdoms = null; // null = full rebuild, process all kingdoms
        _preservedStripKeys = null;
        _calculator = new BorderCalculator(resolution: ModSettings.GridResolution);
        _calculator.CalculateMapBounds();
        _calculator.BeginBuildTerritoryGrid();
        _phase = BuildPhase.BuildingGrid;
    }

    private void BeginBuildBorders()
    {
        _isInitialized = true;
        _buildRequested = true;
        KbLog.Debug("=== Kingdom Border Renderer Starting (deferred until map screen) ===");
    }

    /// <summary>
    /// Actually starts the build pipeline. Called from ApplicationTick() once
    /// MapScreen.Instance is available, ensuring no work competes with the
    /// intro cinematic or initial loading screens.
    /// </summary>
    private void StartBuildPipeline()
    {
        try
        {
            KbLog.Debug("Map screen active — starting border build pipeline");

            MapScene? mapScene = Campaign.Current?.MapSceneWrapper as MapScene;
            if (mapScene == null)
            {
                KbLog.Warn("Could not get MapScene");
                return;
            }
            MapScene = mapScene.Scene;
            if (MapScene == null)
            {
                KbLog.Warn("Scene is null");
                return;
            }
            KbLog.Debug("Scene obtained");

            Renderer = new BorderRenderer(MapScene);
            Tint = new TerritoryTintRenderer(MapScene);
            Labels = new KingdomLabelRenderer();

            MBReadOnlyList<Kingdom> kingdoms = Kingdom.All;
            KbLog.Debug($"Active kingdoms: {kingdoms.Count}");
            if (ModSettings.LoggingEnabled)
            {
                foreach (Kingdom k in kingdoms)
                    KbLog.Debug($"  {k.Name}: color=0x{BorderCalculator.GetKingdomColor(k):X8}, fiefs={k.Fiefs.Count}");
            }

            SnapshotSettings();

            _cachedKingdoms = null;
            _affectedKingdoms = null;
            _calculator = new BorderCalculator(resolution: ModSettings.GridResolution);
            _calculator.CalculateMapBounds();
            _calculator.BeginBuildTerritoryGrid();

            _phase = BuildPhase.BuildingGrid;
        }
        catch (Exception ex)
        {
            KbLog.Error("The borders could not be built.", ex);
        }
    }

    private void FindEdgesAndChain()
    {
        // Get main border edges from the cleaned grid (exclaves already removed)
        List<BorderEdge> edges = _calculator.FindBorderEdges();

        // Get exclave border edges (closed loops around each exclave)
        List<BorderEdge> exclaveEdges = _calculator.FindExclaveBorderEdges();
        edges.AddRange(exclaveEdges);

        if (edges.Count == 0)
        {
            KbLog.Debug("No border edges found — nothing to render");

            // No border to draw, but the grid is new: labels and tint still have to follow it.
            Labels?.Rebuild(_calculator);
            _phase = BeginTintOrIdle();
            if (_phase == BuildPhase.Idle)
                DiagLogIfRebuildComplete();
            return;
        }

        List<BorderSegment> segments = _calculator.ChainEdges(edges);

        // Detect junctions before processing segments
        _junctions = _calculator.FindJunctions(segments);
        _junctionKeys = _calculator.GetJunctionKeys(_junctions);

        KbLog.Debug($"Queuing {segments.Count} border segments for incremental rendering...");

        _pendingSegments = segments;
        _pendingIndex = 0;
        _renderedCount = 0;
        _skippedCount = 0;
        _kingdomBuilders = new Dictionary<Kingdom, KingdomMeshBuilder>();
        _phase = BuildPhase.ProcessingSegments;
    }

    internal void Cleanup()
    {
        Renderer?.ClearAll();
        Tint?.ClearAll();
        Labels?.Dispose();
        Labels = null;
        Tint = null;
        Renderer = null;
        MapScene = null;
        _calculator = null!;
        _pendingSegments = null!;
        _kingdomBuilders = null!;
        _pendingFlush = null!;
        _cachedKingdoms = null;
        _affectedKingdoms = null;
        _preservedStripKeys = null;
        _junctions = null;
        _junctionKeys = null;
        _pendingRegenSettlements = null;
        _pendingRegenKingdoms = null;
        _buildRequested = false;
        _isInitialized = false;
        _phase = BuildPhase.Idle;
    }

    /// <summary>
    /// Queues a full border rebuild. Called externally by console commands.
    /// </summary>
    internal void ForceFullRebuild()
    {
        _fullRebuildRequested = true;
    }
}

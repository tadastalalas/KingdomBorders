using System.Diagnostics;
using KingdomBorders.Core;
using KingdomBorders.Diagnostics;

namespace KingdomBorders.Behaviors;

// How long a rebuild takes, for the log file.
public partial class BorderRendererBehavior
{
    private const double MsPerSecond = 1000.0;

    // === Phase 0 diagnostics: per-rebuild timing ===
    // Drives one Stopwatch reused across all phases of a single rebuild.
    // Totals are logged when the rebuild transitions back to Idle.
    private readonly Stopwatch _diagSw = new();
    private double _diagGridMs, _diagEdgeChainMs, _diagCullMs, _diagSegmentMs, _diagFlushMs, _diagTintMs;
    private double _diagGridMax, _diagEdgeChainMax, _diagCullMax, _diagSegmentMax, _diagFlushMax, _diagTintMax;
    private double _diagWorstFrameMs;
    private int _diagFrames;
    private bool _diagLogPending;
    private bool _diagInRebuild;

    private void DiagBeginRebuild()
    {
        _diagGridMs = _diagEdgeChainMs = _diagCullMs = _diagSegmentMs = _diagFlushMs = _diagTintMs = 0;
        _diagGridMax = _diagEdgeChainMax = _diagCullMax = _diagSegmentMax = _diagFlushMax = _diagTintMax = 0;
        _diagWorstFrameMs = 0;
        _diagFrames = 0;
        if (Renderer != null) Renderer.DiagHeightMs = Renderer.DiagWaterMs = Renderer.DiagMeshMs = 0;
        _diagInRebuild = true;
        _diagLogPending = false;
        KbLog.Debug("Borders updating");
    }

    private void DiagEnd(ref double total, ref double max)
    {
        _diagSw.Stop();
        double ms = _diagSw.Elapsed.TotalMilliseconds;
        total += ms;
        if (ms > max) max = ms;
    }

    // Deferred to the end of ApplicationTick so the final frame's time is included in the worst-frame figure.
    private void DiagLogIfRebuildComplete()
    {
        if (!_diagInRebuild) return;
        _diagInRebuild = false;
        _diagLogPending = true;
    }

    private void DiagEmit()
    {
        _diagLogPending = false;
        if (!ModSettings.LoggingEnabled) return;

        double total = _diagGridMs + _diagEdgeChainMs + _diagCullMs + _diagSegmentMs + _diagFlushMs + _diagTintMs;
        KbLog.Debug($"[PERF] totals: grid={_diagGridMs:F1} edges+chain={_diagEdgeChainMs:F1} cull={_diagCullMs:F1} " +
                   $"segments={_diagSegmentMs:F1} flush={_diagFlushMs:F1} tint={_diagTintMs:F1} total={total:F1}ms over {_diagFrames} frames");
        KbLog.Debug($"[PERF] per-frame max: grid={_diagGridMax:F1} edges+chain={_diagEdgeChainMax:F1} cull={_diagCullMax:F1} " +
                   $"segments={_diagSegmentMax:F1} flush={_diagFlushMax:F1} tint={_diagTintMax:F1} WORST FRAME={_diagWorstFrameMs:F1}ms");
        if (Renderer != null)
            KbLog.Debug($"[PERF] flush split: height={Renderer.DiagHeightMs:F1} water={Renderer.DiagWaterMs:F1} mesh={Renderer.DiagMeshMs:F1}ms");
    }
}

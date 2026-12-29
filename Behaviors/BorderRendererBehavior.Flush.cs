using System.Collections.Generic;
using KingdomBorders.Core;
using KingdomBorders.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace KingdomBorders.Behaviors;

// Creates the meshes of the strips, in small steps.
public partial class BorderRendererBehavior
{
    // Incremental flush state
    private List<KingdomMeshBuilder> _pendingFlush = [];
    private int _flushIndex;
    private int _flushStripIndex; // cursor into _pendingFlush[_flushIndex].Strips
    private int _flushCreated;
    private int _flushPoints;
    private int _flushFailed;

    private void FlushKingdomMeshesIncremental()
    {
        int vertexBudget = Balance.MaxSampleVerticesPerTick;
        int quadBudget = Balance.MaxQuadsPerTick;
        float heightOffset = ModSettings.HeightOffset;

        while (_flushIndex < _pendingFlush.Count)
        {
            KingdomMeshBuilder builder = _pendingFlush[_flushIndex];
            List<(List<Vec2> inner, List<Vec2> outer, Kingdom? other)> strips = builder.Strips;

            while (_flushStripIndex < strips.Count)
            {
                StripFlushResult r = Renderer!.ContinueStrip(builder, _flushStripIndex, heightOffset, _preservedStripKeys,
                    ref vertexBudget, ref quadBudget);
                if (r == StripFlushResult.InProgress)
                    return; // a budget ran out mid-strip — resume the same strip next tick

                if (r == StripFlushResult.Created)
                {
                    _flushCreated++;
                    _flushPoints += strips[_flushStripIndex].inner.Count + strips[_flushStripIndex].outer.Count;
                }
                else if (r == StripFlushResult.Failed)
                    _flushFailed++;
                _flushStripIndex++;

                if (vertexBudget <= 0 || quadBudget <= 0)
                    return;
            }

            if (ModSettings.LoggingEnabled && (_flushCreated > 0 || _flushFailed > 0))
                KbLog.Debug($"  {builder.Kingdom.Name}: {_flushCreated} created, {_flushFailed} empty (of {strips.Count} candidates, {_flushPoints} points)");

            _flushIndex++;
            _flushStripIndex = 0;
            _flushCreated = 0;
            _flushPoints = 0;
            _flushFailed = 0;
        }

        if (_flushIndex >= _pendingFlush.Count)
        {
            if (_cachedKingdoms == null)
                _cachedKingdoms = new HashSet<Kingdom>();

            foreach (KingdomMeshBuilder builder in _pendingFlush)
            {
                _cachedKingdoms.Add(builder.Kingdom);
            }

            KbLog.Debug($"Total entities: {Renderer!.EntityCount}");

            if (_affectedKingdoms != null)
            {
                KbLog.Debug($"=== Partial Rebuild Done ({_affectedKingdoms.Count} kingdoms regenerated, " +
                           $"{_cachedKingdoms.Count} total cached) ===");
            }
            else
            {
                KbLog.Debug("=== Kingdom Border Renderer Done ===");
            }

            _pendingFlush = null!;
            _affectedKingdoms = null;
            _preservedStripKeys = null;

            Renderer!.GlowKingdoms = null;
            Labels?.Rebuild(_calculator);
            _phase = BeginTintOrIdle();
        }
    }
}

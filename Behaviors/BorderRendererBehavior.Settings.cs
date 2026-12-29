using System;
using KingdomBorders.Core;
using KingdomBorders.Data;
using KingdomBorders.Diagnostics;
using TaleWorlds.CampaignSystem;

namespace KingdomBorders.Behaviors;

// Rebuilds the borders when a setting or the kingdom of the player changes.
public partial class BorderRendererBehavior
{
    // Settings of the current borders, to detect changes and trigger rebuild
    private bool _lastShowOnWater;
    private float _lastBorderWidth;
    private float _lastBorderGap;
    private float _lastHeightOffset;
    private int _lastCornerSmoothing;
    private int _lastGridResolution;
    private Kingdom? _lastPlayerKingdom;
    private BorderStyle _lastBorderStyle;
    private bool _lastEmphasizePlayer;
    private bool _lastOnlyPlayer;
    private bool _lastShowTint;
    private bool _lastWarHighlight;

    private void CheckSettingsChanged()
    {
        if (ModSettings.HighlightWarBorders != _lastWarHighlight)
        {
            _lastWarHighlight = ModSettings.HighlightWarBorders;
            Renderer?.RefreshWarFlags();
        }

        if (ModSettings.ShowTerritoryTint != _lastShowTint)
        {
            _lastShowTint = ModSettings.ShowTerritoryTint;
            if (_lastShowTint) _phase = BeginTintOrIdle();
            else { Tint?.ClearAll(); if (IsTintVisible) ViewMode = ViewMode.Borders; }
        }

        if (ModSettings.ShowBordersOnWater != _lastShowOnWater ||
            Math.Abs(ModSettings.BorderWidth - _lastBorderWidth) > Balance.SettingChangeStep ||
            Math.Abs(ModSettings.BorderGap - _lastBorderGap) > Balance.SettingChangeStep ||
            Math.Abs(ModSettings.HeightOffset - _lastHeightOffset) > Balance.SettingChangeStep ||
            ModSettings.CornerSmoothing != _lastCornerSmoothing ||
            ModSettings.GridResolution != _lastGridResolution ||
            ModSettings.BorderStyle != _lastBorderStyle ||
            ModSettings.EmphasizePlayerKingdom != _lastEmphasizePlayer ||
            ModSettings.OnlyPlayerBorders != _lastOnlyPlayer)
        {
            KbLog.Debug("Settings changed — triggering full rebuild");
            SnapshotSettings();
            FullRebuild();
        }
    }

    private void SnapshotSettings()
    {
        _lastShowOnWater = ModSettings.ShowBordersOnWater;
        _lastBorderWidth = ModSettings.BorderWidth;
        _lastBorderGap = ModSettings.BorderGap;
        _lastHeightOffset = ModSettings.HeightOffset;
        _lastCornerSmoothing = ModSettings.CornerSmoothing;
        _lastGridResolution = ModSettings.GridResolution;
        _lastBorderStyle = ModSettings.BorderStyle;
        _lastEmphasizePlayer = ModSettings.EmphasizePlayerKingdom;
        _lastOnlyPlayer = ModSettings.OnlyPlayerBorders;
        _lastShowTint = ModSettings.ShowTerritoryTint;
        _lastWarHighlight = ModSettings.HighlightWarBorders;
        _lastPlayerKingdom = Clan.PlayerClan?.Kingdom;
    }

    // Joining/leaving a kingdom with no fiefs doesn't move the grid, so the partial path
    // would skip; baked player emphasis / player-only filter need a real rebuild.
    private void CheckPlayerKingdomChanged()
    {
        Kingdom? current = Clan.PlayerClan?.Kingdom;
        if (current == _lastPlayerKingdom) return;
        _lastPlayerKingdom = current;
        if (ModSettings.OnlyPlayerBorders || ModSettings.EmphasizePlayerKingdom)
            FullRebuild();
    }
}

using KingdomBorders.Core;
using KingdomBorders.Data;

namespace KingdomBorders.Mcm;

// Created by McmBridge.Load. Reads the live values, players change them in the middle of a game.
internal sealed class McmSettingsReader : McmBridge
{
    internal override bool HasSettings() => MCMSettings.Instance != null;

    internal override int FadeStartHeight() => MCMSettings.Instance?.FadeStartHeight ?? ModConfiguration.FadeStartHeightDefault;

    internal override int FullOpacityHeight() => MCMSettings.Instance?.FullOpacityHeight ?? ModConfiguration.FullOpacityHeightDefault;

    internal override string ToggleBordersHotkey() => MCMSettings.Instance?.ToggleBordersHotkey ?? ModConfiguration.ToggleBordersHotkeyDefault;

    internal override bool OnlyPlayerBorders() => MCMSettings.Instance?.OnlyPlayerBorders ?? ModConfiguration.OnlyPlayerBordersDefault;

    internal override bool ShowTerritoryTint() => MCMSettings.Instance?.ShowTerritoryTint ?? ModConfiguration.ShowTerritoryTintDefault;

    internal override float TintOpacity() => MCMSettings.Instance?.TintOpacity ?? ModConfiguration.TintOpacityDefault;

    internal override bool ShowKingdomLabels() => MCMSettings.Instance?.ShowKingdomLabels ?? ModConfiguration.ShowKingdomLabelsDefault;

    internal override int LabelHeight() => MCMSettings.Instance?.LabelHeight ?? ModConfiguration.LabelHeightDefault;

    internal override int TownNameplateHideHeight() => MCMSettings.Instance?.TownNameplateHideHeight ?? ModConfiguration.TownNameplateHideHeightDefault;

    internal override float BorderWidth() => MCMSettings.Instance?.BorderWidth ?? ModConfiguration.BorderWidthDefault;

    internal override float BorderGap() => MCMSettings.Instance?.BorderGap ?? ModConfiguration.BorderGapDefault;

    internal override float HeightOffset() => MCMSettings.Instance?.HeightOffset ?? ModConfiguration.HeightOffsetDefault;

    internal override int CornerSmoothing() => MCMSettings.Instance?.CornerSmoothing ?? ModConfiguration.CornerSmoothingDefault;

    internal override BorderStyle BorderStyle() => MCMSettings.Instance?.BorderStyle is { } style ? ToBorderStyle(style.SelectedIndex) : ModConfiguration.BorderStyleDefault;

    internal override bool EmphasizePlayerKingdom() => MCMSettings.Instance?.EmphasizePlayerKingdom ?? ModConfiguration.EmphasizePlayerKingdomDefault;

    internal override bool HighlightWarBorders() => MCMSettings.Instance?.HighlightWarBorders ?? ModConfiguration.HighlightWarBordersDefault;

    internal override bool HighlightRecentChanges() => MCMSettings.Instance?.HighlightRecentChanges ?? ModConfiguration.HighlightRecentChangesDefault;

    internal override int GridResolution() => MCMSettings.Instance?.GridResolution ?? ModConfiguration.GridResolutionDefault;

    internal override bool ShowBordersOnWater() => MCMSettings.Instance?.ShowBordersOnWater ?? ModConfiguration.ShowBordersOnWaterDefault;

    internal override bool LoggingEnabled() => MCMSettings.Instance?.LoggingEnabled ?? ModConfiguration.LoggingEnabledDefault;

    // Same mapping as the dropdown always had: 0 = solid, 1 = dashed, anything else = dotted.
    private static BorderStyle ToBorderStyle(int index) => index switch
    {
        0 => Data.BorderStyle.Solid,
        1 => Data.BorderStyle.Dashed,
        _ => Data.BorderStyle.Dotted
    };
}

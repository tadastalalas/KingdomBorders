using System;

namespace KingdomBorders.Data;

// Shape of ModConfiguration.xml and the only place where defaults and ranges live (MCMSettings uses them too).
public class ModConfiguration
{
    public const int FadeStartHeightDefault = 30;
    public const int FadeStartHeightMin = 0;
    public const int FadeStartHeightMax = 300;
    public const int FullOpacityHeightDefault = 300;
    public const int FullOpacityHeightMin = 50;
    public const int FullOpacityHeightMax = 500;
    public const string ToggleBordersHotkeyDefault = "M";
    public const bool OnlyPlayerBordersDefault = false;
    public const bool ShowTerritoryTintDefault = true;
    public const float TintOpacityDefault = 0.15f;
    public const float TintOpacityMin = 0.05f;
    public const float TintOpacityMax = 0.5f;
    public const bool ShowKingdomLabelsDefault = true;
    public const int LabelHeightDefault = 300;
    public const int LabelHeightMin = 20;
    public const int LabelHeightMax = 300;
    public const int TownNameplateHideHeightDefault = 600;
    public const int TownNameplateHideHeightMin = 0;
    public const int TownNameplateHideHeightMax = 800;
    public const float BorderWidthDefault = 1.05f;
    public const float BorderWidthMin = 0.5f;
    public const float BorderWidthMax = 5.0f;
    public const float BorderGapDefault = 0.30f;
    public const float BorderGapMin = 0.0f;
    public const float BorderGapMax = 2.0f;
    public const float HeightOffsetDefault = 0.55f;
    public const float HeightOffsetMin = 0.1f;
    public const float HeightOffsetMax = 3.0f;
    public const int CornerSmoothingDefault = 3;
    public const int CornerSmoothingMin = 0;
    public const int CornerSmoothingMax = 6;
    public const BorderStyle BorderStyleDefault = BorderStyle.Solid;
    public const bool EmphasizePlayerKingdomDefault = false;
    public const bool HighlightWarBordersDefault = true;
    public const bool HighlightRecentChangesDefault = true;
    public const int GridResolutionDefault = 150;
    public const int GridResolutionMin = 50;
    public const int GridResolutionMax = 300;
    public const bool ShowBordersOnWaterDefault = false;
    public const bool LoggingEnabledDefault = false;

    public VisibilitySettingsSection VisibilitySettings { get; set; } = new();

    public AppearanceSettingsSection AppearanceSettings { get; set; } = new();

    public PerformanceSettingsSection PerformanceSettings { get; set; } = new();

    public ExperimentalSettingsSection ExperimentalSettings { get; set; } = new();

    // Always the last section.
    public TechnicalSettingsSection TechnicalSettings { get; set; } = new();

    internal void Clamp()
    {
        VisibilitySettings.FadeStartHeight = Clamp(VisibilitySettings.FadeStartHeight, FadeStartHeightMin, FadeStartHeightMax);
        VisibilitySettings.FullOpacityHeight = Clamp(VisibilitySettings.FullOpacityHeight, FullOpacityHeightMin, FullOpacityHeightMax);
        VisibilitySettings.TintOpacity = Clamp(VisibilitySettings.TintOpacity, TintOpacityMin, TintOpacityMax, TintOpacityDefault);
        VisibilitySettings.LabelHeight = Clamp(VisibilitySettings.LabelHeight, LabelHeightMin, LabelHeightMax);
        VisibilitySettings.TownNameplateHideHeight = Clamp(VisibilitySettings.TownNameplateHideHeight, TownNameplateHideHeightMin, TownNameplateHideHeightMax);
        AppearanceSettings.BorderWidth = Clamp(AppearanceSettings.BorderWidth, BorderWidthMin, BorderWidthMax, BorderWidthDefault);
        AppearanceSettings.BorderGap = Clamp(AppearanceSettings.BorderGap, BorderGapMin, BorderGapMax, BorderGapDefault);
        AppearanceSettings.HeightOffset = Clamp(AppearanceSettings.HeightOffset, HeightOffsetMin, HeightOffsetMax, HeightOffsetDefault);
        AppearanceSettings.CornerSmoothing = Clamp(AppearanceSettings.CornerSmoothing, CornerSmoothingMin, CornerSmoothingMax);
        PerformanceSettings.GridResolution = Clamp(PerformanceSettings.GridResolution, GridResolutionMin, GridResolutionMax);
        if (!Enum.IsDefined(typeof(BorderStyle), AppearanceSettings.BorderStyle)) AppearanceSettings.BorderStyle = BorderStyleDefault;
    }

    private static int Clamp(int value, int min, int max) => Math.Min(Math.Max(value, min), max);

    private static float Clamp(float value, float min, float max, float fallback) => float.IsNaN(value) ? fallback : Math.Min(Math.Max(value, min), max);

    public class VisibilitySettingsSection
    {
        public int FadeStartHeight { get; set; } = FadeStartHeightDefault;
        public int FullOpacityHeight { get; set; } = FullOpacityHeightDefault;
        public string ToggleBordersHotkey { get; set; } = ToggleBordersHotkeyDefault;
        public bool OnlyPlayerBorders { get; set; } = OnlyPlayerBordersDefault;
        public bool ShowTerritoryTint { get; set; } = ShowTerritoryTintDefault;
        public float TintOpacity { get; set; } = TintOpacityDefault;
        public bool ShowKingdomLabels { get; set; } = ShowKingdomLabelsDefault;
        public int LabelHeight { get; set; } = LabelHeightDefault;
        public int TownNameplateHideHeight { get; set; } = TownNameplateHideHeightDefault;
    }

    public class AppearanceSettingsSection
    {
        public float BorderWidth { get; set; } = BorderWidthDefault;
        public float BorderGap { get; set; } = BorderGapDefault;
        public float HeightOffset { get; set; } = HeightOffsetDefault;
        public int CornerSmoothing { get; set; } = CornerSmoothingDefault;
        public BorderStyle BorderStyle { get; set; } = BorderStyleDefault;
        public bool EmphasizePlayerKingdom { get; set; } = EmphasizePlayerKingdomDefault;
        public bool HighlightWarBorders { get; set; } = HighlightWarBordersDefault;
        public bool HighlightRecentChanges { get; set; } = HighlightRecentChangesDefault;
    }

    public class PerformanceSettingsSection
    {
        public int GridResolution { get; set; } = GridResolutionDefault;
    }

    public class ExperimentalSettingsSection
    {
        public bool ShowBordersOnWater { get; set; } = ShowBordersOnWaterDefault;
    }

    public class TechnicalSettingsSection
    {
        // Always the last entry.
        public bool LoggingEnabled { get; set; } = LoggingEnabledDefault;
    }
}

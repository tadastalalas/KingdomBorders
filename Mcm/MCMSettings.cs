using KingdomBorders.Core;
using KingdomBorders.Data;
using MCM.Abstractions.Attributes;
using MCM.Abstractions.Attributes.v2;
using MCM.Abstractions.Base.Global;
using MCM.Common;

namespace KingdomBorders.Mcm;

// Compiled into KingdomBorders.MCM.dll (Mcm.targets), which is loaded only when MCM is active. MCM types belong only in this folder.
internal class MCMSettings : AttributeGlobalSettings<MCMSettings>
{
    // Released Id: changing it resets every player's saved settings.
    private const string SettingsId = "KingdomBordersSettings";
    private const string SaveFormat = "json2";
    private const string OneDecimalFormat = "#0.0";
    private const string TwoDecimalsFormat = "#0.00";

    public override string Id => SettingsId;

    public override string DisplayName => Texts.ModName.ToString();

    public override string FolderName => ModInfo.ModuleId;

    public override string FormatType => SaveFormat;

    [SettingPropertyInteger(Texts.Ids.FadeStartHeight, ModConfiguration.FadeStartHeightMin, ModConfiguration.FadeStartHeightMax, Order = 0, RequireRestart = false, HintText = Texts.Ids.FadeStartHeightHint)]
    [SettingPropertyGroup(Texts.Ids.GroupVisibility, GroupOrder = 0)]
    public int FadeStartHeight { get; set; } = ModConfiguration.FadeStartHeightDefault;

    [SettingPropertyInteger(Texts.Ids.FullOpacityHeight, ModConfiguration.FullOpacityHeightMin, ModConfiguration.FullOpacityHeightMax, Order = 1, RequireRestart = false, HintText = Texts.Ids.FullOpacityHeightHint)]
    [SettingPropertyGroup(Texts.Ids.GroupVisibility, GroupOrder = 0)]
    public int FullOpacityHeight { get; set; } = ModConfiguration.FullOpacityHeightDefault;

    [SettingPropertyText(Texts.Ids.ToggleBordersHotkey, Order = 2, RequireRestart = false, HintText = Texts.Ids.ToggleBordersHotkeyHint)]
    [SettingPropertyGroup(Texts.Ids.GroupVisibility, GroupOrder = 0)]
    public string ToggleBordersHotkey { get; set; } = ModConfiguration.ToggleBordersHotkeyDefault;

    [SettingPropertyBool(Texts.Ids.OnlyPlayerBorders, Order = 3, RequireRestart = false, HintText = Texts.Ids.OnlyPlayerBordersHint)]
    [SettingPropertyGroup(Texts.Ids.GroupVisibility, GroupOrder = 0)]
    public bool OnlyPlayerBorders { get; set; } = ModConfiguration.OnlyPlayerBordersDefault;

    [SettingPropertyBool(Texts.Ids.ShowTerritoryTint, Order = 4, RequireRestart = false, HintText = Texts.Ids.ShowTerritoryTintHint)]
    [SettingPropertyGroup(Texts.Ids.GroupVisibility, GroupOrder = 0)]
    public bool ShowTerritoryTint { get; set; } = ModConfiguration.ShowTerritoryTintDefault;

    [SettingPropertyFloatingInteger(Texts.Ids.TintOpacity, ModConfiguration.TintOpacityMin, ModConfiguration.TintOpacityMax, TwoDecimalsFormat, Order = 5, RequireRestart = false, HintText = Texts.Ids.TintOpacityHint)]
    [SettingPropertyGroup(Texts.Ids.GroupVisibility, GroupOrder = 0)]
    public float TintOpacity { get; set; } = ModConfiguration.TintOpacityDefault;

    [SettingPropertyBool(Texts.Ids.ShowKingdomLabels, Order = 6, RequireRestart = false, HintText = Texts.Ids.ShowKingdomLabelsHint)]
    [SettingPropertyGroup(Texts.Ids.GroupVisibility, GroupOrder = 0)]
    public bool ShowKingdomLabels { get; set; } = ModConfiguration.ShowKingdomLabelsDefault;

    [SettingPropertyInteger(Texts.Ids.LabelHeight, ModConfiguration.LabelHeightMin, ModConfiguration.LabelHeightMax, Order = 7, RequireRestart = false, HintText = Texts.Ids.LabelHeightHint)]
    [SettingPropertyGroup(Texts.Ids.GroupVisibility, GroupOrder = 0)]
    public int LabelHeight { get; set; } = ModConfiguration.LabelHeightDefault;

    [SettingPropertyInteger(Texts.Ids.TownNameplateHideHeight, ModConfiguration.TownNameplateHideHeightMin, ModConfiguration.TownNameplateHideHeightMax, Order = 8, RequireRestart = false, HintText = Texts.Ids.TownNameplateHideHeightHint)]
    [SettingPropertyGroup(Texts.Ids.GroupVisibility, GroupOrder = 0)]
    public int TownNameplateHideHeight { get; set; } = ModConfiguration.TownNameplateHideHeightDefault;

    [SettingPropertyFloatingInteger(Texts.Ids.BorderWidth, ModConfiguration.BorderWidthMin, ModConfiguration.BorderWidthMax, OneDecimalFormat, Order = 0, RequireRestart = false, HintText = Texts.Ids.BorderWidthHint)]
    [SettingPropertyGroup(Texts.Ids.GroupAppearance, GroupOrder = 1)]
    public float BorderWidth { get; set; } = ModConfiguration.BorderWidthDefault;

    [SettingPropertyFloatingInteger(Texts.Ids.BorderGap, ModConfiguration.BorderGapMin, ModConfiguration.BorderGapMax, TwoDecimalsFormat, Order = 1, RequireRestart = false, HintText = Texts.Ids.BorderGapHint)]
    [SettingPropertyGroup(Texts.Ids.GroupAppearance, GroupOrder = 1)]
    public float BorderGap { get; set; } = ModConfiguration.BorderGapDefault;

    [SettingPropertyFloatingInteger(Texts.Ids.HeightOffset, ModConfiguration.HeightOffsetMin, ModConfiguration.HeightOffsetMax, TwoDecimalsFormat, Order = 2, RequireRestart = false, HintText = Texts.Ids.HeightOffsetHint)]
    [SettingPropertyGroup(Texts.Ids.GroupAppearance, GroupOrder = 1)]
    public float HeightOffset { get; set; } = ModConfiguration.HeightOffsetDefault;

    [SettingPropertyInteger(Texts.Ids.CornerSmoothing, ModConfiguration.CornerSmoothingMin, ModConfiguration.CornerSmoothingMax, Order = 3, RequireRestart = false, HintText = Texts.Ids.CornerSmoothingHint)]
    [SettingPropertyGroup(Texts.Ids.GroupAppearance, GroupOrder = 1)]
    public int CornerSmoothing { get; set; } = ModConfiguration.CornerSmoothingDefault;

    [SettingPropertyDropdown(Texts.Ids.BorderStyle, Order = 4, RequireRestart = false, HintText = Texts.Ids.BorderStyleHint)]
    [SettingPropertyGroup(Texts.Ids.GroupAppearance, GroupOrder = 1)]
    public Dropdown<string> BorderStyle { get; set; } = new([Texts.Ids.StyleSolid, Texts.Ids.StyleDashed, Texts.Ids.StyleDotted], (int)ModConfiguration.BorderStyleDefault);

    [SettingPropertyBool(Texts.Ids.EmphasizePlayerKingdom, Order = 5, RequireRestart = false, HintText = Texts.Ids.EmphasizePlayerKingdomHint)]
    [SettingPropertyGroup(Texts.Ids.GroupAppearance, GroupOrder = 1)]
    public bool EmphasizePlayerKingdom { get; set; } = ModConfiguration.EmphasizePlayerKingdomDefault;

    [SettingPropertyBool(Texts.Ids.HighlightWarBorders, Order = 6, RequireRestart = false, HintText = Texts.Ids.HighlightWarBordersHint)]
    [SettingPropertyGroup(Texts.Ids.GroupAppearance, GroupOrder = 1)]
    public bool HighlightWarBorders { get; set; } = ModConfiguration.HighlightWarBordersDefault;

    [SettingPropertyBool(Texts.Ids.HighlightRecentChanges, Order = 7, RequireRestart = false, HintText = Texts.Ids.HighlightRecentChangesHint)]
    [SettingPropertyGroup(Texts.Ids.GroupAppearance, GroupOrder = 1)]
    public bool HighlightRecentChanges { get; set; } = ModConfiguration.HighlightRecentChangesDefault;

    [SettingPropertyInteger(Texts.Ids.GridResolution, ModConfiguration.GridResolutionMin, ModConfiguration.GridResolutionMax, Order = 0, RequireRestart = false, HintText = Texts.Ids.GridResolutionHint)]
    [SettingPropertyGroup(Texts.Ids.GroupPerformance, GroupOrder = 2)]
    public int GridResolution { get; set; } = ModConfiguration.GridResolutionDefault;

    [SettingPropertyBool(Texts.Ids.ShowBordersOnWater, Order = 0, RequireRestart = false, HintText = Texts.Ids.ShowBordersOnWaterHint)]
    [SettingPropertyGroup(Texts.Ids.GroupExperimental, GroupOrder = 3)]
    public bool ShowBordersOnWater { get; set; } = ModConfiguration.ShowBordersOnWaterDefault;

    // "Technical settings" is always the last group and "Logging for debugging" its last entry.
    [SettingPropertyBool(Texts.Ids.LoggingEnabled, Order = 0, RequireRestart = false, HintText = Texts.Ids.LoggingEnabledHint)]
    [SettingPropertyGroup(Texts.Ids.GroupTechnical, GroupOrder = 4)]
    public bool LoggingEnabled { get; set; } = ModConfiguration.LoggingEnabledDefault;
}

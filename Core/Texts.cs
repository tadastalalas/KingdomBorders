using TaleWorlds.Localization;

namespace KingdomBorders.Core;

internal static class Texts
{
    #region Settings
    public static readonly TextObject ModName = new(Ids.ModName);
    #endregion

    #region View modes
    public static readonly TextObject ModeOff = new(Ids.ModeOff);
    public static readonly TextObject ModeOn = new(Ids.ModeOn);
    public static readonly TextObject ModeTint = new(Ids.ModeTint);
    public static readonly TextObject ModeTintOnly = new(Ids.ModeTintOnly);
    #endregion

    #region Kingdom labels
    internal static TextObject LabelInfo(int fiefs, int clans) => new TextObject(Ids.LabelInfo).SetTextVariable("FIEFS", fiefs).SetTextVariable("CLANS", clans);
    #endregion

    internal static class Ids
    {
        #region Settings
        public const string ModName = "{=KB_EBzIuYethH}Kingdom Borders";
        public const string GroupVisibility = "{=KB_bE7uoWvvhj}Visibility";
        public const string FadeStartHeight = "{=KB_SSoTUbKffp}Fade Start Height";
        public const string FadeStartHeightHint = "{=KB_tSWvnFByJ5}Camera height at which borders start to become visible. Lower values make borders appear when zoomed in closer. [Default: 30]";
        public const string FullOpacityHeight = "{=KB_LLay9BBZaY}Full Opacity Height";
        public const string FullOpacityHeightHint = "{=KB_Nvt3nDz9B9}Camera height at which borders reach full opacity. [Default: 300]";
        public const string ToggleBordersHotkey = "{=KB_e2dqLpQUOt}Toggle Borders Hotkey";
        public const string ToggleBordersHotkeyHint = "{=KB_sgyNhjlxl4}Key to cycle the display: off, borders, borders + territory tint, territory tint only. With Territory Tint disabled it only turns borders on or off. [Default: M]";
        public const string OnlyPlayerBorders = "{=KB_OnlyPlayer}Only Player Kingdom Borders";
        public const string OnlyPlayerBordersHint = "{=KB_OnlyPlayerHint}Draw only borders your kingdom shares with its neighbours. Ignored if you have no kingdom. [Default: disabled]";
        public const string ShowTerritoryTint = "{=KB_Tint}Territory Tint";
        public const string ShowTerritoryTintHint = "{=KB_TintHint}Low-res kingdom colour fill, visible when zoomed far out (cycle with the hotkey). [Default: enabled]";
        public const string TintOpacity = "{=KB_TintOpacity}Territory Tint Opacity";
        public const string TintOpacityHint = "{=KB_TintOpacityHint}[Default: 0.15]";
        public const string ShowKingdomLabels = "{=KB_Labels}Kingdom Name Labels";
        public const string ShowKingdomLabelsHint = "{=KB_LabelsHint}Shows each kingdom's name and fief/clan count over its territory when zoomed out. [Default: enabled]";
        public const string LabelHeight = "{=KB_LabelHeight}Label Height";
        public const string LabelHeightHint = "{=KB_LabelHeightHint}Camera height above which kingdom labels are shown. With Logging for debugging on, the hotkey writes the current camera height to the log file. [Default: 300]";
        public const string TownNameplateHideHeight = "{=KB_TownPlateHeight}Hide Town Nameplates Above";
        public const string TownNameplateHideHeightHint = "{=KB_TownPlateHeightHint}Camera height above which town nameplates are hidden, like vanilla hides village/castle plates. 0 = never. [Default: 600]";
        public const string GroupAppearance = "{=KB_ILCyBhgBj8}Appearance";
        public const string BorderWidth = "{=KB_j3dQf5mdFj}Border Width";
        public const string BorderWidthHint = "{=KB_rZKzD08uWg}Width of each kingdom's border strip in world units. [Default: 1.05]";
        public const string BorderGap = "{=KB_44YGFjBRwD}Border Gap";
        public const string BorderGapHint = "{=KB_esaK0vgYFX}Gap between two adjacent kingdom border strips. [Default: 0.30]";
        public const string HeightOffset = "{=KB_iQDKtjjGgA}Height Offset";
        public const string HeightOffsetHint = "{=KB_r5gC0YQqcu}How far above the terrain surface the border is raised. Increase if borders clip into mountains. [Default: 0.55]";
        public const string CornerSmoothing = "{=KB_Xsi6Fl5Zp6}Corner Smoothing";
        public const string CornerSmoothingHint = "{=KB_GEvl58fFtW}Number of smoothing iterations applied to border corners. Higher values produce smoother curves but increase geometry and rebuild cost. [Default: 3]";
        public const string BorderStyle = "{=KB_Style}Border Style";
        public const string BorderStyleHint = "{=KB_StyleHint}Solid, dashed or dotted strips. [Default: Solid]";
        public const string StyleSolid = "{=KB_f5lgaDL}Solid";
        public const string StyleDashed = "{=KB_9mdg8W6}Dashed";
        public const string StyleDotted = "{=KB_UlZisbN}Dotted";
        public const string EmphasizePlayerKingdom = "{=KB_Emph}Emphasize Player Kingdom";
        public const string EmphasizePlayerKingdomHint = "{=KB_EmphHint}Your kingdom's strips are wider and brighter; others are dimmed. [Default: disabled]";
        public const string HighlightWarBorders = "{=KB_War}Pulse Borders At War";
        public const string HighlightWarBordersHint = "{=KB_WarHint}Strips between kingdoms at war pulse. [Default: enabled]";
        public const string HighlightRecentChanges = "{=KB_Glow}Glow Recently Changed Borders";
        public const string HighlightRecentChangesHint = "{=KB_GlowHint}Newly gained border glows for one day. [Default: enabled]";
        public const string GroupPerformance = "{=KB_99NOgT2Y0n}Performance";
        public const string GridResolution = "{=KB_GG5BW78w88}Grid Resolution";
        public const string GridResolutionHint = "{=KB_r5mBKIWelk}Resolution of the territory grid used to calculate borders. Higher values produce more precise borders at the cost of rebuild performance. [Default: 150]";
        public const string GroupExperimental = "{=KB_ijWOSHr4JT}Experimental";
        public const string ShowBordersOnWater = "{=KB_dd8z7WavCY}Show Borders on Water";
        public const string ShowBordersOnWaterHint = "{=KB_rKUsLbE1lp}Renders borders over water surfaces. [Default: disabled]";
        public const string GroupTechnical = "{=KB_FnDxbxR}Technical settings";
        public const string LoggingEnabled = "{=KB_Y0GmZgp0H3}Logging for debugging";
        public const string LoggingEnabledHint = "{=KB_mvcbyndDid}Logging for debugging (English only). [Default: disabled]";
        #endregion

        #region View modes
        public const string ModeOff = "{=KB_ModeOff}Borders: off";
        public const string ModeOn = "{=KB_ModeOn}Borders: on";
        public const string ModeTint = "{=KB_ModeTint}Borders: on + territory tint";
        public const string ModeTintOnly = "{=KB_ModeTintOnly}Territory tint only";
        #endregion

        #region Kingdom labels
        public const string LabelInfo = "{=KB_LabelInfo}{FIEFS} fiefs · {CLANS} clans";
        #endregion
    }
}

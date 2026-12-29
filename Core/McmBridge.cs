using System;
using System.IO;
using System.Reflection;
using KingdomBorders.Data;
using KingdomBorders.Diagnostics;
using TaleWorlds.ModuleManager;

namespace KingdomBorders.Core;

// The way to the settings in Mod Configuration Menu (MCM), which is optional.
// No type of this DLL may be built on an MCM type (base class, field, property, signature): the game reads all types of it at launch and stops
// when MCM is not installed. MCMSettings is therefore in KingdomBorders.MCM.dll (folder Mcm), which is loaded only when MCM is active.
internal abstract class McmBridge
{
    private const string McmModuleId = "Bannerlord.MBOptionScreen";
    private const string SettingsDllName = ModInfo.ModuleId + ".MCM.dll";
    private const string ReaderTypeName = "KingdomBorders.Mcm.McmSettingsReader";

    // null = MCM is not there, ModConfiguration.xml is used.
    internal static McmBridge? Current { get; private set; }

    // False when MCM knows no settings of this mod.
    internal abstract bool HasSettings();

    internal abstract int FadeStartHeight();

    internal abstract int FullOpacityHeight();

    internal abstract string ToggleBordersHotkey();

    internal abstract bool OnlyPlayerBorders();

    internal abstract bool ShowTerritoryTint();

    internal abstract float TintOpacity();

    internal abstract bool ShowKingdomLabels();

    internal abstract int LabelHeight();

    internal abstract int TownNameplateHideHeight();

    internal abstract float BorderWidth();

    internal abstract float BorderGap();

    internal abstract float HeightOffset();

    internal abstract int CornerSmoothing();

    internal abstract BorderStyle BorderStyle();

    internal abstract bool EmphasizePlayerKingdom();

    internal abstract bool HighlightWarBorders();

    internal abstract bool HighlightRecentChanges();

    internal abstract int GridResolution();

    internal abstract bool ShowBordersOnWater();

    internal abstract bool LoggingEnabled();

    // Called in SubModule.OnSubModuleLoad: MCM looks for settings classes only once, right before the main menu.
    internal static void Load()
    {
        if (Current != null || !ModuleHelper.IsModuleActive(McmModuleId)) return;

        try
        {
            string folder = Path.GetDirectoryName(typeof(McmBridge).Assembly.Location) ?? string.Empty;
            Type reader = Assembly.LoadFrom(Path.Combine(folder, SettingsDllName)).GetType(ReaderTypeName, throwOnError: true)!;
            Current = (McmBridge)Activator.CreateInstance(reader, nonPublic: true)!;
        }
        catch (Exception ex)
        {
            KbLog.Warn(SettingsDllName + " could not be loaded. Using " + ModInfo.ConfigurationFileName + " instead. Reason: " + ex.GetType().Name + ": " + ex.Message);
        }
    }
}

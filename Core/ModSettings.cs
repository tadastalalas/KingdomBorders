using System;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;
using KingdomBorders.Data;
using KingdomBorders.Diagnostics;

namespace KingdomBorders.Core;

// The only place mod code reads settings from. MCM loaded -> MCM. MCM not loaded -> ModConfiguration.xml.
internal static class ModSettings
{
    private static ModConfiguration _xml = new();
    private static XmlSerializer? _serializer;
    private static McmBridge? _mcm;

    internal static int FadeStartHeight => _mcm != null ? _mcm.FadeStartHeight() : _xml.VisibilitySettings.FadeStartHeight;

    internal static int FullOpacityHeight => _mcm != null ? _mcm.FullOpacityHeight() : _xml.VisibilitySettings.FullOpacityHeight;

    internal static string ToggleBordersHotkey => _mcm != null ? _mcm.ToggleBordersHotkey() : _xml.VisibilitySettings.ToggleBordersHotkey;

    internal static bool OnlyPlayerBorders => _mcm != null ? _mcm.OnlyPlayerBorders() : _xml.VisibilitySettings.OnlyPlayerBorders;

    internal static bool ShowTerritoryTint => _mcm != null ? _mcm.ShowTerritoryTint() : _xml.VisibilitySettings.ShowTerritoryTint;

    internal static float TintOpacity => _mcm != null ? _mcm.TintOpacity() : _xml.VisibilitySettings.TintOpacity;

    internal static bool ShowKingdomLabels => _mcm != null ? _mcm.ShowKingdomLabels() : _xml.VisibilitySettings.ShowKingdomLabels;

    internal static int LabelHeight => _mcm != null ? _mcm.LabelHeight() : _xml.VisibilitySettings.LabelHeight;

    internal static int TownNameplateHideHeight => _mcm != null ? _mcm.TownNameplateHideHeight() : _xml.VisibilitySettings.TownNameplateHideHeight;

    internal static float BorderWidth => _mcm != null ? _mcm.BorderWidth() : _xml.AppearanceSettings.BorderWidth;

    internal static float BorderGap => _mcm != null ? _mcm.BorderGap() : _xml.AppearanceSettings.BorderGap;

    internal static float HeightOffset => _mcm != null ? _mcm.HeightOffset() : _xml.AppearanceSettings.HeightOffset;

    internal static int CornerSmoothing => _mcm != null ? _mcm.CornerSmoothing() : _xml.AppearanceSettings.CornerSmoothing;

    internal static BorderStyle BorderStyle => _mcm != null ? _mcm.BorderStyle() : _xml.AppearanceSettings.BorderStyle;

    internal static bool EmphasizePlayerKingdom => _mcm != null ? _mcm.EmphasizePlayerKingdom() : _xml.AppearanceSettings.EmphasizePlayerKingdom;

    internal static bool HighlightWarBorders => _mcm != null ? _mcm.HighlightWarBorders() : _xml.AppearanceSettings.HighlightWarBorders;

    internal static bool HighlightRecentChanges => _mcm != null ? _mcm.HighlightRecentChanges() : _xml.AppearanceSettings.HighlightRecentChanges;

    internal static int GridResolution => _mcm != null ? _mcm.GridResolution() : _xml.PerformanceSettings.GridResolution;

    internal static bool ShowBordersOnWater => _mcm != null ? _mcm.ShowBordersOnWater() : _xml.ExperimentalSettings.ShowBordersOnWater;

    internal static bool LoggingEnabled => _mcm != null ? _mcm.LoggingEnabled() : _xml.TechnicalSettings.LoggingEnabled;

    private static XmlSerializer Serializer => _serializer ??= new XmlSerializer(typeof(ModConfiguration));

    // Called on every campaign start.
    internal static void Reload()
    {
        _mcm = null;
        _xml = new ModConfiguration();

        if (McmBridge.Current is { } mcm)
        {
            if (mcm.HasSettings())
            {
                _mcm = mcm;
                return;
            }

            KbLog.Warn("MCM is loaded but returned no settings for this mod. Using " + ModInfo.ConfigurationFileName + " instead.");
        }

        _xml = LoadFromFile();
    }

    private static ModConfiguration LoadFromFile()
    {
        string path = Path.Combine(ModInfo.ModuleRoot, ModInfo.ConfigurationFileName);
        ModConfiguration configuration = new();

        if (!File.Exists(path))
        {
            KbLog.Warn(ModInfo.ConfigurationFileName + " was missing. Created it with the default settings.");
            TryWrite(path, configuration);
            return configuration;
        }

        try
        {
            configuration = Read(path);
            if (!HasEverySetting(path, configuration))
            {
                KbLog.Warn(ModInfo.ConfigurationFileName + " had missing settings. Added them with their default values.");
                TryWrite(path, configuration);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or XmlException)
        {
            KbLog.Warn(ModInfo.ConfigurationFileName + " was broken and was replaced with the default settings. Reason: " + (ex.InnerException?.Message ?? ex.Message));
            configuration = new ModConfiguration();
            TryWrite(path, configuration);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            KbLog.Warn(ModInfo.ConfigurationFileName + " could not be opened. Using the default settings. Reason: " + ex.Message);
            configuration = new ModConfiguration();
        }

        // Out-of-range values are corrected in memory only; the file keeps what the player typed.
        configuration.Clamp();
        return configuration;
    }

    private static ModConfiguration Read(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return Serializer.Deserialize(stream) as ModConfiguration ?? new ModConfiguration();
    }

    private static void TryWrite(string path, ModConfiguration configuration)
    {
        try
        {
            XmlWriterSettings writerSettings = new() { Indent = true, Encoding = Encoding.UTF8 };
            using XmlWriter writer = XmlWriter.Create(path, writerSettings);
            Serializer.Serialize(writer, configuration, NoNamespaces());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            KbLog.Warn(ModInfo.ConfigurationFileName + " could not be written. The settings are kept in memory for this session. Reason: " + ex.Message);
        }
    }

    private static bool HasEverySetting(string path, ModConfiguration configuration)
    {
        XDocument complete = new();
        using (XmlWriter writer = complete.CreateWriter())
        {
            Serializer.Serialize(writer, configuration, NoNamespaces());
        }

        XElement? fileRoot = XDocument.Load(path).Root;
        return fileRoot != null && complete.Root != null && ContainsEveryElement(fileRoot, complete.Root);
    }

    private static bool ContainsEveryElement(XElement actual, XElement expected)
    {
        foreach (XElement expectedChild in expected.Elements())
        {
            XElement? actualChild = actual.Element(expectedChild.Name);
            if (actualChild == null || !ContainsEveryElement(actualChild, expectedChild)) return false;
        }

        return true;
    }

    private static XmlSerializerNamespaces NoNamespaces()
    {
        XmlSerializerNamespaces namespaces = new();
        namespaces.Add(string.Empty, string.Empty);
        return namespaces;
    }
}

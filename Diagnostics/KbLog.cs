using System;
using System.Collections.Generic;
using System.IO;
using KingdomBorders.Core;

namespace KingdomBorders.Diagnostics;

// File logger: Modules\KingdomBorders\logs\KingdomBorders_<date>.log
// (ProgramData fallback when the module folder is read-only). Never writes to the screen.
internal static class KbLog
{
    private const string FilePrefix = ModInfo.ModuleId + "_";
    private const string FileDateFormat = "yyyyMMdd";
    private const string FileExtension = ".log";
    private const string FallbackGameFolder = "Mount and Blade II Bannerlord";
    private static readonly object Gate = new();
    private static readonly HashSet<string> WrittenOnce = [];

    // Kept open until the campaign ends: a rebuild writes 10 to 20 lines in one frame, and opening the file for each of them costs time.
    private static StreamWriter? _writer;
    private static bool _disabled;

    // Debug detail: written only when "Logging for debugging" is on.
    internal static void Debug(string message)
    {
        if (ModSettings.LoggingEnabled) Write("DEBUG", message);
    }

    // Problems: always written.
    internal static void Warn(string message) => Write("WARN", message);

    // For problems that would come back with every mesh of a rebuild.
    internal static void WarnOnce(string message)
    {
        lock (Gate)
        {
            if (!WrittenOnce.Add(message)) return;
        }

        Warn(message);
    }

    internal static void Error(string message, Exception? ex = null) => Write("ERROR", ex == null ? message : message + Environment.NewLine + ex);

    // Called when the campaign ends. The next line opens the file again.
    internal static void Close()
    {
        lock (Gate)
        {
            try
            {
                _writer?.Dispose();
            }
            catch (IOException)
            {
                // Every line is flushed at once: nothing is lost.
            }

            _writer = null;
        }
    }

    private static void Write(string level, string message)
    {
        if (_disabled) return;
        lock (Gate)
        {
            try
            {
                _writer ??= Open();
                _writer.WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{level}] {message}");
            }
            catch (Exception)
            {
                _disabled = true; // logging must never take the game down
            }
        }
    }

    private static StreamWriter Open()
    {
        string fileName = FilePrefix + DateTime.Now.ToString(FileDateFormat) + FileExtension;
        try
        {
            return OpenIn(Path.Combine(ModInfo.ModuleRoot, ModInfo.LogFolderName), fileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return OpenIn(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), FallbackGameFolder, ModInfo.LogFolderName), fileName);
        }
    }

    private static StreamWriter OpenIn(string folder, string fileName)
    {
        Directory.CreateDirectory(folder);
        return new StreamWriter(Path.Combine(folder, fileName), append: true) { AutoFlush = true };
    }
}

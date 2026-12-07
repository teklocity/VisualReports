using System.Text.Json;
using Avalonia;
using Avalonia.Styling;

namespace VisualReports.Preview.Avalonia;

/// <summary>Per-user application appearance; never stored in a report definition.</summary>
public enum AppearanceMode
{
    /// <summary>Follow the Windows application appearance.</summary>
    System,
    /// <summary>Always use light interface styling.</summary>
    Light,
    /// <summary>Always use dark interface styling.</summary>
    Dark
}

/// <summary>Shared Designer/Dashboard appearance preferences (not report content).</summary>
public static class AppearancePreferences
{
    private sealed record StoredPreferences(string Appearance);

    private static string FilePath
    {
        get
        {
            // Permit isolated test persistence only in explicitly auto-exiting GUI runs.
            if (Environment.GetEnvironmentVariable("VR_AUTO_EXIT_AFTER_SMOKE") == "1" &&
                Environment.GetEnvironmentVariable("VR_APPEARANCE_PREFS_TEST_PATH") is { } testPath &&
                Path.IsPathFullyQualified(testPath)) return testPath;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TEKlocity", "VisualReports", "appearance.json");
        }
    }

    /// <summary>Invalid or unreadable preferences safely fall back to following Windows.</summary>
    public static AppearanceMode Load() => LoadFrom(FilePath);

    /// <summary>Load from an explicit path for isolated regression tests.</summary>
    public static AppearanceMode LoadFrom(string path)
    {
        try
        {
            if (!File.Exists(path)) return AppearanceMode.System;
            var saved = JsonSerializer.Deserialize<StoredPreferences>(File.ReadAllText(path));
            return Enum.TryParse<AppearanceMode>(saved?.Appearance, ignoreCase: true, out var mode) &&
                Enum.IsDefined(mode) ? mode : AppearanceMode.System;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        { return AppearanceMode.System; }
    }

    /// <summary>Save atomically, reporting errors rather than claiming persistence.</summary>
    public static bool TrySave(AppearanceMode mode, out string error) => TrySaveTo(FilePath, mode, out error);

    /// <summary>Save to an explicit isolated test path.</summary>
    public static bool TrySaveTo(string path, AppearanceMode mode, out string error)
    {
        error = string.Empty;
        if (!Enum.IsDefined(mode)) { error = "Invalid appearance mode."; return false; }
        string? temp = null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(new StoredPreferences(mode.ToString())));
            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            error = ex.Message;
            return false;
        }
        finally
        {
            try { if (temp is not null && File.Exists(temp)) File.Delete(temp); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>Apply appearance to UI only; printed pages and report definitions are unaffected.</summary>
    public static void Apply(Application application, AppearanceMode mode) =>
        application.RequestedThemeVariant = mode switch
        {
            AppearanceMode.Light => ThemeVariant.Light,
            AppearanceMode.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
}

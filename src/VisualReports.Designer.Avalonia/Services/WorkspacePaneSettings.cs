using System.Text.Json;

namespace VisualReports.Designer.Avalonia.Services;

/// <summary>User-local workspace proportions, intentionally not report-definition metadata.</summary>
public static class WorkspacePaneSettings
{
    private sealed record Settings(double OutlineWidth, double InspectorWidth);
    private static string PathName
    {
        get
        {
            // An isolated acceptance-runner override is allowed only when the GUI
            // was explicitly launched for a smoke test. Never expose this switch
            // to regular interactive sessions or overwrite an operator's settings.
            if (Environment.GetEnvironmentVariable("VR_AUTO_EXIT_AFTER_SMOKE") == "1" &&
                Environment.GetEnvironmentVariable("VR_WORKSPACE_PREFS_TEST_PATH") is { } testPath &&
                Path.IsPathFullyQualified(testPath))
                return testPath;
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TEKlocity", "VisualReports", "workspace-panes.json");
        }
    }

    /// <summary>Read user-selected pane widths; invalid/missing values use safe defaults.</summary>
    public static (double Outline, double Inspector) Load()
    {
        try
        {
            if (File.Exists(PathName))
            {
                var settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(PathName));
                if (settings is not null && double.IsFinite(settings.OutlineWidth) &&
                    double.IsFinite(settings.InspectorWidth))
                    return (Math.Clamp(settings.OutlineWidth, 175, 410),
                        Math.Clamp(settings.InspectorWidth, 255, 540));
            }
        }
        catch (Exception) { /* Corrupted preferences must not prevent the designer from starting. */ }
        return (219, 330);
    }

    /// <summary>Remember actual pane widths when the designer closes successfully.</summary>
    public static void Save(double outlineWidth, double inspectorWidth)
    {
        if (!double.IsFinite(outlineWidth) || !double.IsFinite(inspectorWidth)) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);
            var data = JsonSerializer.Serialize(new Settings(
                Math.Clamp(outlineWidth, 175, 410), Math.Clamp(inspectorWidth, 255, 540)));
            var temporary = PathName + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, data);
                File.Move(temporary, PathName, overwrite: true);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        catch (IOException) { /* Preferences are best effort, never a reason to fail closing. */ }
        catch (UnauthorizedAccessException) { }
    }
}

namespace VisualReports.Designer.Avalonia;

/// <summary>
/// Maintains stable product identity independently of source distribution folder names.
/// </summary>
internal static class ProductIdentity
{
    internal const string Name = "Visual Reports";
    internal const string Publisher = "TEKlocity LLC";

    /// <summary>Formats a report window title without embedding release-stage labels.</summary>
    internal static string DocumentTitle(string reportName, bool hasUnsavedChanges)
        => $"{Name} — {reportName}{(hasUnsavedChanges ? " *" : "")}";
}

using System.Windows.Forms;
using VisualReports.Engine;

namespace VisualReports.Preview.WinForms;

/// <summary>Optional native WinForms standalone host for the same embedded Preview control.</summary>
public sealed class ReportPreviewForm : Form
{
    /// <summary>Viewer available to the hosting Windows Forms application.</summary>
    public ReportPreviewControl Preview { get; }

    /// <summary>Construct a native Windows Forms report Preview window.</summary>
    public ReportPreviewForm(ComposedReport report, string title,
        IDisposable? ownedPageStore = null, bool? usesInstalledFonts = null, bool viewOnly = false)
    {
        Preview = new ReportPreviewControl(report, title, ownedPageStore, usesInstalledFonts, viewOnly);
        Text = $"Visual Reports — Print Preview — {title}";
        StartPosition = FormStartPosition.CenterParent;
        Width = 1120;
        Height = 860;
        MinimumSize = new System.Drawing.Size(680, 450);
        AutoScaleMode = AutoScaleMode.Font;
        Controls.Add(Preview);
    }
}

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using VisualReports.Preview.Avalonia;

namespace VisualReports.Designer.Avalonia;

/// <summary>Entry point for the experimental Avalonia authoring and preview shell.</summary>
internal static class Program
{
    [STAThread]
    private static void Main(string[] args) => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    private static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<DesignerApp>().UsePlatformDetect().LogToTrace();
}

/// <summary>Visual Reports desktop application; UI-independent engine is referenced as a library.</summary>
public sealed class DesignerApp : Application
{
    /// <inheritdoc />
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        AppearancePreferences.Apply(this, AppearancePreferences.Load());
    }
    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime)
        {
            var window = new DesignerWindow();
            lifetime.MainWindow = window;
            // CI GUI smoke probes must exit deterministically after recording a result.
            // Never shut down interactive Designer sessions unless explicitly requested.
            void CompleteSmoke()
            {
                if (Environment.GetEnvironmentVariable("VR_AUTO_EXIT_AFTER_SMOKE") == "1")
                    global::Avalonia.Threading.Dispatcher.UIThread.Post(
                        () => { lifetime.Shutdown(); }, global::Avalonia.Threading.DispatcherPriority.Normal);
            }
            // Explicit developer demonstration: open the executed sample in a paginated
            // preview window (not a design-time section preview, and not PDF-only export).
            var requestedPreview = lifetime.Args is { Length: >= 2 } a && a[0] == "--sample-preview" ? a[1] : null;
            if (requestedPreview is not null)
                window.Opened += async (_, _) => await window.OpenSamplePrintPreviewAsync(requestedPreview);
            var sampleId = Environment.GetEnvironmentVariable("VR_GALLERY_SAMPLE");
            if (!string.IsNullOrWhiteSpace(sampleId))
                window.Opened += (_, _) => window.LoadGalleryForDiagnostics(sampleId);
            var publicGallerySmoke = Environment.GetEnvironmentVariable("VR_PUBLIC_DATA_GALLERY_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(publicGallerySmoke))
                window.Opened += (_, _) => global::Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
                {
                    try { File.WriteAllText(publicGallerySmoke, await window.RunPublicDataGalleryUiSmokeAsync()); }
                    catch (Exception ex) { File.WriteAllText(publicGallerySmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                }, global::Avalonia.Threading.DispatcherPriority.Background);
            var fontPreviewSmoke = Environment.GetEnvironmentVariable("VR_FONT_PREVIEW_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(fontPreviewSmoke))
                window.Opened += (_, _) =>
                {
                    try { File.WriteAllText(fontPreviewSmoke, window.RunFontAndPrintPreviewUiSmoke()); }
                    catch (Exception ex) { File.WriteAllText(fontPreviewSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                };
            var fontDialogSmoke = Environment.GetEnvironmentVariable("VR_FONT_DIALOG_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(fontDialogSmoke))
                window.Opened += (_, _) =>
                {
                    try { File.WriteAllText(fontDialogSmoke, window.RunFontDialogUiSmoke()); }
                    catch (Exception ex) { File.WriteAllText(fontDialogSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                };
            var showFontDialog = Environment.GetEnvironmentVariable("VR_SHOW_FONT_DIALOG");
            if (showFontDialog == "1")
                window.Opened += async (_, _) => await window.ShowFontDialogForDiagnosticsAsync();
            else if (showFontDialog == "installed")
                window.Opened += async (_, _) => await window.ShowInstalledFontDialogForDiagnosticsAsync();
            var appearanceSmoke = Environment.GetEnvironmentVariable("VR_APPEARANCE_UI_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(appearanceSmoke))
                window.Opened += (_, _) => global::Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
                {
                    try { File.WriteAllText(appearanceSmoke, await window.RunAppearancePreferencesUiSmokeAsync()); }
                    catch (Exception ex) { File.WriteAllText(appearanceSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                }, global::Avalonia.Threading.DispatcherPriority.Background);
            var propertyGridSmoke = Environment.GetEnvironmentVariable("VR_IDE_PROPERTY_GRID_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(propertyGridSmoke))
                window.Opened += (_, _) =>
                {
                    try { File.WriteAllText(propertyGridSmoke, window.RunIdePropertyGridUiSmoke()); }
                    catch (Exception ex) { File.WriteAllText(propertyGridSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                };
            var deleteSectionSmoke = Environment.GetEnvironmentVariable("VR_DELETE_SECTION_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(deleteSectionSmoke))
                window.Opened += (_, _) => global::Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
                {
                    try { File.WriteAllText(deleteSectionSmoke, await window.RunDeleteSectionUiSmokeAsync()); }
                    catch (Exception ex) { File.WriteAllText(deleteSectionSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                }, global::Avalonia.Threading.DispatcherPriority.Background);
            var deleteFieldSmoke = Environment.GetEnvironmentVariable("VR_DELETE_FIELD_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(deleteFieldSmoke))
                window.Opened += (_, _) => global::Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
                {
                    try { File.WriteAllText(deleteFieldSmoke, await window.RunDeleteFieldUiSmokeAsync()); }
                    catch (Exception ex) { File.WriteAllText(deleteFieldSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                }, global::Avalonia.Threading.DispatcherPriority.Background);
            var commandPolicySmoke = Environment.GetEnvironmentVariable("VR_KEYBOARD_COMMAND_POLICY_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(commandPolicySmoke))
                window.Opened += (_, _) => global::Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
                {
                    try { File.WriteAllText(commandPolicySmoke, await window.RunKeyboardCommandPolicyUiSmokeAsync()); }
                    catch (Exception ex) { File.WriteAllText(commandPolicySmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                }, global::Avalonia.Threading.DispatcherPriority.Background);
            var undoDeleteSmoke = Environment.GetEnvironmentVariable("VR_UNDO_DELETE_ACCELERATOR_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(undoDeleteSmoke))
                window.Opened += (_, _) => global::Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
                {
                    try { File.WriteAllText(undoDeleteSmoke, await window.RunUndoDeleteAcceleratorsUiSmokeAsync()); }
                    catch (Exception ex) { File.WriteAllText(undoDeleteSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                }, global::Avalonia.Threading.DispatcherPriority.Background);
            var switchDeleteSmoke = Environment.GetEnvironmentVariable("VR_SAMPLE_SWITCH_DELETE_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(switchDeleteSmoke))
                window.Opened += (_, _) => global::Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
                {
                    try { File.WriteAllText(switchDeleteSmoke, await window.RunSampleSwitchDeleteFocusUiSmokeAsync()); }
                    catch (Exception ex) { File.WriteAllText(switchDeleteSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                }, global::Avalonia.Threading.DispatcherPriority.Background);
            var outlineSmoke = Environment.GetEnvironmentVariable("VR_OUTLINE_KEYBOARD_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(outlineSmoke))
                window.Opened += (_, _) =>
                {
                    try { File.WriteAllText(outlineSmoke, window.RunOutlineKeyboardUiSmoke()); }
                    catch (Exception ex) { File.WriteAllText(outlineSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                };
            var largeDocumentSmoke = Environment.GetEnvironmentVariable("VR_LARGE_DOCUMENT_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(largeDocumentSmoke))
                window.Opened += (_, _) => global::Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    try { File.WriteAllText(largeDocumentSmoke, window.RunLargeDocumentUiSmoke()); }
                    catch (Exception ex) { File.WriteAllText(largeDocumentSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                }, global::Avalonia.Threading.DispatcherPriority.Background);
            var overflowSmoke = Environment.GetEnvironmentVariable("VR_FIELDS_OVERFLOW_DEMO_OUTPUT");
            if (!string.IsNullOrWhiteSpace(overflowSmoke))
                window.Opened += (_, _) => global::Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    try { File.WriteAllText(overflowSmoke, window.RunFieldsOverflowUiSmoke()); }
                    catch (Exception ex) { File.WriteAllText(overflowSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                }, global::Avalonia.Threading.DispatcherPriority.Background);
            var previewModalSmoke = Environment.GetEnvironmentVariable("VR_PREVIEW_MODELESS_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(previewModalSmoke))
                window.Opened += (_, _) => global::Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
                {
                    try { File.WriteAllText(previewModalSmoke, await window.RunModelessSamplePreviewUiSmokeAsync()); }
                    catch (Exception ex) { File.WriteAllText(previewModalSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                }, global::Avalonia.Threading.DispatcherPriority.Background);
            var lifecycleSmoke = Environment.GetEnvironmentVariable("VR_PREVIEW_LIFECYCLE_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(lifecycleSmoke))
                window.Opened += (_, _) => global::Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    try { File.WriteAllText(lifecycleSmoke, window.RunPreviewLifecycleUiSmoke()); }
                    catch (Exception ex) { File.WriteAllText(lifecycleSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                }, global::Avalonia.Threading.DispatcherPriority.Background);
            var designerToolbarSmoke = Environment.GetEnvironmentVariable("VR_DESIGNER_TOOLBAR_RESPONSIVE_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(designerToolbarSmoke))
                window.Opened += (_, _) => global::Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    try { File.WriteAllText(designerToolbarSmoke, window.RunResponsiveCommandToolbarUiSmoke()); }
                    catch (Exception ex) { File.WriteAllText(designerToolbarSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                }, global::Avalonia.Threading.DispatcherPriority.Background);
            var toolbarSmoke = Environment.GetEnvironmentVariable("VR_PREVIEW_TOOLBAR_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(toolbarSmoke))
                window.Opened += (_, _) => global::Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    try { File.WriteAllText(toolbarSmoke, window.RunPreviewToolbarUiSmoke()); }
                    catch (Exception ex) { File.WriteAllText(toolbarSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                }, global::Avalonia.Threading.DispatcherPriority.Background);
            var previewKeyboardSmoke = Environment.GetEnvironmentVariable("VR_PREVIEW_KEYBOARD_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(previewKeyboardSmoke))
                window.Opened += (_, _) => global::Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    try { File.WriteAllText(previewKeyboardSmoke, window.RunPreviewKeyboardUiSmoke()); }
                    catch (Exception ex) { File.WriteAllText(previewKeyboardSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                }, global::Avalonia.Threading.DispatcherPriority.Background);
            var baselineSmoke = Environment.GetEnvironmentVariable("VR_PDF_BASELINE_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(baselineSmoke))
                window.Opened += (_, _) =>
                {
                    try { File.WriteAllText(baselineSmoke, window.RunStandardFontBaselineUiSmoke()); }
                    catch (Exception ex) { File.WriteAllText(baselineSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                };
            var widthSmoke = Environment.GetEnvironmentVariable("VR_PDF_WIDTH_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(widthSmoke))
                window.Opened += (_, _) =>
                {
                    try { File.WriteAllText(widthSmoke, window.RunStandardFontWidthsUiSmoke(
                        Path.ChangeExtension(widthSmoke, ".tsv"))); }
                    catch (Exception ex) { File.WriteAllText(widthSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                };
            var fieldEditSmoke = Environment.GetEnvironmentVariable("VR_FIELD_EDIT_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(fieldEditSmoke))
                window.Opened += (_, _) => global::Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    try { File.WriteAllText(fieldEditSmoke, window.RunIncrementalFieldEditUiSmoke()); }
                    catch (Exception ex) { File.WriteAllText(fieldEditSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                }, global::Avalonia.Threading.DispatcherPriority.Background);
            var selectionSmoke = Environment.GetEnvironmentVariable("VR_SELECTION_REDRAW_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(selectionSmoke))
                window.Opened += (_, _) => global::Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    try { File.WriteAllText(selectionSmoke, window.RunSelectionRedrawUiSmoke()); }
                    catch (Exception ex) { File.WriteAllText(selectionSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                }, global::Avalonia.Threading.DispatcherPriority.Background);
            var chartBaselineSmoke = Environment.GetEnvironmentVariable("VR_CHART_BASELINE_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(chartBaselineSmoke))
                window.Opened += (_, _) =>
                {
                    try { File.WriteAllText(chartBaselineSmoke, window.RunChartCaptionBaselineUiSmoke()); }
                    catch (Exception ex) { File.WriteAllText(chartBaselineSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                };
            var strokeSmoke = Environment.GetEnvironmentVariable("VR_STROKE_PROPERTIES_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(strokeSmoke))
                window.Opened += (_, _) => global::Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    try { File.WriteAllText(strokeSmoke, window.RunStrokePropertiesUiSmoke()); }
                    catch (Exception ex) { File.WriteAllText(strokeSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                }, global::Avalonia.Threading.DispatcherPriority.Background);
            var workspaceSmoke = Environment.GetEnvironmentVariable("VR_WORKSPACE_PANES_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(workspaceSmoke))
                window.Opened += async (_, _) =>
                {
                    try { File.WriteAllText(workspaceSmoke, await window.RunWorkspacePaneUiSmokeAsync(
                        Environment.GetEnvironmentVariable("VR_WORKSPACE_PANES_PHASE") ?? "seed")); }
                    catch (Exception ex) { File.WriteAllText(workspaceSmoke, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                };
            var diagnosticPath = Environment.GetEnvironmentVariable("VR_DESIGNER_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(diagnosticPath))
                window.Opened += (_, _) =>
                {
                    try { File.WriteAllText(diagnosticPath, window.RunUiSmoke()); }
                    catch (Exception ex) { File.WriteAllText(diagnosticPath, "FAIL: " + ex); }
                    finally { CompleteSmoke(); }
                };
        }
        base.OnFrameworkInitializationCompleted();
    }
}

using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Automation;
using Avalonia.Threading;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using VisualReports.Core;
using VisualReports.Charts;
using VisualReports.Designer.Model;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Rendering.Skia;
using VisualReports.Samples;
using VisualReports.Preview.Avalonia;
using VisualReports.Designer.Avalonia.Properties;
using Avalonia.Media.Imaging;
using SkiaSharp;
using Avalonia.Styling;

namespace VisualReports.Designer.Avalonia;

/// <summary>Isolated GUI test and visual-inspection hooks, not runtime report execution.</summary>
public sealed partial class DesignerWindow
{
    /// <summary>Exercise the actual appearance dialog through its visual controls.
    /// Uses only a test-specific preference path and never updates a report definition.</summary>
    public async Task<string> RunAppearancePreferencesUiSmokeAsync()
    {
        var app = global::Avalonia.Application.Current
            ?? throw new InvalidOperationException("Missing Avalonia Application");
        var definition = _document.Definition;
        var original = AppearancePreferences.Load();
        await VerifyDialogAsync((int)AppearanceMode.Dark, "Cancel appearance preferences", false);
        if (AppearancePreferences.Load() != original)
            throw new InvalidOperationException("Cancel persisted the preview selection.");
        await VerifyDialogAsync((int)AppearanceMode.Dark, "Apply appearance preferences", true);
        if (AppearancePreferences.Load() != AppearanceMode.Dark || ActualThemeVariant != ThemeVariant.Dark)
            throw new InvalidOperationException("Dark mode did not persist/apply.");
        await VerifyDialogAsync((int)AppearanceMode.Light, "Apply appearance preferences", true);
        if (AppearancePreferences.Load() != AppearanceMode.Light || ActualThemeVariant != ThemeVariant.Light)
            throw new InvalidOperationException("Light mode did not persist/apply.");
        await VerifyDialogAsync((int)AppearanceMode.Dark, "Apply appearance preferences", true, restoreDefaults: true);
        if (AppearancePreferences.Load() != AppearanceMode.System)
            throw new InvalidOperationException("System mode did not persist.");
        if (!ReferenceEquals(definition, _document.Definition))
            throw new InvalidOperationException("Theme changed the report definition.");
        return "PASS: Preferences dialog Cancel/Apply/Restore defaults, System/Light/Dark, persistence and unchanged report definition";

        async Task VerifyDialogAsync(int select, string buttonName, bool expectedSave, bool restoreDefaults = false)
        {
            var showing = AppearancePreferencesDialog.ShowAsync(this);
            var lifetime = app.ApplicationLifetime as
                global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime;
            Window? dialog = null;
            for (var attempt = 0; attempt < 80 && dialog is null; attempt++)
            {
                await Task.Delay(20);
                dialog = lifetime?.Windows.FirstOrDefault(w =>
                    w != this && w.Title == "Preferences — Appearance" && w.IsVisible);
            }
            if (dialog is null) throw new InvalidOperationException("Preferences dialog did not open.");
            var picker = dialog.GetVisualDescendants().OfType<ComboBox>().FirstOrDefault()
                ?? throw new InvalidOperationException("Missing appearance picker.");
            picker.SelectedIndex = select;
            await Task.Delay(60);
            if (select == (int)AppearanceMode.Dark && ActualThemeVariant != ThemeVariant.Dark ||
                select == (int)AppearanceMode.Light && ActualThemeVariant != ThemeVariant.Light)
                throw new InvalidOperationException("Live appearance selection did not apply.");
            if (restoreDefaults)
            {
                var restore = dialog.GetVisualDescendants().OfType<Button>().Single(b =>
                    AutomationProperties.GetName(b) == "Restore appearance defaults");
                restore.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (picker.SelectedIndex != (int)AppearanceMode.System)
                    throw new InvalidOperationException("Restore defaults did not select System.");
            }
            var button = dialog.GetVisualDescendants().OfType<Button>().FirstOrDefault(b =>
                AutomationProperties.GetName(b) == buttonName)
                ?? throw new InvalidOperationException("Missing " + buttonName);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (await showing != expectedSave)
                throw new InvalidOperationException("Preferences dialog returned an incorrect save outcome.");
        }
    }

    // Diagnostic-only Win32 queries: do not modify DPI awareness or display settings.
    [DllImport("shcore.dll")]
    private static extern int GetProcessDpiAwareness(IntPtr process, out int awareness);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    /// <summary>Exercise the real Designer preview-launch entry point and ensure it
    /// does not leave the Designer inside another modal wait loop.</summary>
    public async Task<string> RunModelessSamplePreviewUiSmokeAsync()
    {
        // Composition runs asynchronously before the owned Preview is shown.
        // Await that work rather than mistaking an incomplete Task for a modal dialog.
        // A genuine awaited modal ShowDialog would never finish within this timeout.
        var opening = OpenSamplePrintPreviewAsync("overview");
        if (await Task.WhenAny(opening, Task.Delay(TimeSpan.FromSeconds(20))) != opening)
            throw new InvalidOperationException("Sample Preview did not open within 20 seconds (possibly modal or stalled).");
        await opening;
        var lifetime = global::Avalonia.Application.Current?.ApplicationLifetime as
            global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime;
        var previews = lifetime?.Windows.OfType<ReportPreviewWindow>()
            .Where(w => ReferenceEquals(w.Owner, this) && w.IsVisible).ToArray() ?? [];
        if (previews.Length != 1)
            throw new InvalidOperationException($"Expected one modeless owned Preview; found {previews.Length}.");
        previews[0].Close();
        return "PASS: Designer launches one modeless owned Preview, no nested modal wait.";
    }

    /// <summary>
    /// Exercise routed keyboard events from the gallery, Properties, report structure and
    /// Layout preview. Includes a real Ctrl+S local-file roundtrip for valid/invalid edits.
    /// This is GUI automation, not native Windows keyboard, DPI or Narrator acceptance.
    /// </summary>
    public async Task<string> RunKeyboardCommandPolicyUiSmokeAsync()
    {
        var tempFolder = Path.Combine(Path.GetTempPath(), "vr-ux-command-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempFolder);
        var savedPath = Path.Combine(tempFolder, "keyboard.vr.json");
        try
        {
            _tabs.SelectedIndex = 0;
            _document.SelectField("Detail", "Id");
            _pageFirst = false;
            RefreshEverything();
            var original = DefinitionJson.ToJson(_document.Definition);
            File.WriteAllText(savedPath, original);
            _documentFileName = Path.GetFileName(savedPath);
            _documentLocalPath = savedPath;
            _documentLocalFingerprint = System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(original));
            _document.MarkSaved(_document.Definition);

            // Retained selection must never cause object deletion from gallery or
            // Inspector controls that own their own keyboard behavior.
            foreach (var unrelated in new Control[] { _galleryPicker, _inspectorObjectPicker })
            {
                unrelated.RaiseEvent(new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = Key.Delete });
                if (_deletionPromptOpen || DefinitionJson.ToJson(_document.Definition) != original)
                    throw new InvalidOperationException("Delete escaped from an unrelated control.");
            }
            // Clipboard actions in a text editor must not invoke the report clipboard.
            _fieldX.RaiseEvent(new KeyEventArgs { RoutedEvent = KeyDownEvent,
                Key = Key.X, KeyModifiers = KeyModifiers.Control });
            if (DefinitionJson.ToJson(_document.Definition) != original)
                throw new InvalidOperationException("Text editor Ctrl+X modified the report.");

            _fieldX.Text = "not-a-number";
            var invalidSave = new KeyEventArgs { RoutedEvent = KeyDownEvent,
                Key = Key.S, KeyModifiers = KeyModifiers.Control };
            _fieldX.RaiseEvent(invalidSave);
            if (!invalidSave.Handled || !(_status.Text ?? "").Contains("Edit rejected", StringComparison.Ordinal) ||
                File.ReadAllText(savedPath) != original)
                throw new InvalidOperationException("Invalid property Ctrl+S did not safely block persistence.");

            _fieldX.Text = "2.75";
            var validSave = new KeyEventArgs { RoutedEvent = KeyDownEvent,
                Key = Key.S, KeyModifiers = KeyModifiers.Control };
            _fieldX.RaiseEvent(validSave);
            if (!validSave.Handled)
                throw new InvalidOperationException("Ctrl+S was not routed from Properties editor.");
            for (var poll = 0; poll < 100 && File.ReadAllText(savedPath) == original; poll++)
                await Task.Delay(15);
            var persisted = File.ReadAllText(savedPath);
            if (persisted == original || _document.IsModified ||
                DefinitionJson.ToJson(_document.Definition) != persisted)
                throw new InvalidOperationException("Ctrl+S did not save the validated edited report revision.");

            _tabs.SelectedIndex = 1;
            if (_deleteCommand?.IsEnabled != false || _deleteMenuItem?.IsEnabled != false)
                throw new InvalidOperationException("Layout preview did not disable object Delete commands.");
            _fields.RaiseEvent(new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = Key.Delete });
            if (_deletionPromptOpen || File.ReadAllText(savedPath) != persisted)
                throw new InvalidOperationException("Layout preview exposed object deletion.");
            _tabs.SelectedIndex = 0;
            RefreshEverything();
            if (string.IsNullOrWhiteSpace(AutomationProperties.GetName(_fieldX)))
                throw new InvalidOperationException("Property editor lacks an accessible name.");

            var dialogTask = AskUnsavedActionAsync();
            Dispatcher.UIThread.Post(() =>
            {
                var lifetime = global::Avalonia.Application.Current?.ApplicationLifetime as
                    global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime;
                var dialog = lifetime?.Windows.SingleOrDefault(w =>
                    w.Title == "Unsaved report changes" && ReferenceEquals(w.Owner, this) && w.IsVisible);
                if (dialog is null)
                    throw new InvalidOperationException("Unsaved-changes dialog was not visible.");
                var cancel = dialog.GetVisualDescendants().OfType<Button>()
                    .SingleOrDefault(b => string.Equals(b.Content as string, "Cancel", StringComparison.Ordinal));
                if (cancel?.IsDefault != true || cancel.IsCancel != true)
                    throw new InvalidOperationException("Unsaved-changes dialog lacks safe Cancel defaults.");
                dialog.RaiseEvent(new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = Key.Escape });
            }, DispatcherPriority.Background);
            if (await dialogTask != UnsavedAction.Cancel)
                throw new InvalidOperationException("Escape did not cancel the unsaved-changes dialog.");
            return "PASS: routed shortcut focus guard; invalid property Ctrl+S rejected; " +
                "valid Ctrl+S commits and writes the correct revision; Preview Delete disabled; " +
                "property editor accessible name present; unsaved dialog Escape/Cancel safe.";
        }
        finally
        {
            // Smoke runs in an isolated designer process and may leave the document
            // modified; never close a real user's report or touch their source files.
            _documentLocalPath = null;
            _documentLocalFingerprint = null;
            try { Directory.Delete(tempFolder, recursive: true); } catch (IOException) { }
        }
    }

    /// <summary>
    /// Exercise real routed keyboard events for Delete and document Undo/Redo from
    /// section outline, canvas header, Inspector and toolbar (not command calls).
    /// </summary>
    public async Task<string> RunUndoDeleteAcceleratorsUiSmokeAsync()
    {
        _tabs.SelectedIndex = 0;
        _pageFirst = false;
        _document.SelectSection("Detail");
        _document.ClearSelection();
        RefreshEverything();
        var original = DefinitionJson.ToJson(_document.Definition);
        var lifetime = global::Avalonia.Application.Current?.ApplicationLifetime as
            global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime
            ?? throw new InvalidOperationException("GUI lifetime unavailable.");
        if (_deleteCommand?.IsEnabled != true)
            throw new InvalidOperationException("Delete disabled for selected section.");

        void ClickDialog(string action) => Dispatcher.UIThread.Post(() =>
        {
            var modal = lifetime.Windows.SingleOrDefault(w => w.Title == "Delete report section" &&
                ReferenceEquals(w.Owner, this) && w.IsVisible);
            var button = modal?.GetVisualDescendants().OfType<Button>()
                .SingleOrDefault(b => string.Equals(b.Content as string, action, StringComparison.Ordinal));
            if (button is null) throw new InvalidOperationException($"Missing confirmation button: {action}.");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }, DispatcherPriority.Background);
        async Task WaitForClose()
        {
            for (var n = 0; n < 100 && _deletionPromptOpen; n++) await Task.Delay(20);
            if (_deletionPromptOpen) throw new InvalidOperationException("Delete modal did not close.");
        }
        void PressDelete(Control origin)
        {
            var key = new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = Key.Delete };
            origin.RaiseEvent(key);
            if (!key.Handled || !_deletionPromptOpen)
                throw new InvalidOperationException("Delete key was ignored by active section editing context.");
        }
        // Child ListBoxItem often consumes Bubble, so use the actual selected item.
        var item = _sections.GetVisualDescendants().OfType<ListBoxItem>()
            .FirstOrDefault(candidate => candidate.IsSelected);
        PressDelete(item is not null ? (Control)item : _sections);
        ClickDialog("Cancel");
        await WaitForClose();
        if (DefinitionJson.ToJson(_document.Definition) != original)
            throw new InvalidOperationException("Keyboard Delete Cancel changed the report.");

        PressDelete(_sections);
        ClickDialog("Delete Section");
        await WaitForClose();
        var deleted = DefinitionJson.ToJson(_document.Definition);
        if (deleted == original || _document.Definition.Sections.Any(section => section.Name == "Detail"))
            throw new InvalidOperationException("Keyboard Delete failed to remove Detail.");

        var undo = new KeyEventArgs { RoutedEvent = KeyDownEvent,
            Key = Key.Z, KeyModifiers = KeyModifiers.Control };
        _inspectorObjectPicker.RaiseEvent(undo);
        if (!undo.Handled || DefinitionJson.ToJson(_document.Definition) != original)
            throw new InvalidOperationException("Ctrl+Z outside canvas did not restore section.");
        var redo = new KeyEventArgs { RoutedEvent = KeyDownEvent,
            Key = Key.Y, KeyModifiers = KeyModifiers.Control };
        _zoomPicker.RaiseEvent(redo);
        if (!redo.Handled || DefinitionJson.ToJson(_document.Definition) != deleted)
            throw new InvalidOperationException("Ctrl+Y from toolbar did not redelete section.");
        var toolbarUndo = new KeyEventArgs { RoutedEvent = KeyDownEvent,
            Key = Key.Z, KeyModifiers = KeyModifiers.Control };
        (_undoCommand ?? throw new InvalidOperationException("Undo toolbar unavailable."))
            .RaiseEvent(toolbarUndo);
        if (!toolbarUndo.Handled || DefinitionJson.ToJson(_document.Definition) != original)
            throw new InvalidOperationException("Ctrl+Z from toolbar did not restore section.");
        if (!_visibleSectionHeaders.TryGetValue("Detail", out var header))
            throw new InvalidOperationException("Restored canvas section header missing.");
        PressDelete(header);
        ClickDialog("Cancel");
        await WaitForClose();
        var unrelated = new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = Key.Delete };
        _galleryPicker.RaiseEvent(unrelated);
        if (unrelated.Handled || _deletionPromptOpen || DefinitionJson.ToJson(_document.Definition) != original)
            throw new InvalidOperationException("Delete from unrelated control incorrectly targeted section.");
        return "PASS: Delete in Report Structure and canvas; confirmation/cancel; Ctrl+Z/" +
            "Ctrl+Y from Inspector/toolbar; unrelated-control Delete remains isolated.";
    }

    /// <summary>
    /// Regression for the Windows report-switch defect: selecting another sample from
    /// the gallery must transfer real keyboard focus from the Open button/ComboBox to
    /// the newly drawn report section. Delete must work after *each* sample switch.
    /// </summary>
    public async Task<string> RunSampleSwitchDeleteFocusUiSmokeAsync()
    {
        var examples = GallerySamples.Select((sample, index) => (sample, index))
            .Where(entry => entry.sample.Definition.Sections.Count > 1)
            .Take(2).ToArray();
        if (examples.Length != 2)
            throw new InvalidOperationException("Two multi-section samples are required for focus regression.");
        var lifetime = global::Avalonia.Application.Current?.ApplicationLifetime as
            global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime
            ?? throw new InvalidOperationException("GUI lifetime unavailable.");

        foreach (var (sample, index) in examples)
        {
            _galleryPicker.SelectedIndex = index;
            _galleryPicker.Focus(); // Actual reported origin: operator uses sample selector.
            await OpenGallerySampleAsync();
            if (_document.Definition.Name != sample.Definition.Name || _pageFirst ||
                _tabs.SelectedIndex != 0 || _deleteCommand?.IsEnabled != true)
                throw new InvalidOperationException($"Sample '{sample.Id}' was not ready for section Delete.");
            Border? focusedHeader = null;
            for (var trial = 0; trial < 50; trial++)
            {
                if (_visibleSectionHeaders.TryGetValue(_document.SelectedSection, out var header) && header.IsFocused)
                { focusedHeader = header; break; }
                await Task.Delay(20);
            }
            if (focusedHeader is null)
                throw new InvalidOperationException($"Focus remained outside the selected section after opening '{sample.Id}'.");
            var original = DefinitionJson.ToJson(_document.Definition);
            var key = new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = Key.Delete };
            focusedHeader.RaiseEvent(key); // Only an actual focused editor control is eligible.
            if (!key.Handled || !_deletionPromptOpen)
                throw new InvalidOperationException($"Delete did not open confirmation after switching to '{sample.Id}'.");
            var modal = lifetime.Windows.SingleOrDefault(w => w.Title == "Delete report section" &&
                ReferenceEquals(w.Owner, this) && w.IsVisible);
            var cancel = modal?.GetVisualDescendants().OfType<Button>()
                .SingleOrDefault(b => string.Equals(b.Content as string, "Cancel", StringComparison.Ordinal));
            if (cancel is null) throw new InvalidOperationException("Delete confirmation Cancel missing.");
            cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for (var trial = 0; trial < 50 && _deletionPromptOpen; trial++) await Task.Delay(20);
            if (_deletionPromptOpen || DefinitionJson.ToJson(_document.Definition) != original)
                throw new InvalidOperationException("Cancelling section Delete changed the opened sample.");
        }
        return "PASS: focus transfers to active section and Delete opens confirmation after two distinct sample loads.";
    }

    /// <summary>
    /// Exercise the shared Delete command with a selected section, real Cancel/Confirm
    /// buttons, undo/redo, serialization and final-section protection. This is GUI
    /// diagnostic evidence, not native Windows accessibility/DPI signoff.
    /// </summary>
    public async Task<string> RunDeleteSectionUiSmokeAsync()
    {
        _document.SelectSection("Detail"); _document.ClearSelection(); RefreshEverything();
        if (_deleteCommand is not { IsEnabled: true } || _deleteMenuItem is not { IsEnabled: true })
            throw new InvalidOperationException("Shared Delete is not enabled when a section is selected.");
        var original = DefinitionJson.ToJson(_document.Definition);
        var dialogs = global::Avalonia.Application.Current?.ApplicationLifetime as
            global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime;
        if (dialogs is null) throw new InvalidOperationException("GUI lifetime is missing.");

        void PressModalButton(string label)
        {
            global::Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                var dialog = dialogs.Windows.SingleOrDefault(w =>
                    w.Title == "Delete report section" && ReferenceEquals(w.Owner, this) && w.IsVisible);
                var target = dialog?.GetVisualDescendants().OfType<Button>()
                    .FirstOrDefault(b => string.Equals(b.Content as string, label, StringComparison.Ordinal));
                if (target is null) throw new InvalidOperationException($"Expected visible modal button '{label}'.");
                target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }, DispatcherPriority.Background);
        }
        var cancel = ConfirmDeleteSelectionAsync();
        PressModalButton("Cancel");
        await cancel;
        if (DefinitionJson.ToJson(_document.Definition) != original || _document.SelectedSection != "Detail")
            throw new InvalidOperationException("Cancel changed the report definition.");

        var deleting = ConfirmDeleteSelectionAsync();
        PressModalButton("Delete Section");
        await deleting;
        if (_document.Definition.Sections.Count != 2 ||
            _document.SelectedSection != "Footer" ||
            _document.Definition.Sections.Any(s => s.Name == "Detail") ||
            _sections.ItemsSource is not IEnumerable<string> source || source.Contains("Detail"))
            throw new InvalidOperationException("Section Delete did not refresh the report structure.");
        var deleted = DefinitionJson.ToJson(_document.Definition);
        if (DefinitionJson.FromJson(deleted).Sections.Count != 2)
            throw new InvalidOperationException("Saved report retained the removed section.");
        UndoChange();
        if (DefinitionJson.ToJson(_document.Definition) != original ||
            _document.SelectedSection != "Detail" || _document.SelectedFields.Count != 0)
            throw new InvalidOperationException("Undo did not restore the section and selection.");
        RedoChange();
        if (DefinitionJson.ToJson(_document.Definition) != deleted || _document.SelectedSection != "Footer")
            throw new InvalidOperationException("Redo did not reapply section deletion.");

        // Last section cannot be removed by toolbar, Edit menu or keyboard.
        _document.SelectSection("Header"); _document.DeleteActiveSection();
        RefreshEverything();
        if (_deleteCommand.IsEnabled || _deleteMenuItem.IsEnabled || _document.Definition.Sections.Count != 1)
            throw new InvalidOperationException("Final-section Delete should be disabled.");
        return "PASS: shared Delete command for sections; modal Cancel/Confirm, undo/redo, " +
            "serialization and final-section protection.";
    }

    /// <summary>Exercise the same Delete pathway for single and multiple fields.</summary>
    public async Task<string> RunDeleteFieldUiSmokeAsync()
    {
        var dialogs = global::Avalonia.Application.Current?.ApplicationLifetime as
            global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime;
        if (dialogs is null) throw new InvalidOperationException("GUI lifetime is missing.");
        _document.SelectField("Detail", "Id"); RefreshEverything();
        var original = DefinitionJson.ToJson(_document.Definition);
        if (_deleteCommand is not { IsEnabled: true } || _deleteMenuItem is not { IsEnabled: true })
            throw new InvalidOperationException("Shared Delete is not enabled for a selected field.");
        void PressModalButton(string label, bool multiple = false)
        {
            global::Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                var dialog = dialogs.Windows.SingleOrDefault(w =>
                    (multiple ? w.Title == "Delete report fields" : w.Title == "Delete report field") &&
                    ReferenceEquals(w.Owner, this) && w.IsVisible);
                var target = dialog?.GetVisualDescendants().OfType<Button>()
                    .FirstOrDefault(b => string.Equals(b.Content as string, label, StringComparison.Ordinal));
                if (target is null) throw new InvalidOperationException($"Expected field modal button '{label}'.");
                target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }, DispatcherPriority.Background);
        }
        var cancel = ConfirmDeleteSelectionAsync();
        PressModalButton("Cancel");
        await cancel;
        if (DefinitionJson.ToJson(_document.Definition) != original ||
            _document.SoleSelectedField?.Name != "Id")
            throw new InvalidOperationException("Cancel removed or deselected the field.");
        var deleting = ConfirmDeleteSelectionAsync();
        PressModalButton("Delete Field");
        await deleting;
        if (_document.ActiveSection.Fields.Any(f => f.Name == "Id") ||
            _document.SelectedFields.Count != 0)
            throw new InvalidOperationException("Confirmed field deletion failed.");
        var deleted = DefinitionJson.ToJson(_document.Definition);
        UndoChange();
        if (DefinitionJson.ToJson(_document.Definition) != original ||
            _document.SoleSelectedField?.Name != "Id")
            throw new InvalidOperationException("Undo did not restore deleted field and selection.");
        RedoChange();
        if (DefinitionJson.ToJson(_document.Definition) != deleted)
            throw new InvalidOperationException("Redo did not reapply field deletion.");
        UndoChange();
        _document.SelectField("Detail", "Id");
        _document.SelectField("Detail", "Company", true);
        RefreshEverything();
        var multiDelete = ConfirmDeleteSelectionAsync();
        PressModalButton("Delete Fields", multiple: true);
        await multiDelete;
        if (_document.ActiveSection.Fields.Any(f => f.Name is "Id" or "Company"))
            throw new InvalidOperationException("Multi-field Delete did not remove both fields atomically.");
        UndoChange();
        if (DefinitionJson.ToJson(_document.Definition) != original)
            throw new InvalidOperationException("Undo did not restore all multi-selected fields.");
        return "PASS: unified Delete confirmation for one/multiple fields, Cancel, Undo/Redo, and JSON preservation.";
    }

    /// <summary>Open the real Font property dialog for GUI acceptance photography.</summary>
    public async Task ShowFontDialogForDiagnosticsAsync()
    {
        _document.SelectField("Header", "ReportTitle"); RefreshEverything();
        await OpenFontSelectionDialogAsync();
    }

    /// <summary>Show the font picker in the unlocked installed-font mode for GUI acceptance.</summary>
    public async Task ShowInstalledFontDialogForDiagnosticsAsync()
    {
        _document.SelectField("Header", "ReportTitle"); RefreshEverything();
        var font = (TextField)_document.SoleSelectedField!;
        var dialog = new FontSelectionDialog(FontSelection.From(font)) { ShowPdfCompatibility = false };
        _ = dialog.SelectInstalledFontForDiagnostics();
        await dialog.ShowDialog<FontSelection?>(this); // Diagnostic only: no report mutation.
    }

    /// <summary>Verify dialog staging, invalid values, atomic font commits and undo.</summary>
    public string RunFontDialogUiSmoke()
    {
        _document.SelectField("Header", "ReportTitle"); RefreshEverything();
        if (!_propertyGrid.HasDialog("text.font"))
            throw new InvalidOperationException("Font property has no ellipsis dialog action.");
        if (_propertyGrid.HasDialog("page.margins"))
            throw new InvalidOperationException("Margins must not advertise an unimplemented dialog.");
        var initial = (TextField)(_document.SoleSelectedField ??
            throw new InvalidOperationException("Expected sample text field."));
        var preview = new FontSelectionDialog(FontSelection.From(initial));
        if (!PdfFontCompatibility.IsStandard("Helvetica") ||
            !PdfFontCompatibility.IsStandard("Times") ||
            !PdfFontCompatibility.IsStandard("Courier") ||
            PdfFontCompatibility.IsStandard("Arial") ||
            !preview.FamilyDisplayName(StandardFontFamily.Helvetica).Contains("PDF standard", StringComparison.Ordinal))
            throw new InvalidOperationException("The PDF family classifier mislabeled a standard or installed font.");
        if (preview.InstalledFontCount > 0 && preview.InstalledFontsEnabled)
            throw new InvalidOperationException("Installed fonts must be disabled while PDF compatibility is checked.");
        preview.ShowPdfCompatibility = false;
        if (preview.InstalledFontCount > 0)
        {
            if (!preview.InstalledFontsEnabled || !preview.SelectInstalledFontForDiagnostics() ||
                !preview.TrySelection(out var installedChoice) || installedChoice?.FontName is null)
                throw new InvalidOperationException("Unchecking PDF compatibility must enable real installed font choices.");
            if (_document.SoleSelectedField is not TextField unchanged || unchanged != initial)
                throw new InvalidOperationException("Staging an installed font mutated the document before OK.");
            CommitFontSelection(_document.SelectedSection, initial.Name, installedChoice);
            if (_document.SoleSelectedField is not TextField { FontName: { } appliedName } ||
                appliedName != installedChoice.FontName)
                throw new InvalidOperationException("Installed font choice was not committed into the designer model.");
            var saved = DefinitionJson.FromJson(DefinitionJson.ToJson(_document.Definition));
            if (saved.Sections.SelectMany(s => s.Fields).OfType<TextField>()
                .First(t => t.Name == initial.Name).FontName != installedChoice.FontName)
                throw new InvalidOperationException("Installed font was not preserved by definition JSON.");
            var composed = ComposeSample();
            using var output = new MemoryStream();
            using (var metrics = new SkiaMixedTextMetrics()) SkiaPdfWriter.Write(composed, output, metrics);
            if (output.Length < 1000) throw new InvalidOperationException("Installed-font PDF export failed.");
            // Exercise the *real* preview window, its PDF-font proof and comparison toggle.
            var proofWindow = new ReportPreviewWindow(composed, "Font proof smoke");
            if (!proofWindow.HasPdfFontProof || !proofWindow.PdfFontProofEnabled)
                throw new InvalidOperationException("Installed-font report did not enable PDF font proof.");
            proofWindow.Width = 800;
            proofWindow.Height = 620;
            proofWindow.Show(this);
            try
            {
                // A real scroll position must survive switching renderer modes at 200% zoom.
                var zoom = proofWindow.GetVisualDescendants().OfType<ComboBox>()
                    .First(combo => combo.Items.Cast<object>().Any(item => Equals(item, "200%")));
                zoom.SelectedItem = "200%";
                proofWindow.UpdateLayout();
                var viewport = proofWindow.GetVisualDescendants().OfType<ScrollViewer>().First();
                viewport.Offset = new Vector(100, 140);
                var before = viewport.Offset;
                if (before.X < 15 || before.Y < 15)
                    throw new InvalidOperationException($"Could not establish a nonzero zoomed viewport offset ({before}).");
                proofWindow.PdfFontProofEnabled = false;
                if (proofWindow.PdfFontProofEnabled)
                    throw new InvalidOperationException("Cannot disable the comparison proof.");
                if (Math.Abs(viewport.Offset.X - before.X) > .1 || Math.Abs(viewport.Offset.Y - before.Y) > .1)
                    throw new InvalidOperationException("Disabling PDF font proof reset the zoomed scroll position.");
                proofWindow.PdfFontProofEnabled = true;
                if (Math.Abs(viewport.Offset.X - before.X) > .1 || Math.Abs(viewport.Offset.Y - before.Y) > .1)
                    throw new InvalidOperationException("Re-enabling PDF font proof reset the zoomed scroll position.");
                proofWindow.ShowPage(0);
                if (!proofWindow.PdfFontProofEnabled || proofWindow.DisplayedPageNumber != 1)
                    throw new InvalidOperationException("PDF font proof could not be re-enabled or navigated.");
            }
            finally { proofWindow.Close(); }
            UndoChange();
            if (_document.SoleSelectedField is not TextField restoredInstalled || restoredInstalled != initial)
                throw new InvalidOperationException("Undo failed to restore the original installed font choice.");
        }
        if (preview.FamilyDisplayName(StandardFontFamily.Helvetica) != "Helvetica" ||
            preview.FamilyDisplayName(StandardFontFamily.Courier) != "Courier")
            throw new InvalidOperationException("Hiding PDF compatibility changed the family list unexpectedly.");
        preview.ShowPdfCompatibility = true;
        if ((preview.InstalledFontCount > 0 && preview.InstalledFontsEnabled) ||
            !preview.TrySelection(out var restoredSelection) || restoredSelection?.Family != initial.FontFamily)
            throw new InvalidOperationException("Checking PDF compatibility must restore the previous supported font selection.");
        if (!preview.FamilyDisplayName(StandardFontFamily.Times).Contains("PDF standard", StringComparison.Ordinal) ||
            PdfFontCompatibility.Label("Arial", true) != "Arial  (PDF embedding required — not yet verified)")
            throw new InvalidOperationException("PDF annotations are missing or overclaim embedded-font readiness.");
        var proposed = new FontSelection(StandardFontFamily.Courier, 19.5, true, true, false);
        preview.SetSelectionForDiagnostics(proposed);
        if (!preview.TrySelection(out var staged) || staged != proposed || !Equals(_document.SoleSelectedField, initial))
            throw new InvalidOperationException("Dialog staging mutated the field or failed to round trip.");
        preview.SetSelectionForDiagnostics(proposed with { SizePoints = 0 });
        if (preview.TrySelection(out _) || !Equals(_document.SoleSelectedField, initial))
            throw new InvalidOperationException("Invalid size was accepted or edited the document.");
        // Closing the dialog without Commit is equivalent to Cancel: no document transaction.
        preview.Close();
        if (!Equals(_document.SoleSelectedField, initial))
            throw new InvalidOperationException("Closing an uncommitted dialog changed the document.");
        CommitFontSelection(_document.SelectedSection, initial.Name, proposed);
        if (_document.SoleSelectedField is not TextField applied ||
            FontSelection.From(applied) != proposed)
            throw new InvalidOperationException("OK-style font commit failed.");
        UndoChange();
        if (_document.SoleSelectedField is not TextField restored || restored != initial)
            throw new InvalidOperationException("Undo did not restore all font attributes atomically.");
        RedoChange();
        if (_document.SoleSelectedField is not TextField redone || FontSelection.From(redone) != proposed)
            throw new InvalidOperationException("Redo did not restore the complete font setting.");
        UndoChange();
        return "PASS: Font dialog layout, PDF checkbox enabling installed fonts, real report JSON/Skia export, Cancel, atomic Undo/Redo.";
    }

    /// <summary>Exercise IDE property-grid contract against live report edit/undo and selection.</summary>
    public string RunIdePropertyGridUiSmoke()
    {
        _document.SelectField("Header", "ReportTitle"); RefreshEverything();
        if (!_propertyGrid.Categorized || !_propertyGrid.IsPropertyVisible("text.font") ||
            !_propertyGrid.IsPropertyVisible("text.size"))
            throw new InvalidOperationException("The categorized grid failed to expose expandable Font.");
        _propertyGrid.ToggleCompound("text.font");
        if (_propertyGrid.IsPropertyVisible("text.size") || !_propertyGrid.IsPropertyVisible("text.font"))
            throw new InvalidOperationException("Collapsing Font failed to hide its children.");
        _propertyGrid.ToggleCompound("text.font");
        if (!_propertyGrid.IsPropertyVisible("text.family"))
            throw new InvalidOperationException("Expanding Font did not restore the family editor.");
        _propertyGrid.SetCategorized(false);
        if (_propertyGrid.Categorized || !_propertyGrid.IsPropertyVisible("text.bold"))
            throw new InvalidOperationException("Alphabetical view did not expose the font editors.");
        _propertyGrid.SetCategorized(true);
        _propertyGrid.ToggleCategory("Appearance");
        if (_propertyGrid.IsPropertyVisible("text.font") || !_propertyGrid.IsPropertyVisible("field.width"))
            throw new InvalidOperationException("Collapsing Appearance hid another category or retained Font.");
        _propertyGrid.ToggleCategory("Appearance");
        if (!_propertyGrid.IsPropertyVisible("text.font"))
            throw new InvalidOperationException("Appearance category failed to expand.");
        if (!_propertyGrid.IsPropertyVisible("text.size"))
            throw new InvalidOperationException("Font children not visible after category expansion.");
        _fontFamily.SelectedItem = StandardFontFamily.Times;
        if (_document.SoleSelectedField is not TextField { FontFamily: StandardFontFamily.Times })
            throw new InvalidOperationException("Property-grid choice editor did not commit the font.");
        UndoChange();
        if (_document.SoleSelectedField is not TextField { FontFamily: StandardFontFamily.Helvetica })
            throw new InvalidOperationException("Undo failed after editing the nested Font property.");
        _document.SelectSection("Detail"); _document.ClearSelection(); RefreshEverything();
        if (!_propertyGrid.IsPropertyVisible("section.height") || _propertyGrid.IsPropertyVisible("text.font"))
            throw new InvalidOperationException("Properties did not switch to selected section.");
        ShowPageProperties();
        if (!_propertyGrid.IsPropertyVisible("page.margins") || !_propertyGrid.IsPropertyVisible("page.left"))
            throw new InvalidOperationException("Compound page margins were not displayed.");
        _propertyGrid.ToggleCompound("page.margins");
        if (_propertyGrid.IsPropertyVisible("page.left") || !_propertyGrid.IsPropertyVisible("page.width"))
            throw new InvalidOperationException("Margins collapse impacted unrelated page properties.");
        _propertyGrid.ToggleCompound("page.margins");
        PropertyCatalog.Validate(PropertyCatalog.Page);
        PropertyCatalog.Validate(PropertyCatalog.Section);
        PropertyCatalog.Validate(PropertyCatalog.Field.Concat(PropertyCatalog.Text).ToArray());
        try
        {
            PropertyCatalog.Validate([new DesignerProperty("orphan", "Orphan", "Test", PropertyValueKind.String,
                "test", "missing")]);
            throw new InvalidOperationException("Malformed property metadata was not rejected.");
        }
        catch (ArgumentException) { /* A field cannot reference an absent compound parent. */ }
        return "PASS: IDE grid categorized/A-Z, expandable Font/Margins, categories, choice edit/undo, selection, metadata validation.";
    }

    /// <summary>Exercise real Avalonia property editors and the reusable executed-report preview window.</summary>
    public string RunFontAndPrintPreviewUiSmoke()
    {
        _document.SelectField("Header", "ReportTitle"); RefreshEverything();
        if (!_propertyGrid.IsPropertyVisible("text.family") || _fontFamily.SelectedItem is not StandardFontFamily.Helvetica)
            throw new InvalidOperationException("Text field font-family editor not visible/initialized.");
        var previous = (TextField)_document.SoleSelectedField!;
        _fontFamily.SelectedItem = StandardFontFamily.Times;
        if (_document.SoleSelectedField is not TextField { FontFamily: StandardFontFamily.Times })
            throw new InvalidOperationException("Font family selection did not commit to report document.");
        UndoChange();
        if (_document.SoleSelectedField is not TextField { FontFamily: StandardFontFamily.Helvetica })
            throw new InvalidOperationException("Undo did not restore previous font selection.");
        if (previous.Bold && _fieldBold.IsChecked != true)
            throw new InvalidOperationException("Classic font-properties Bold control not synced.");
        var sample = GallerySamples.Single(s => s.Id == "invoice");
        var pages = sample.Run();
        using var stream = new MemoryStream();
        PdfWriter.Write(pages, stream);
        var preview = new ReportPreviewWindow(pages, sample.Title);
        if (preview.PageCount != 3 || preview.DisplayedPageNumber != 1)
            throw new InvalidOperationException("Executed invoice preview must contain three paginated pages.");
        preview.ShowPage(1);
        if (preview.DisplayedPageNumber != 2)
            throw new InvalidOperationException("Preview next-page navigation failed.");
        preview.ShowPage(preview.PageCount - 1);
        if (preview.DisplayedPageNumber != 3)
            throw new InvalidOperationException("Preview last-page navigation failed.");
        preview.Close();
        return $"PASS: real font-family property edit + undo, preview invoice 3 pages, page navigation, {stream.Length} PDF bytes.";
    }

    /// <summary>
    /// Live Avalonia smoke for outline scrolling and routed Space/Enter activation.
    /// Native Windows tab traversal and screen-reader behavior require separate acceptance.
    /// </summary>
    public string RunOutlineKeyboardUiSmoke()
    {
        // UIA names/live statuses are required for keyboard and Narrator journeys.
        // This verifies attached properties only; only Windows can verify Narrator announcements.
        if (AutomationProperties.GetName(_galleryPicker) != "Choose sample report" ||
            AutomationProperties.GetName(_unitPicker) != "Design workspace units" ||
            AutomationProperties.GetName(_zoomPicker) != "Design workspace zoom" ||
            AutomationProperties.GetName(_sections) != "Report section outline" ||
            AutomationProperties.GetName(_fields) != "Fields in selected report section" ||
            AutomationProperties.GetLiveSetting(_status) != AutomationLiveSetting.Polite)
            throw new InvalidOperationException("Designer accessibility navigation metadata was lost.");
        if (_outlineScroll.Content is null ||
            _outlineScroll.VerticalScrollBarVisibility != ScrollBarVisibility.Auto ||
            _fields.MinHeight < 95 || _outlineScroll.Parent is not Grid)
            throw new InvalidOperationException("Outline is not bounded by a scrollable viewport.");
        // Unlike the former nested structure, the scrolling Fields ListBox must be
        // a sibling of the top outline scroll viewer, never its descendant.
        if (_fields.Parent is not Grid container || !ReferenceEquals(_outlineScroll.Parent, container) ||
            _fields.Bounds.Height < 90)
            throw new InvalidOperationException("Fields list does not have its own unclipped viewport.");
        var sectionsSource = _sections.ItemsSource;
        var fieldsSource = _fields.ItemsSource;
        _document.SelectField("Header", "ReportTitle"); RefreshEverything();
        if (!ReferenceEquals(_sections.ItemsSource, sectionsSource) ||
            !ReferenceEquals(_fields.ItemsSource, fieldsSource))
            throw new InvalidOperationException("Selection recreated the ListBoxItems and would discard keyboard focus.");
        var target = _visibleFields["Header\u001fReportDate"];
        if (!target.Focusable || !target.IsTabStop ||
            !KeyboardNavigation.GetIsTabStop(target) || !target.Focus())
            throw new InvalidOperationException("Design field cannot receive standard keyboard Tab focus.");
        target.RaiseEvent(new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = Key.Space });
        if (_document.SelectedSection != "Header" || _document.SoleSelectedField?.Name != "ReportDate" ||
            _document.IsModified)
            throw new InvalidOperationException("Space failed to select the focused field without editing data.");
        var detail = _visibleSectionHeaders["Detail"];
        if (!detail.Focusable || !detail.IsTabStop || !detail.Focus())
            throw new InvalidOperationException("Section header cannot receive keyboard focus.");
        detail.RaiseEvent(new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = Key.Enter });
        if (_document.SelectedSection != "Detail" || _document.SelectedFields.Count != 0)
            throw new InvalidOperationException("Enter failed to activate the focused report section.");
        return $"PASS: independent outline and Fields scroll viewports (fields {_fields.Bounds.Height:0} px), " +
            "focusable field/section tab stops, Space field activation, Enter section activation, no document edit.";
    }

    /// <summary>
    /// Exercise long-session page navigation with real decoded images and ensure a failed
    /// replacement cannot discard the prior page. This is process-local Linux evidence,
    /// not a Windows GPU/GDI handle or long-duration soak certification.
    /// </summary>
    public string RunPreviewLifecycleUiSmoke()
    {
        var image = SampleCatalog.GetSampleImage("demo-portrait")
            ?? throw new InvalidOperationException("Missing built-in picture fixture.");
        var pages = Enumerable.Range(1, 12).Select(number => new ComposedPage(612, 792,
            new DrawOperation[]
            {
                new DrawText($"PAGE {number}", 24, 42, 18),
                new DrawPicture(image, 45, 65, 260, 350),
                new DrawPicture(image, 320, 65, 260, 350),
                new DrawPicture(image, 45, 430, 260, 300)
            })).ToArray();
        var before = System.Diagnostics.Process.GetCurrentProcess().PrivateMemorySize64;
        var window = new ReportPreviewWindow(new ComposedReport(pages), "Page navigation stress");
        window.Show(this);
        try
        {
            for (var index = 0; index < 240; index++)
                window.ShowPage(index % pages.Length);
            if (window.DisplayedPageNumber != 12)
                throw new InvalidOperationException("Repeated picture page navigation lost its place.");
            if (window.DecodedPreviewPicturesForDiagnostics != 1 ||
                window.CachedPreviewPicturesForDiagnostics != 1 ||
                window.ReusedPreviewPicturesForDiagnostics < 240 ||
                window.CachedPreviewPixelsForDiagnostics <= 0)
                throw new InvalidOperationException("Repeated picture pages were decoded repeatedly instead of using bounded shared bitmaps: " +
                    $"decoded={window.DecodedPreviewPicturesForDiagnostics}, " +
                    $"cached={window.CachedPreviewPicturesForDiagnostics}, " +
                    $"reused={window.ReusedPreviewPicturesForDiagnostics}.");
        }
        finally { window.Close(); }
        if (window.CachedPreviewPicturesForDiagnostics != 0 ||
            window.CachedPreviewPixelsForDiagnostics != 0)
            throw new InvalidOperationException("Closing Preview did not dispose the shared bitmap cache.");
        GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
        var deltaBytes = System.Diagnostics.Process.GetCurrentProcess().PrivateMemorySize64 - before;
        // Failed second page: new Bitmap must reject malformed bytes before the first is removed.
        var corrupt = new PictureData(new byte[] { 1, 2, 3, 4 }, "image/png");
        var unsafePage = new ComposedPage(612, 792,
            new DrawOperation[] { new DrawPicture(corrupt, 20, 20, 250, 250) });
        var guarded = new ReportPreviewWindow(new ComposedReport(new[] { pages[0], unsafePage }),
            "Failed-page recovery");
        guarded.Show(this);
        try
        {
            var failed = false;
            try { guarded.ShowPage(1); }
            catch (Exception) { failed = true; }
            if (!failed || guarded.DisplayedPageNumber != 1 ||
                !guarded.GetVisualDescendants().OfType<TextBlock>().Any(label => label.Text == "PAGE 1"))
                throw new InvalidOperationException("Failed picture rendering discarded a previously valid page.");
            var next = guarded.GetVisualDescendants().OfType<Button>()
                .Single(button => Equals(button.Content, "Next ▶"));
            next.RaiseEvent(new RoutedEventArgs { RoutedEvent = Button.ClickEvent });
            if (guarded.DisplayedPageNumber != 1 ||
                !guarded.GetVisualDescendants().OfType<TextBlock>().Any(label =>
                    label.Text?.StartsWith("Unable to display page 2:", StringComparison.Ordinal) == true))
                throw new InvalidOperationException("Preview toolbar did not explain a failed page transition.");
        }
        finally { guarded.Close(); }
        // Distinct pictures beyond the bounded cache must remain page-owned;
        // closing a page must never prematurely dispose a retained shared bitmap.
        using (var budgetCache = new PreviewBitmapCache())
        {
            for (var i = 0; i < PreviewBitmapCache.MaximumEntries + 5; i++)
            {
                using var skBitmap = new SKBitmap(20, 20);
                skBitmap.Erase(new SKColor((byte)(i * 7), (byte)(i * 13), (byte)(i * 19)));
                using var picture = SKImage.FromBitmap(skBitmap);
                using var png = picture.Encode(SKEncodedImageFormat.Png, 100);
                var unique = new PictureData(png.ToArray(), "image/png");
                var frame = PreviewPageCanvas.CreatePage(new ComposedPage(100, 100,
                    new DrawOperation[] { new DrawPicture(unique, 1, 1, 20, 20) }), budgetCache);
                PreviewPageCanvas.DisposePage(frame);
            }
            if (budgetCache.CachedCount != PreviewBitmapCache.MaximumEntries ||
                budgetCache.DecodeCount != PreviewBitmapCache.MaximumEntries + 5 ||
                budgetCache.RetainedPixels > PreviewBitmapCache.MaximumPixels)
                throw new InvalidOperationException("Cross-page cache exceeded its entry/pixel budget, " +
                    $"retained={budgetCache.CachedCount}, decoded={budgetCache.DecodeCount}.");
        }
        // Distinct-image navigation probes the case the repeated-picture test
        // cannot: many new images must not make retained native memory grow
        // unboundedly, and discarded per-page buffers must stay usable while
        // the active page is displayed. Use real encoded PNG inputs and the
        // actual Preview window, not only direct cache unit calls.
        var distinctPages = new List<ComposedPage>();
        for (var i = 0; i < 40; i++)
        {
            using var raw = new SKBitmap(300, 200);
            raw.Erase(new SKColor((byte)(i * 5), (byte)(i * 9), (byte)(i * 13)));
            using var encoded = SKImage.FromBitmap(raw);
            using var png = encoded.Encode(SKEncodedImageFormat.Png, 100);
            var picture = new PictureData(png.ToArray(), "image/png");
            distinctPages.Add(new ComposedPage(612, 792, new DrawOperation[]
            {
                new DrawText($"DISTINCT PAGE {i + 1}", 20, 45, 14),
                new DrawPicture(picture, 50, 70, 300, 200),
                new DrawPicture(picture, 50, 300, 300, 200)
            }));
        }
        var churn = new ReportPreviewWindow(new ComposedReport(distinctPages), "Distinct image soak");
        churn.Show(this);
        long totalDistinctDecodes;
        try
        {
            for (var i = 0; i < 360; i++)
            {
                churn.ShowPage(i % distinctPages.Count);
                if (churn.CachedPreviewPicturesForDiagnostics > PreviewBitmapCache.MaximumEntries ||
                    churn.CachedPreviewPixelsForDiagnostics > PreviewBitmapCache.MaximumPixels)
                    throw new InvalidOperationException("Distinct-page preview exceeded the decoded-image budget.");
            }
            totalDistinctDecodes = churn.DecodedPreviewPicturesForDiagnostics;
            if (totalDistinctDecodes < distinctPages.Count || churn.DisplayedPageNumber != 40)
                throw new InvalidOperationException("Distinct picture pages were not navigated successfully.");
        }
        finally { churn.Close(); }
        if (churn.CachedPreviewPicturesForDiagnostics != 0 || churn.CachedPreviewPixelsForDiagnostics != 0)
            throw new InvalidOperationException("Distinct-picture preview leaked retained cache entries at window close.");
        // A failed page that decodes one valid, previously unseen picture before
        // encountering a corrupt picture must roll back the new cache insertion.
        // A subsequent valid page must decode it afresh, not reuse a disposed image.
        using (var failedPageCache = new PreviewBitmapCache())
        {
            var first = new ComposedPage(612, 792, new DrawOperation[]
            {
                new DrawPicture(image, 10, 10, 100, 100),
                new DrawPicture(corrupt, 150, 10, 100, 100)
            });
            var failed = false;
            try { var frame = PreviewPageCanvas.CreatePage(first, failedPageCache); PreviewPageCanvas.DisposePage(frame); }
            catch (Exception) { failed = true; }
            if (!failed || failedPageCache.CachedCount != 0 || failedPageCache.RetainedPixels != 0 ||
                failedPageCache.DecodeCount != 1)
                throw new InvalidOperationException("Failed page retained a newly decoded picture or corrupted the cache budget.");
            var good = PreviewPageCanvas.CreatePage(new ComposedPage(612, 792,
                new DrawOperation[] { new DrawPicture(image, 10, 10, 100, 100) }), failedPageCache);
            try
            {
                if (failedPageCache.CachedCount != 1 || failedPageCache.DecodeCount != 2 ||
                    failedPageCache.RetainedPixels <= 0)
                    throw new InvalidOperationException("Cache rollback prevented a valid retry from decoding.");
            }
            finally { PreviewPageCanvas.DisposePage(good); }
            var retainedPixels = failedPageCache.RetainedPixels;
            using var skBitmap = new SKBitmap(30, 30);
            skBitmap.Erase(SKColors.GreenYellow);
            using var encodedImage = SKImage.FromBitmap(skBitmap);
            using var png = encodedImage.Encode(SKEncodedImageFormat.Png, 90);
            var secondPicture = new PictureData(png.ToArray(), "image/png");
            // Preserve an already-cached picture used by the currently valid page,
            // but remove the *new* insertion when the subsequent page fails.
            var failedWithExisting = new ComposedPage(612, 792, new DrawOperation[]
            {
                new DrawPicture(image, 10, 10, 90, 90),
                new DrawPicture(secondPicture, 120, 10, 90, 90),
                new DrawPicture(corrupt, 230, 10, 90, 90)
            });
            var failedAgain = false;
            try { var frame = PreviewPageCanvas.CreatePage(failedWithExisting, failedPageCache); PreviewPageCanvas.DisposePage(frame); }
            catch (Exception) { failedAgain = true; }
            if (!failedAgain || failedPageCache.CachedCount != 1 ||
                failedPageCache.RetainedPixels != retainedPixels || failedPageCache.HitCount < 1)
                throw new InvalidOperationException("Failed-page rollback removed a pre-existing cache image or retained a newly decoded image.");
            var finalValid = PreviewPageCanvas.CreatePage(new ComposedPage(612, 792,
                new DrawOperation[] { new DrawPicture(image, 10, 10, 90, 90) }), failedPageCache);
            PreviewPageCanvas.DisposePage(finalValid);
            if (failedPageCache.CachedCount != 1 || failedPageCache.RetainedPixels != retainedPixels)
                throw new InvalidOperationException("Previously cached picture was invalidated by a failed page.");
        }
        // The pixel budget is independent of the entry budget. Two different
        // 3000x3000 pictures fit individually but not together (18M > 16M).
        // The second picture must be page-owned, without evicting the first.
        using (var pixelCache = new PreviewBitmapCache())
        {
            for (var i = 0; i < 2; i++)
            {
                using var skBitmap = new SKBitmap(3000, 3000);
                skBitmap.Erase(i == 0 ? SKColors.CornflowerBlue : SKColors.OrangeRed);
                using var picture = SKImage.FromBitmap(skBitmap);
                using var png = picture.Encode(SKEncodedImageFormat.Png, 80);
                var unique = new PictureData(png.ToArray(), "image/png");
                var frame = PreviewPageCanvas.CreatePage(new ComposedPage(100, 100,
                    new DrawOperation[] { new DrawPicture(unique, 1, 1, 60, 60) }), pixelCache);
                PreviewPageCanvas.DisposePage(frame);
            }
            if (pixelCache.CachedCount != 1 || pixelCache.RetainedPixels != 9_000_000 ||
                pixelCache.DecodeCount != 2 || pixelCache.RetainedPixels > PreviewBitmapCache.MaximumPixels)
                throw new InvalidOperationException("Picture cache failed the independent decoded-pixel budget gate.");
        }
        return $"PASS: 240 reused-image navigations and 360 distinct-image navigations over 40 pages " +
            $"({totalDistinctDecodes} distinct decodes), one shared bitmap decode, " +
            "cross-page reuse, pixel-budget enforcement, cache disposal, failed-page insertion rollback and safe retry; " +
            $"private-memory delta after GC {deltaBytes / 1024.0 / 1024.0:0.0} MiB (observational).";
    }

    /// <summary>Real Avalonia layout verification for the compact Designer command surface.</summary>
    public string RunResponsiveCommandToolbarUiSmoke()
    {
        var toolbar = this.GetVisualDescendants().OfType<Grid>()
            .Single(grid => grid.Name == "DesignerCommandGrid");
        var scrolling = this.GetVisualDescendants().OfType<ScrollViewer>()
            .Single(view => view.Name == "DesignerCommandScroll");
        if (toolbar.Children.Count != 4 ||
            toolbar.Children[1] is not Border align ||
            toolbar.Children[2] is not Border arrange ||
            toolbar.Children[3] is not Border view)
            throw new InvalidOperationException("Responsive toolbar lost its grouped command layout.");
        if (scrolling.Content is not StackPanel strip || strip.Children.Count != 4)
            throw new InvalidOperationException("FILE/EDIT/INSERT/TEXT command groups were changed or removed.");
        // Scope command enumeration to the actual content, not the ScrollViewer's
        // visual tree: its template can realize additional named scrollbar buttons.
        // A scrollbar RepeatButton is not a FILE/EDIT/INSERT/TEXT command.
        Button[] ReadCommands(string phase)
        {
            var groups = strip.Children.Select(group => group.GetVisualDescendants()
                .OfType<Button>().ToArray()).ToArray();
            var found = strip.GetVisualDescendants().OfType<Button>().ToArray();
            var expectedCounts = new[] { 4, 3, 6, 6 };
            if (found.Length != 19 || !groups.Select(group => group.Length).SequenceEqual(expectedCounts) ||
                found.Any(button => string.IsNullOrWhiteSpace(AutomationProperties.GetName(button))) ||
                found.Select(AutomationProperties.GetName).Distinct(StringComparer.Ordinal).Count() != 19)
            {
                var inventory = string.Join(Environment.NewLine, found.Select((button, index) =>
                    $"  [{index}] {button.GetType().Name}; name='{AutomationProperties.GetName(button) ?? "<null>"}'; " +
                    $"parent={button.GetVisualParent()?.GetType().Name ?? "<none>"}; " +
                    $"visible={button.IsVisible}; bounds={button.Bounds}"));
                throw new InvalidOperationException(
                    $"A toolbar command lost its button or UIA accessible name at {phase}. Expected 19 content buttons; " +
                    $"actual={found.Length}; unnamed={found.Count(button => string.IsNullOrWhiteSpace(AutomationProperties.GetName(button)))}; " +
                    $"group counts={string.Join(",", groups.Select(group => group.Length))}; expected=4,3,6,6; " +
                    $"toolbar={toolbar.Bounds}; strip={strip.Bounds}; extent={scrolling.Extent}; viewport={scrolling.Viewport}; " +
                    $"runtime={RuntimeInformation.FrameworkDescription}; OS={RuntimeInformation.OSDescription}." +
                    Environment.NewLine + inventory);
            }
            return found;
        }
        var commands = ReadCommands("initial layout");
        var commandNames = commands.Select(AutomationProperties.GetName).ToArray();
        if (_toolbarPrimaryCaptions.Count != 7 || _toolbarInsertCaptions.Count != 6)
            throw new InvalidOperationException("Toolbar caption inventory does not match 7 primary and 6 insert tools.");
        var originalWidth = Width;
        try
        {
            foreach (var width in new[] { 960d, 1100d, 1280d, 1400d, 1536d, 1920d })
            {
                Width = width;
                UpdateLayout();
                var currentCommands = ReadCommands($"{width} DIP");
                if (!currentCommands.SequenceEqual(commands) ||
                    !currentCommands.Select(AutomationProperties.GetName).SequenceEqual(commandNames))
                    throw new InvalidOperationException($"Toolbar command identity or accessible name changed at {width} DIP.");
                var actual = toolbar.Bounds.Width;
                var stacked = actual < 1400;
                var expectedRow = stacked ? 1 : 0;
                if (Grid.GetRow(align) != expectedRow || Grid.GetRow(arrange) != expectedRow ||
                    Grid.GetRow(view) != expectedRow ||
                    Grid.GetColumnSpan(scrolling) != (stacked ? 4 : 1))
                    throw new InvalidOperationException($"At {width} DIP command groups did not reflow correctly (measured {actual:F0}).");
                if (_toolbarPrimaryCaptions.Any(caption => caption.IsVisible != (actual >= 1190)) ||
                    _toolbarInsertCaptions.Any(caption => caption.IsVisible !=
                        (stacked || actual >= 1780 ||
                         (actual >= 1500 && caption.Text is "Section" or "Shape" or "Picture" or "Chart"))))
                    throw new InvalidOperationException($"Toolbar captions did not respond at {width} DIP.");
                if (scrolling.Extent.Width > scrolling.Viewport.Width + 1.5)
                    throw new InvalidOperationException($"Toolbar still needs horizontal scroll at {width} DIP: " +
                        $"extent={scrolling.Extent.Width:F1}, viewport={scrolling.Viewport.Width:F1}.");
                if (!align.IsVisible || !arrange.IsVisible || !view.IsVisible ||
                    !ReferenceEquals(_gridToggle.Parent, _snapToggle.Parent) ||
                    commands.Any(command => !command.IsVisible))
                    throw new InvalidOperationException($"Toolbar groups or command buttons were hidden at {width} DIP.");
            }
            return "PASS: compact toolbar 960/1100/1280/1400/1536/1920 DIP; " +
                "all commands retained, no horizontal overflow, UIA names and pinned group order preserved.";
        }
        finally
        {
            Width = originalWidth;
            UpdateLayout();
        }
    }

    /// <summary>
    /// Check Preview toolbar visibility at minimum and medium window widths with
    /// real Avalonia layout, including the rightmost PDF and Close buttons. This
    /// guards the Windows 100/125/150% baseline against accidental reintroduction
    /// of a nonwrapping row; OS-specific display-scale acceptance remains open.
    /// </summary>
    public string RunPreviewToolbarUiSmoke()
    {
        var page = new ComposedPage(612, 792, new DrawOperation[]
        {
            new DrawText("Responsive Preview", 42, 72, 17)
        });
        var preview = new ReportPreviewWindow(new ComposedReport(new[] { page }), "Toolbar accessibility");
        preview.Width = 680;
        preview.Height = 540;
        preview.Show(this);
        try
        {
            var toolbar = preview.GetVisualDescendants().OfType<WrapPanel>().Single();
            var requiredButtons = preview.GetVisualDescendants().OfType<Button>()
                .Where(button => Equals(button.Content, "Save PDF…") || Equals(button.Content, "Close"))
                .ToArray();
            if (requiredButtons.Length != 2)
                throw new InvalidOperationException("Preview is missing PDF export or Close control.");
            var printButton = preview.GetVisualDescendants().OfType<Button>()
                .Single(button => Equals(button.Content, "Print…"));
            var currentPageOnly = preview.GetVisualDescendants().OfType<CheckBox>()
                .Single(box => Equals(box.Content, "Current page only"));
            if (AutomationProperties.GetName(printButton) != "Print report to a Windows printer" ||
                printButton.IsEnabled != OperatingSystem.IsWindows() ||
                AutomationProperties.GetName(currentPageOnly) != "Print only current preview page")
                throw new InvalidOperationException("Preview lacks the platform-correct accessible Print action or current-page selection.");
            // Preview also has a printer queue picker. Identify Zoom by its
            // accessibility contract instead of assuming it is the only ComboBox.
            var zoom = preview.GetVisualDescendants().OfType<ComboBox>()
                .Single(box => AutomationProperties.GetName(box) == "Preview zoom");
            if (AutomationProperties.GetName(zoom) != "Preview zoom" ||
                AutomationProperties.GetName(requiredButtons[0]) != "Save executed report as PDF" ||
                AutomationProperties.GetName(requiredButtons[1]) != "Close report preview")
                throw new InvalidOperationException("Preview commands are missing screen-reader accessible names.");
            var wrapped = false;
            foreach (var width in new[] { 680.0, 750.0, 1120.0 })
            {
                preview.Width = width;
                preview.UpdateLayout();
                var children = toolbar.Children.Where(c => c.IsVisible).ToArray();
                foreach (var control in children)
                {
                    var point = control.TranslatePoint(new Point(0, 0), toolbar);
                    if (point is null || control.Bounds.Width <= 0 || control.Bounds.Height <= 0 ||
                        point.Value.X < -1 || point.Value.Y < -1 ||
                        point.Value.X + control.Bounds.Width > toolbar.Bounds.Width + 1 ||
                        point.Value.Y + control.Bounds.Height > toolbar.Bounds.Height + 1)
                        throw new InvalidOperationException($"Preview toolbar control {control.GetType().Name} clipped at {width} DIP: " +
                            $"position={point}, bounds={control.Bounds}, toolbar={toolbar.Bounds}.");
                    if (width == 680 && point.Value.Y > 10) wrapped = true;
                }
                if (requiredButtons.Any(button => !button.IsVisible || !button.Focusable) ||
                    !printButton.IsVisible || !printButton.Focusable || !currentPageOnly.IsVisible)
                    throw new InvalidOperationException("Preview Print/PDF/Close controls are missing or inaccessible.");
            }
            if (!wrapped) throw new InvalidOperationException("Minimum-width Preview did not wrap controls into a second row.");
            return "PASS: Preview toolbar wraps at 680 DIP; all controls fit at 680, 750, 1120 DIP; " +
                "Print/PDF/Close remain visible, accessible and platform-correct; zoom/export/close have UIA names.";
        }
        finally { preview.Close(); }
    }

    /// <summary>
    /// Exercise genuine routed preview keyboard events, dynamic UIA page-number
    /// names, and safe failure recovery without stealing ordinary Page Down scroll.
    /// Native Windows Narrator remains a separate acceptance gate.
    /// </summary>
    public string RunPreviewKeyboardUiSmoke()
    {
        var pages = Enumerable.Range(1, 4).Select(number => new ComposedPage(612, 792,
            new DrawOperation[] { new DrawText($"KEYBOARD PAGE {number}", 24, 46, 16) })).ToArray();
        var preview = new ReportPreviewWindow(new ComposedReport(pages), "Keyboard navigation");
        preview.Width = 740;
        preview.Height = 560;
        // For DPI-only qualification, place the ephemeral Preview on a display
        // configured with the requested scale. The default owned-window placement
        // can otherwise select a 100%-scale primary monitor even when the operator
        // configured another monitor to 125% or 150%. This is test-only behavior;
        // normal user-created Preview placement is not changed.
        var targetScaleText = Environment.GetEnvironmentVariable("VR_DPI_TARGET_RENDER_SCALE");
        if (double.TryParse(targetScaleText, NumberStyles.Float, CultureInfo.InvariantCulture,
            out var targetScale) && targetScale > 0)
        {
            var matchingScreen = Screens.All.FirstOrDefault(screen =>
                Math.Abs(screen.Scaling - targetScale) <= 0.05);
            if (matchingScreen is not null)
            {
                var work = matchingScreen.WorkingArea;
                var widthPx = (int)Math.Round(preview.Width * matchingScreen.Scaling);
                var heightPx = (int)Math.Round(preview.Height * matchingScreen.Scaling);
                preview.WindowStartupLocation = WindowStartupLocation.Manual;
                preview.Position = new PixelPoint(
                    work.X + Math.Max(0, (work.Width - widthPx) / 2),
                    work.Y + Math.Max(0, (work.Height - heightPx) / 2));
            }
        }
        preview.Show(this);
        try
        {
            var label = preview.GetVisualDescendants().OfType<TextBlock>()
                .Single(x => x.Text is not null && x.Text.StartsWith("Page 1 of ", StringComparison.Ordinal));
            var next = preview.GetVisualDescendants().OfType<Button>()
                .Single(x => Equals(x.Content, "Next ▶"));
            if (!next.Focus())
                throw new InvalidOperationException("Preview Next button cannot receive keyboard focus.");
            void Press(Key key, KeyModifiers modifiers, int expectedPage, bool expectedHandled)
            {
                var args = new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = key, KeyModifiers = modifiers };
                next.RaiseEvent(args);
                if (args.Handled != expectedHandled || preview.DisplayedPageNumber != expectedPage ||
                    label.Text != $"Page {expectedPage} of 4" ||
                    AutomationProperties.GetName(label) != $"Report page {expectedPage} of 4")
                    throw new InvalidOperationException($"Preview keyboard {modifiers}+{key} failed: " +
                        $"page={preview.DisplayedPageNumber}, handled={args.Handled}, UIA={AutomationProperties.GetName(label)}.");
            }
            // Bare Page Down must keep the native ScrollViewer behavior.
            Press(Key.PageDown, KeyModifiers.None, 1, false);
            Press(Key.PageDown, KeyModifiers.Alt, 1, false);
            Press(Key.PageDown, KeyModifiers.Control, 2, true);
            Press(Key.End, KeyModifiers.Control, 4, true);
            Press(Key.PageDown, KeyModifiers.Control, 4, true); // no wrap at last page
            Press(Key.PageUp, KeyModifiers.Control, 3, true);
            Press(Key.Home, KeyModifiers.Control, 1, true);
            Press(Key.PageUp, KeyModifiers.Control, 1, true); // no wrap at first page
            // For a real multi-monitor DPI qualification, record both the preview's
            // effective rendering scale and the monitor that actually hosts it.
            // A window can open on a 100% monitor while Windows Display Settings
            // shows 125% for a different monitor. The values must be compared,
            // not silently assumed equivalent.
            var actualScale = preview.RenderScaling;
            var previewScreen = preview.Screens.ScreenFromWindow(preview);
            var monitorScale = previewScreen?.Scaling;
            var processArchitecture = Environment.Is64BitProcess ? "x64" : "x86";
            var processDpiAwareness = "not-Windows";
            var nativeWindowDpi = "unavailable";
            if (OperatingSystem.IsWindows())
            {
                try
                {
                    if (GetProcessDpiAwareness(IntPtr.Zero, out var awareness) == 0)
                        processDpiAwareness = awareness switch
                        {
                            0 => "unaware",
                            1 => "system-aware",
                            2 => "per-monitor-aware",
                            _ => $"unknown-{awareness}"
                        };
                    var handle = preview.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
                    if (handle != IntPtr.Zero)
                        nativeWindowDpi = GetDpiForWindow(handle).ToString(CultureInfo.InvariantCulture);
                }
                catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
                {
                    processDpiAwareness = "native-query-unavailable";
                }
            }
            var availableScales = string.Join(",", preview.Screens.All
                .Select(screen => screen.Scaling.ToString("0.##", CultureInfo.InvariantCulture)));
            var escape = new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = Key.Escape };
            next.RaiseEvent(escape);
            if (!escape.Handled || preview.IsVisible)
                throw new InvalidOperationException("Escape did not close Preview from a focused toolbar button.");
            // Failed navigation through the keyboard must use the same safe UI path
            // as clicking Next: the valid page survives and the feedback is visible.
            var corrupt = new PictureData(new byte[] { 1, 2, 3, 4 }, "image/png");
            var broken = new ComposedPage(612, 792, new DrawOperation[]
            {
                new DrawPicture(corrupt, 20, 20, 50, 50)
            });
            var guarded = new ReportPreviewWindow(new ComposedReport(new[] { pages[0], broken }),
                "Keyboard failure recovery");
            guarded.Show(this);
            try
            {
                var nextOnGuarded = guarded.GetVisualDescendants().OfType<Button>()
                    .Single(x => Equals(x.Content, "Next ▶"));
                if (!nextOnGuarded.Focus()) throw new InvalidOperationException("Guarded Next button is unfocusable.");
                var command = new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = Key.PageDown,
                    KeyModifiers = KeyModifiers.Control };
                nextOnGuarded.RaiseEvent(command);
                if (!command.Handled || guarded.DisplayedPageNumber != 1 ||
                    !guarded.GetVisualDescendants().OfType<TextBlock>().Any(x =>
                        x.Text?.StartsWith("Unable to display page 2:", StringComparison.Ordinal) == true))
                    throw new InvalidOperationException("A corrupt keyboard destination discarded the prior report page.");
            }
            finally { guarded.Close(); }
            return $"PASS: Preview Ctrl+Page Up/Down, Ctrl+Home/End, Escape, unmodified Page Down, " +
                $"boundary handling, corrupt-page recovery, keyboard focus and UIA page announcements; " +
                $"render scale {actualScale.ToString("0.##", CultureInfo.InvariantCulture)}; " +
                $"screen scale {(monitorScale.HasValue ? monitorScale.Value.ToString("0.##", CultureInfo.InvariantCulture) : "unavailable")}; " +
                $"process {processArchitecture}; process DPI awareness {processDpiAwareness}; " +
                $"native Preview window DPI {nativeWindowDpi}; available monitor scales {availableScales}.";
        }
        finally { if (preview.IsVisible) preview.Close(); }
    }

    /// <summary>
    /// Compare portable PDF DrawText baselines with real laid-out Avalonia text for
    /// Helvetica, Times and Courier substitutes, including styled and fractional-size
    /// glyphs. This checks baseline geometry, not glyph outlines or font licensing.
    /// </summary>
    public string RunStandardFontBaselineUiSmoke()
    {
        var styles = new (StandardFontFamily Family, bool Bold, bool Italic, double Size)[]
        {
            (StandardFontFamily.Helvetica, false, false, 10),
            (StandardFontFamily.Helvetica, true, true, 15.5),
            (StandardFontFamily.Times, false, false, 12),
            (StandardFontFamily.Times, true, false, 22),
            (StandardFontFamily.Courier, false, true, 9.5),
            (StandardFontFamily.Courier, true, true, 18)
        };
        var operations = styles.Select((style, index) => (DrawOperation)new DrawText(
            "Abgqy PDF", 17, 50 + index * 40, style.Size,
            style.Bold, style.Italic, style.Family)).ToArray();
        var frame = PreviewPageCanvas.CreatePage(new ComposedPage(400, 360, operations));
        try
        {
            var canvas = frame.Child as Canvas ?? throw new InvalidOperationException("Preview page has no canvas.");
            var labels = canvas.Children.OfType<TextBlock>().ToArray();
            if (labels.Length != styles.Length)
                throw new InvalidOperationException("Not every portable PDF font run reached the preview.");
            var differences = new List<double>();
            for (var index = 0; index < labels.Length; index++)
            {
                var label = labels[index];
                var baseline = label.TextLayout.Baseline;
                var actual = Canvas.GetTop(label) + baseline;
                var expected = ((DrawText)operations[index]).BaselineY;
                if (!double.IsFinite(actual) || Math.Abs(actual - expected) > 0.015)
                    throw new InvalidOperationException(
                        $"{styles[index].Family} baseline mismatch: expected {expected:0.###}, measured {actual:0.###}.");
                differences.Add(Math.Abs(baseline - styles[index].Size));
            }
            if (differences.Max() < 0.1)
                throw new InvalidOperationException("The diagnostic did not exercise a nontrivial font-ascent offset.");
            return $"PASS: {styles.Length} Standard-14 substitute-family text baselines align to " +
                $"PDF coordinates (max legacy offset {differences.Max():0.###} pt); glyph/fallback parity still open.";
        }
        finally { PreviewPageCanvas.DisposePage(frame); }
    }

    /// <summary>
    /// Record real native substitute glyph advances for every portable PDF face.
    /// A PASS means that all runs were measured and evidence saved; it does not
    /// assert the substituted fonts are metrically identical to Standard-14 PDF.
    /// </summary>
    public string RunStandardFontWidthsUiSmoke(string evidencePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(evidencePath);
        var measurements = StandardFontWidthAudit.Measure();
        var dir = Path.GetDirectoryName(Path.GetFullPath(evidencePath));
        if (dir is not null) Directory.CreateDirectory(dir);
        File.WriteAllText(evidencePath, StandardFontWidthAudit.ToTsv(measurements));
        var worst = measurements.OrderByDescending(sample => sample.AbsoluteDriftPercent).First();
        var nontrivial = measurements.Count(sample =>
            Math.Abs(sample.DriftPoints) > 0.5 || sample.AbsoluteDriftPercent > 2);
        var faceCount = measurements.Select(m => (m.Family, m.Bold, m.Italic)).Distinct().Count();
        if (measurements.Count != 96 || faceCount != 12 ||
            measurements.Any(m => m.PreviewWidthDip <= 0 || m.PdfWidthPoints <= 0))
            throw new InvalidOperationException("Font substitution metrics were incomplete or invalid.");
        return $"PASS: measured {measurements.Count} runs across {faceCount} PDF faces; " +
            $"{nontrivial} runs exceeded the 0.5-pt/2%-drift advisory threshold; " +
            $"largest relative drift {worst.AbsoluteDriftPercent:0.00}% " +
            $"({worst.Family}, bold={worst.Bold}, italic={worst.Italic}, size={worst.SizePoints}); " +
            $"substitute advances are not a PDF parity certification. " +
            $"Evidence: {evidencePath}";
    }

    /// <summary>Real Avalonia canvas and Fields-list stress at progressively larger document sizes.</summary>
    /// <remarks>Measures elapsed redraw times but does not treat machine-dependent timings
    /// as a cross-platform performance acceptance or a GPU memory-leak certification.</remarks>
    public string RunLargeDocumentUiSmoke()
    {
        var observations = new List<string>();
        foreach (var count in new[] { 100, 500, 1000 })
        {
            var fields = Enumerable.Range(1, count).Select(i => (IReportField)new TextField(
                $"Stress{i:0000}", new FieldBounds((i % 4) * 115, (i % 22) * 17, 105, 15),
                FontSize: 9, DefaultValue: $"Item {i}")).ToArray();
            var definition = new ReportDefinition("Large canvas stress", new PageSettings(),
                [new SectionDefinition("Detail", 420, fields)]);
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            OpenDocument(definition);
            _galleryCase = null;
            _pageFirst = false;
            RefreshEverything();
            _document.SelectField("Detail", $"Stress{count:0000}");
            RefreshEverything();
            stopwatch.Stop();
            if (_fields.Items.Count != count || _document.SoleSelectedField?.Name != $"Stress{count:0000}")
                throw new InvalidOperationException($"Canvas or outline lost fields at {count} items.");
            if (_surface.Children.Count < count)
                throw new InvalidOperationException($"Canvas failed to render all {count} fields.");
            observations.Add($"{count} fields in {stopwatch.Elapsed.TotalMilliseconds:0} ms");
        }
        return "PASS: live Avalonia canvas redraw and selection: " + string.Join("; ", observations);
    }

    /// <summary>Ensure list/keyboard selection updates use existing live canvas controls,
    /// preserves field focus, does not re-decode pictures, and changes no report contents.</summary>
    public string RunSelectionRedrawUiSmoke()
    {
        const int count = 1000;
        var fields = Enumerable.Range(1, count).Select(i => (IReportField)new TextField(
            $"Select{i:0000}", new FieldBounds((i % 4) * 114, (i % 22) * 18, 105, 15),
            FontSize: 9, DefaultValue: $"Item {i}")).ToArray();
        OpenDocument(new ReportDefinition("Selection-only redraw QA", new PageSettings(),
            [new SectionDefinition("Detail", 440, fields)]));
        _pageFirst = false;
        RefreshEverything();
        var originalField = _visibleFields["Detail\u001fSelect0001"];
        var originalCanvasCount = _surface.Children.Count;
        var originalBitmapCount = _designerPictureCache.Count;
        var previous = string.Empty;
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 1; i <= 100; i++)
        {
            var name = $"Select{(i * 9 % count) + 1:0000}";
            _document.SelectField("Detail", name);
            RefreshSelectionOnly();
            if (_document.SoleSelectedField?.Name != name || _document.IsModified || _document.CanUndo)
                throw new InvalidOperationException("Selection unexpectedly changed the report definition/history.");
            if (!ReferenceEquals(originalField, _visibleFields["Detail\u001fSelect0001"]))
                throw new InvalidOperationException("Selection recreated field controls instead of retaining the canvas.");
            if (_visibleFieldHandles.Count != 1 || !_visibleFieldHandles.ContainsKey("Detail\u001f" + name))
                throw new InvalidOperationException("Resize grips do not follow only the currently selected field.");
            if (!string.IsNullOrEmpty(previous) && previous != name &&
                _visibleFieldHandles.ContainsKey("Detail\u001f" + previous))
                throw new InvalidOperationException("Stale resize grips remain after selection change.");
            if (_surface.Children.Count != originalCanvasCount + 8)
                throw new InvalidOperationException("Selection leaked/removed canvas controls or resize grips.");
            if (_designerPictureCache.Count != originalBitmapCount)
                throw new InvalidOperationException("Selection unnecessarily decoded or released designer pictures.");
            previous = name;
        }
        stopwatch.Stop();
        // Drive the actual ListBox SelectionChanged handler (not only the internal helper).
        _fields.SelectedItem = "Select0020";
        if (_document.SoleSelectedField?.Name != "Select0020" ||
            !ReferenceEquals(originalField, _visibleFields["Detail\u001fSelect0001"]))
            throw new InvalidOperationException("Fields ListBox selection caused a full canvas rebuild.");
        var target = _visibleFields["Detail\u001fSelect0010"];
        if (!target.Focus()) throw new InvalidOperationException("Canvas field lost focus eligibility.");
        target.RaiseEvent(new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = Key.Space });
        if (_document.SoleSelectedField?.Name != "Select0010" || !ReferenceEquals(target, _visibleFields["Detail\u001fSelect0010"]))
            throw new InvalidOperationException("Space activation recreated the focused field or failed selection.");
        if (_document.IsModified || _document.CanUndo)
            throw new InvalidOperationException("Space selection unexpectedly created an undo step.");
        return $"PASS: 100 selection updates across {count} fields, live controls and 8 resize grips preserved, " +
               $"Space activation/focus intact, {stopwatch.Elapsed.TotalMilliseconds:0} ms (Linux observation).";
    }

    /// <summary>Exercise real field geometry/content edits without destroying unrelated
    /// visual controls; structural changes must deliberately trigger a full redraw.</summary>
    public string RunIncrementalFieldEditUiSmoke()
    {
        const int count = 1000;
        var fields = Enumerable.Range(1, count).Select(i => (IReportField)new TextField(
            $"Edit{i:0000}", new FieldBounds((i % 4) * 114, (i % 22) * 18, 105, 15),
            FontSize: 9, DefaultValue: $"Item {i}")).ToArray();
        OpenDocument(new ReportDefinition("Incremental field edit QA", new PageSettings(),
            [new SectionDefinition("Detail", 440, fields)]));
        _galleryCase = null;
        _pageFirst = false;
        RefreshEverything();
        _document.SelectField("Detail", "Edit0003");
        RefreshSelectionOnly();
        var referenceFrame = _visibleFields["Detail\u001fEdit0001"];
        var targetKey = "Detail\u001fEdit0003";
        var targetFrame = _visibleFields[targetKey];
        var originalIndex = _surface.Children.IndexOf(targetFrame);
        var originalCount = _surface.Children.Count;
        if (!targetFrame.Focus()) throw new InvalidOperationException("Edited field is not keyboard-focusable.");
        var moved = (TextField)_document.SoleSelectedField!;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Edit(() => _document.UpdateField(moved with { Bounds = moved.Bounds with { X = moved.Bounds.X + 3 } }, moved.Name),
            "Incremental geometry edit");
        if (!ReferenceEquals(referenceFrame, _visibleFields["Detail\u001fEdit0001"]) ||
            ReferenceEquals(targetFrame, _visibleFields[targetKey]) ||
            _surface.Children.IndexOf(_visibleFields[targetKey]) != originalIndex ||
            _surface.Children.Count != originalCount ||
            _visibleFieldHandles.Count != 1 ||
            !_document.IsModified || !_document.CanUndo)
            throw new InvalidOperationException("Geometry edit reconstructed unrelated fields, lost drawing order, or changed history.");
        var changedFrame = _visibleFields[targetKey];
        if (!changedFrame.IsFocused)
            throw new InvalidOperationException("Edited field lost keyboard focus when its visual was replaced.");
        var text = (TextField)_document.SoleSelectedField!;
        Edit(() => _document.UpdateField(text with { DefaultValue = "Changed without rebuilding 999 peers", FontSize = 11 }, text.Name),
            "Incremental content edit");
        // Text fields now use a Grid so optional border strokes can coexist
        // with the label. Inspect the actual label without assuming the Border
        // has a direct TextBlock child.
        var editedText = (_visibleFields[targetKey].Child as Grid)?.Children.OfType<TextBlock>().FirstOrDefault();
        if (!ReferenceEquals(referenceFrame, _visibleFields["Detail\u001fEdit0001"]) ||
            editedText is not { Text: "Changed without rebuilding 999 peers", FontSize: 11 } ||
            _surface.Children.IndexOf(_visibleFields[targetKey]) != originalIndex ||
            _surface.Children.Count != originalCount)
            throw new InvalidOperationException($"Content edit did not repaint affected field: " +
                $"peer={ReferenceEquals(referenceFrame, _visibleFields["Detail\u001fEdit0001"])}, " +
                $"child={_visibleFields[targetKey].Child?.GetType().Name}, " +
                $"text={editedText?.Text ?? "<null>"}, font={editedText?.FontSize}, " +
                $"index={_surface.Children.IndexOf(_visibleFields[targetKey])}/{originalIndex}, " +
                $"count={_surface.Children.Count}/{originalCount}, " +
                $"model={(_document.SoleSelectedField as TextField)?.DefaultValue}, status={_status.Text}");
        _document.SelectField("Detail", "Edit0004", toggle: true);
        RefreshSelectionOnly();
        var beforeBatchCount = _surface.Children.Count;
        Edit(() => _document.MoveSelected(4, 3), "Move two fields");
        if (!ReferenceEquals(referenceFrame, _visibleFields["Detail\u001fEdit0001"]) ||
            _visibleFieldHandles.Count != 2 || _surface.Children.Count != beforeBatchCount)
            throw new InvalidOperationException("Multi-field movement reconstructed unrelated fields or leaked handles.");
        watch.Stop();
        _document.SelectField("Detail", "Edit0003");
        RefreshSelectionOnly();
        var rename = (TextField)_document.SoleSelectedField!;
        Edit(() => _document.UpdateField(rename with { Name = "RenamedField" }, rename.Name), "Rename must rebuild");
        if (ReferenceEquals(referenceFrame, _visibleFields["Detail\u001fEdit0001"]) ||
            !_visibleFields.ContainsKey("Detail\u001fRenamedField") || _visibleFields.ContainsKey(targetKey))
            throw new InvalidOperationException("Structural rename failed to take the full redraw path.");
        var refreshed = _visibleFields["Detail\u001fEdit0001"];
        Edit(() => _document.UpdateSection(450, false, false), "Section height change");
        if (ReferenceEquals(refreshed, _visibleFields["Detail\u001fEdit0001"]))
            throw new InvalidOperationException("Section geometry change failed to rebuild ruler and section layout.");
        var countBeforeCopy = _surface.Children.Count;
        var peerBeforeCopy = _visibleFields["Detail\u001fEdit0001"];
        Edit(() => _document.CopySelected(), "Copy selected field");
        if (!ReferenceEquals(peerBeforeCopy, _visibleFields["Detail\u001fEdit0001"]) ||
            _surface.Children.Count != countBeforeCopy)
            throw new InvalidOperationException("Clipboard-only command unnecessarily recreated field visuals.");
        UndoChange();
        if (_document.ActiveSection.Height != 440 || !_document.CanRedo)
            throw new InvalidOperationException("Undo after incremental/full redraw did not restore section geometry.");
        RedoChange();
        if (_document.ActiveSection.Height != 450)
            throw new InvalidOperationException("Redo after incremental/full redraw did not restore section geometry.");
        return $"PASS: {count} fields, geometry/content/two-field movement updated only affected controls, " +
            $"focus and drawing order preserved; clipboard no-op, rename, section resize and Undo/Redo passed; " +
            $"{watch.Elapsed.TotalMilliseconds:0} ms (Linux observation).";
    }

    /// <summary>Validate actual Designer chart-label baselines, not font-size approximations.</summary>
    public string RunChartCaptionBaselineUiSmoke()
    {
        var count = 0;
        foreach (var kind in Enum.GetValues<ChartKind>())
        {
            var chart = new ChartField("Chart", new FieldBounds(12, 8, 325, 215), kind, true);
            var captions = ChartLayout.Plan(chart, SampleCatalog.GetSampleChart()).OfType<ChartCaption>().ToArray();
            if (captions.Length == 0) throw new InvalidOperationException($"No caption fixture for {kind}.");
            var visual = DrawChartFieldPlaceholder(chart) as Canvas ??
                throw new InvalidOperationException("Designer did not return chart canvas.");
            var labels = visual.Children.OfType<TextBlock>().ToArray();
            if (labels.Length != captions.Length)
                throw new InvalidOperationException($"Missing Designer chart captions for {kind}.");
            for (var i = 0; i < captions.Length; i++)
            {
                var label = labels[i];
                var coordinate = Canvas.GetTop(label) + label.TextLayout.Baseline + chart.Bounds.Y;
                if (Math.Abs(coordinate - captions[i].BaselineY) > .015)
                    throw new InvalidOperationException($"{kind} caption {i} baseline displaced: " +
                        $"{coordinate:0.000} vs {captions[i].BaselineY:0.000}.");
                count++;
            }
        }
        return $"PASS: {count} Designer captions across all nine chart styles use measured Avalonia baselines.";
    }

    /// <summary>Live overflow case: a long Fields list must scroll inside its own grid row, not an outer pane.</summary>
    public string RunFieldsOverflowUiSmoke()
    {
        var diagnostics = new ReportDefinition("Fields overflow QA", new PageSettings(),
            [new SectionDefinition("Detail", 560, Enumerable.Range(1, 38)
                .Select(i => (IReportField)new TextField($"Field{i:00}", new FieldBounds(8, (i - 1) * 14, 180, 13),
                    FontSize: 9, DefaultValue: $"Field number {i:00}"))
                .ToArray())]);
        OpenDocument(diagnostics);
        _pageFirst = false;
        RefreshEverything();
        if (!ReferenceEquals(_outlineScroll.Parent, _fields.Parent) || _fields.Items.Count != 38)
            throw new InvalidOperationException("Fields and upper navigation must be independent sibling scrolling regions.");
        // Focus a last-row field and prove the control's own scroll viewport brings it into view.
        _document.SelectField("Detail", "Field38");
        RefreshEverything();
        var viewport = _fields.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
        if (viewport is null || viewport.Viewport.Height < 90 || viewport.Extent.Height <= viewport.Viewport.Height)
            throw new InvalidOperationException("Fields list scrollbar is not available at 38 fields.");
        viewport.Offset = new Vector(0, viewport.Extent.Height);
        return $"PASS: 38 fields; independent list viewport {viewport.Viewport.Height:0} px, " +
               $"scroll content {viewport.Extent.Height:0} px, bottom selectable without outer-pane clipping.";
    }

    /// <summary>Load a built-in sample in the live visual editor for a controlled GUI inspection.</summary>
    public void LoadGalleryForDiagnostics(string id)
    {
        var selected = GallerySamples.FirstOrDefault(s => s.Id == id)
            ?? throw new ArgumentException("Unknown gallery sample identifier.", nameof(id));
        _galleryPicker.SelectedItem = selected.Title;
        OpenDocument(selected.Definition);
        _galleryCase = selected;
        _pageFirst = false;
        _tabs.SelectedIndex = 0;
        RefreshEverything();
        _status.Text = $"Gallery inspection: {selected.Title} — runtime image contents are sample-supplied.";
    }

    /// <summary>Run a deterministic in-process interaction check under a native GUI test host.</summary>
    /// <returns>Diagnostic string; the UI must also be inspected separately.</returns>
    public string RunUiSmoke()
    {
        if (Icon is null)
            throw new InvalidOperationException("Visual Reports desktop window icon did not load.");
        if (_undoCommand?.IsEnabled != false || _redoCommand?.IsEnabled != false || _deleteCommand?.IsEnabled != true)
            throw new InvalidOperationException("The initial selected section should offer Delete, but Undo/Redo must be disabled.");
        _document.SelectField("Header", "ReportTitle"); RefreshEverything();
        if (_deleteCommand?.IsEnabled != true)
            throw new InvalidOperationException("Selecting a field did not enable Delete.");
        if (_boldToggle?.IsChecked != true || _underlineToggle?.IsChecked != true)
            throw new InvalidOperationException("Toolbar did not reflect existing bold/underline field definition.");
        _boldToggle.IsChecked = false;
        _boldToggle.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        if ((_document.SoleSelectedField as TextField)?.Bold != false || !_document.CanUndo)
            throw new InvalidOperationException("Bold toolbar action did not update the definition as an undoable edit.");
        UndoChange();
        if ((_document.SoleSelectedField as TextField)?.Bold != true)
            throw new InvalidOperationException("Undo did not restore Bold in the editor.");
        // Drive the same routed click event the actual INSERT/Text toolbar button handles.
        _insertTextCommand?.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        if (_document.ActiveSection.Fields.All(f => !f.Name.Equals("text1", StringComparison.OrdinalIgnoreCase)) || _undoCommand?.IsEnabled != true)
            throw new InvalidOperationException("Insert Text command was not wired to the editor or Undo state.");
        _undoCommand?.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        if (_redoCommand?.IsEnabled != true) throw new InvalidOperationException("Undo did not enable Redo.");
        RefreshEverything();
        var modelNames = _document.ActiveSection.Fields.Select(f => f.Name).ToArray();
        var uiNames = _fields.ItemsSource?.Cast<string>().ToArray() ?? Array.Empty<string>();
        if (!modelNames.SequenceEqual(uiNames))
            throw new InvalidOperationException("Designer UI field list out of sync with model after undo: " + string.Join(",", uiNames));
        if (modelNames.Contains("text1"))
            throw new InvalidOperationException("Undo retained the experimental field in the report definition.");
        // Real Avalonia controls and commands, not model-only calls.
        _document.SelectField("Header", "ReportTitle"); RefreshEverything();
        var handles = _surface.Children.OfType<Border>().Count(b => b.Width == 9 && b.Height == 9);
        if (handles != 8) throw new InvalidOperationException($"Expected eight resize handles, observed {handles}.");
        _document.SelectField("Header", "ReportDate");
        _document.SelectField("Header", "CustomerId", true); RefreshEverything();
        if (_sizeCommands.Count < 2 || !_sizeCommands[0].IsEnabled || _distributionCommands[0].IsEnabled)
            throw new InvalidOperationException("Layout commands have incorrect two-field enablement.");
        _sizeCommands[0].RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        if (_document.ActiveSection.Fields.First(f => f.Name == "CustomerId").Bounds.Width != 80)
            throw new InvalidOperationException("Equal-width toolbar did not modify selected fields.");
        UndoChange();
        if (_document.ActiveSection.Fields.First(f => f.Name == "CustomerId").Bounds.Width != 93)
            throw new InvalidOperationException("Undo did not restore width after toolbar size operation.");
        _document.SelectField("Header", "CompanyName", true); RefreshEverything();
        if (!_distributionCommands[0].IsEnabled)
            throw new InvalidOperationException("Distribute should be enabled for three selected fields.");
        // In-process integration verifies command state, copy/paste and section order.
        _document.SelectField("Header", "ReportTitle"); RefreshEverything();
        if (_copyMenuItem?.IsEnabled != true || _pasteMenuItem?.IsEnabled != false)
            throw new InvalidOperationException("Clipboard menu enablement is incorrect before Copy.");
        CopySelection();
        if (!_document.CanPaste || _pasteMenuItem?.IsEnabled != true)
            throw new InvalidOperationException("Copy action did not enable paste.");
        PasteFields();
        if (_document.SoleSelectedField?.Name != "ReportTitle_Copy")
            throw new InvalidOperationException("Paste command did not select inserted field.");
        UndoChange();
        if (_document.ActiveSection.Fields.Any(f => f.Name == "ReportTitle_Copy"))
            throw new InvalidOperationException("Undo failed to remove pasted field.");
        _document.SelectSection("Detail"); RefreshEverything();
        if (_sectionUpButton?.IsEnabled != true || _sectionDownButton?.IsEnabled != true)
            throw new InvalidOperationException("Section move command enablement is incorrect.");
        _sectionUpButton.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        if (_document.Definition.Sections[0].Name != "Detail" || _sections.ItemsSource?.Cast<string>().First() != "Detail")
            throw new InvalidOperationException("Section order action did not synchronize the outline.");
        UndoChange();
        if (_document.Definition.Sections[0].Name != "Header")
            throw new InvalidOperationException("Undo did not restore section order.");
        _document.SelectSection("Header"); _document.ClearSelection(); RefreshEverything();
        if (SectionCanvasHitTest.Find(_document.Definition.Sections,
            LeftRuler + 100, TopRuler + SectionTitleHeight + 10,
            (_document.Definition.Page.Width - _document.Definition.Page.MarginLeft - _document.Definition.Page.MarginRight), LeftRuler, TopRuler, SectionTitleHeight, SectionGap) != "Header")
            throw new InvalidOperationException("Blank section canvas must map to its section.");
        if (_inspectorObjectPicker.SelectedItem is not InspectorObject { Kind: "Section", Section: "Header" })
            throw new InvalidOperationException("Inspector object selector did not reflect selected section.");
        // Checkbox edits commit immediately and remain undoable; selection itself is not a document mutation.
        var originalKeepTogether = _document.ActiveSection.KeepTogether;
        _keepTogether.IsChecked = !originalKeepTogether;
        if (_document.ActiveSection.KeepTogether == originalKeepTogether || !_document.CanUndo)
            throw new InvalidOperationException("Classic property-grid checkbox failed to commit.");
        UndoChange();
        if (_document.ActiveSection.KeepTogether != originalKeepTogether)
            throw new InvalidOperationException("Classic property-grid checkbox edit could not be undone.");
        _inspectorObjectPicker.SelectedItem = _inspectorObjectPicker.ItemsSource!.Cast<InspectorObject>()
            .First(o => o.Kind == "Field" && o.Section == "Detail" && o.Field == "Company");
        if (_document.SelectedSection != "Detail" || _document.SoleSelectedField?.Name != "Company")
            throw new InvalidOperationException("Classic inspector object picker did not select a field.");
        _inspectorObjectPicker.SelectedItem = _inspectorObjectPicker.ItemsSource!.Cast<InspectorObject>()
            .First(o => o.Kind == "Section" && o.Section == "Header");
        if (_document.SelectedSection != "Header" || _document.SelectedFields.Count != 0)
            throw new InvalidOperationException("Classic inspector object picker did not restore section selection.");
        if (!_propertyGrid.IsPropertyVisible("section.height") || _propertyGrid.IsPropertyVisible("field.x"))
            throw new InvalidOperationException("Section selection did not expose section properties first.");
        _orientationPicker.SelectedItem = "Landscape";
        ApplyPageSetup();
        if (_document.Definition.Page.Width != 792 || _document.Definition.Page.Height != 612)
            throw new InvalidOperationException("Page setup orientation did not update physical page dimensions.");
        UndoChange();
        if (_document.Definition.Page.Width != 612)
            throw new InvalidOperationException("Page setup orientation was not undoable.");
        ShowPageProperties();
        if (!_propertyGrid.IsPropertyVisible("page.width"))
            throw new InvalidOperationException("Page setup action did not expose page properties in the inspector.");
        SetZoom(1.25);
        if (Math.Abs(_surfaceHost.Width - _surface.Width * 1.25) > .01)
            throw new InvalidOperationException("Design zoom did not enlarge viewport extent.");
        SetZoom(1.0);
        _fitWidth = true; ApplyZoom();
        ShowPreview();
        var pageCount = _previewPages.Count;
        if (pageCount < 1) throw new InvalidOperationException("Preview did not create visible page controls.");
        if ((_status.Text ?? "").Contains("FAILED", StringComparison.Ordinal))
            throw new InvalidOperationException(_status.Text);
        // Measurement units are a UI preference; saved page geometry is not mutated.
        var physicalWidth = _document.Definition.Page.Width;
        _unitPicker.SelectedItem = MeasurementUnit.Millimeters;
        if (_document.Definition.Page.Width != physicalWidth ||
            Math.Abs(double.Parse(_pageWidth.Text ?? "0", CultureInfo.InvariantCulture) - 215.9) > .02)
            throw new InvalidOperationException("Metric unit selection mutated physical page geometry.");
        _unitPicker.SelectedItem = MeasurementUnit.Inches;
        var picSample = GallerySamples.Single(s => s.Id == "picture");
        OpenDocument(picSample.Definition); _galleryCase = picSample;
        _galleryPicker.SelectedItem = picSample.Title;
        RefreshEverything(); RenderPreview();
        // The legacy two-picture fixture was replaced by the Northwind employee directory.
        // It prints one synthetic illustration per employee, with multiple pages as needed; the
        // curated offline data has five employees and a full Northwind snapshot has nine.
        // Check the current data-driven result rather than a stale fixed image/page count.
        var employeeReport = ComposeSample();
        var employeePictures = employeeReport.Pages.SelectMany(p => p.Operations)
            .OfType<DrawPicture>().ToArray();
        var expectedEmployees = NorthwindRepository.Current.Data.Employees.Count;
        if (expectedEmployees < 1 || employeePictures.Length != expectedEmployees ||
            employeePictures.Any(p => p.Data.Content.Length == 0) ||
            _previewPages.Count != employeeReport.Pages.Count ||
            employeeReport.Pages.Count == 0 ||
            (_status.Text ?? "").Contains("FAILED", StringComparison.Ordinal))
            throw new InvalidOperationException(
                $"Northwind employee Preview mismatch: expected {expectedEmployees} illustrated employees; " +
                $"composed {employeePictures.Length} across {employeeReport.Pages.Count} page(s), " +
                $"displayed {_previewPages.Count} page(s). Status: {_status.Text}");
        // Keep Grid and Snap together in the top toolbar;
        // section resize labels must remain left-anchored, vertically centered and readable.
        if (_gridToggle.Parent is not StackPanel viewButtons ||
            !ReferenceEquals(_snapToggle.Parent, viewButtons))
            throw new InvalidOperationException("Grid/Snap are no longer grouped in the top toolbar.");
        if (viewButtons.Parent is not StackPanel viewGroup ||
            !viewGroup.Children.OfType<TextBlock>().Any(b => b.Text == "VIEW"))
            throw new InvalidOperationException("The Grid/Snap VIEW toolbar group is missing.");
        if (viewGroup.Parent is not Border pinnedView ||
            pinnedView.Parent is not Grid commandLayout ||
            commandLayout.Children.Count < 4 ||
            Grid.GetColumn(pinnedView) != Grid.GetColumn(commandLayout.Children[2]) + 1 ||
            commandLayout.Children[1] is not Border alignPinned ||
            commandLayout.Children[2] is not Border arrangePinned ||
            !((alignPinned.Child as StackPanel)?.Children.OfType<TextBlock>().Any(t => t.Text == "ALIGN") ?? false) ||
            !((arrangePinned.Child as StackPanel)?.Children.OfType<TextBlock>().Any(t => t.Text == "ARRANGE") ?? false))
            throw new InvalidOperationException("ALIGN/ARRANGE must remain adjacent and visible beside VIEW.");
        var resizeLabels = _surface.Children.OfType<Border>()
            .Select(b => b.Child).OfType<TextBlock>()
            .Where(b => (b.Text ?? "").StartsWith("↕  Drag to resize", StringComparison.Ordinal)).ToArray();
        if (resizeLabels.Length != _document.Definition.Sections.Count ||
            resizeLabels.Any(b => b.HorizontalAlignment != HorizontalAlignment.Stretch ||
                b.VerticalAlignment != VerticalAlignment.Center || b.FontSize < 11 ||
                b.TextTrimming != TextTrimming.CharacterEllipsis))
            throw new InvalidOperationException("Section resize description is clipped, right-anchored, or missing.");
        var charts = GallerySamples.Single(s => s.Id == "charts");
        OpenDocument(charts.Definition); _galleryCase = charts;
        _galleryPicker.SelectedItem = charts.Title;
        _document.SelectField("Pie", "RevenuePie");
        RefreshEverything(); RenderPreview();
        var vector = ComposeSample().Pages.SelectMany(p => p.Operations).ToArray();
        if (vector.OfType<DrawFilledPolygon>().Count() < 4 || vector.OfType<DrawFilledRectangle>().Count() < 4 ||
            _previewPages.Count != 1 || (_status.Text ?? "").Contains("FAILED", StringComparison.Ordinal))
            throw new InvalidOperationException("Chart gallery failed to compose/display vector bar and pie graphics.");
        // The Designer and Dashboard share SampleCatalog. Verify that both new
        // chart showcases remain selectable, editable and actually executable.
        foreach (var (id, count, pages) in new[] {
            ("chart-showcase", 9, 3), ("chart-multi-series", 6, 2) })
        {
            var item = GallerySamples.Single(s => s.Id == id);
            OpenDocument(item.Definition); _galleryCase = item;
            _galleryPicker.SelectedItem = item.Title;
            RefreshEverything(); RenderPreview();
            if (_document.Definition.Sections.SelectMany(section => section.Fields)
                    .OfType<ChartField>().Count() != count ||
                ComposeSample().Pages.Count != pages || _previewPages.Count != pages)
                throw new InvalidOperationException($"{id}: Designer chart gallery/Preview integration failed.");
        }
        return $"PASS: UI toolbar/resize labels, native pictures, all chart showcases and gallery vector preview; {_status.Text}";
    }

    /// <summary>Exercise real gallery selection, layout and both preview paths using the frozen public data.</summary>
    public async Task<string> RunPublicDataGalleryUiSmokeAsync()
    {
        if (_galleryPicker.Items.Count != SampleCatalog.All.Count + PublicDataShowcase.All.Count ||
            !GallerySamples.Take(SampleCatalog.All.Count).SequenceEqual(SampleCatalog.All))
            throw new InvalidOperationException("Gallery membership or original order changed.");
        var lifetime = global::Avalonia.Application.Current?.ApplicationLifetime as
            global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime
            ?? throw new InvalidOperationException("GUI lifetime unavailable.");
        foreach (var (id, expectedPages) in new[] { ("public-microsoft", 6), ("public-economy", 4) })
        {
            var sample = PublicDataShowcase.All.Single(s => s.Id == id);
            _galleryPicker.SelectedItem = sample.Title;
            if (_galleryPicker.SelectedIndex < 0) throw new InvalidOperationException("Missing gallery item: " + id);
            await OpenGallerySampleAsync();
            if (!ReferenceEquals(_galleryCase, sample) || DefinitionJson.ToJson(_document.Definition) != DefinitionJson.ToJson(sample.Definition))
                throw new InvalidOperationException("Wrong gallery definition: " + id);
            ShowPreview();
            if (_previewPages.Count != expectedPages || !PdfWriter.ToBytes(ComposeSample()).SequenceEqual(PdfWriter.ToBytes(sample.Run())))
                throw new InvalidOperationException("Incorrect Designer preview output: " + id + " " + _status.Text);
            await OpenSamplePrintPreviewAsync();
            var preview = lifetime.Windows.OfType<ReportPreviewWindow>().SingleOrDefault(w => ReferenceEquals(w.Owner, this) && w.IsVisible);
            if (preview is null || !(_status.Text ?? "").Contains($"{expectedPages} page(s)"))
                throw new InvalidOperationException("Standalone preview did not open: " + id + " " + _status.Text);
            preview.Close();
        }
        return "PASS: both public-data gallery items open editable layouts, compose identical PDFs (6/4 pages), and launch owned standalone preview; original order preserved.";
    }

}

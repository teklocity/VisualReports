using Avalonia.Platform.Storage;
using System.Security.Cryptography;
using System.Text;
using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Rendering.Skia;
using VisualReports.Samples;

namespace VisualReports.Designer.Avalonia;

/// <summary>Document lifecycle and output actions; a separate concern from canvas input and layout.</summary>
public sealed partial class DesignerWindow
{
    private async Task OpenGallerySampleAsync()
    {
        if (!await ConfirmContinueAsync()) return;
        var selected = GallerySamples.ElementAtOrDefault(Math.Max(0, _galleryPicker.SelectedIndex));
        if (selected is null) return;
        OpenDocument(selected.Definition);
        _galleryCase = selected;
        _documentFileName = null;
        _documentLocalPath = null;
        _pageFirst = false;
        _tabs.SelectedIndex = 0;
        RefreshEverything();
        // A gallery ComboBox/Open button retains keyboard focus after a document switch.
        // Transfer it to the selected report section only after the new canvas is loaded,
        // otherwise Delete appears to stop working even though the section is selected.
        FocusActiveSectionAfterDocumentOpen();
        _status.Text = $"Opened {selected.Title} - a runnable, developer-directed sample. Save a copy to retain edits." +
            (selected.Id.StartsWith("public-", StringComparison.Ordinal) ? " Run sample preview for actual data; design chart values are illustrative." : "");
    }

    private async Task NewDefinitionAsync()
    {
        if (!await ConfirmContinueAsync()) return;
        OpenDocument(new ReportDefinition("Untitled report", new PageSettings(),
        [new SectionDefinition("Detail", 100, [])]));
        _documentFileName = null;
        _documentLocalPath = null;
        _galleryCase = null;
        _pageFirst = false;
        _tabs.SelectedIndex = 0;
        RefreshEverything();
        FocusActiveSectionAfterDocumentOpen();
        _status.Text = "New report ready. Add sections and fields; save a definition when ready.";
    }

    private async Task OpenDefinitionAsync()
    {
        if (!await ConfirmContinueAsync()) return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            { Title = "Open Visual Reports definition", AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("Visual Reports JSON") { Patterns = ["*.vr.json", "*.json"] }] });
            var file = files.FirstOrDefault(); if (file is null) return;
            // Hash the exact bytes parsed (including any BOM); a second disk read could
            // fingerprint an externally changed revision that we did not actually load.
            await using var stream = await file.OpenReadAsync();
            using var encoded = new MemoryStream();
            await stream.CopyToAsync(encoded);
            var openedBytes = encoded.ToArray();
            using var reader = new StreamReader(new MemoryStream(openedBytes), Encoding.UTF8,
                detectEncodingFromByteOrderMarks: true);
            var validated = DefinitionJson.FromJson(await reader.ReadToEndAsync());
            OpenDocument(validated);
            _galleryCase = null;
            _documentFileName = file.Name;
            _documentLocalPath = file.Path.IsFile ? file.Path.LocalPath : null;
            _documentLocalFingerprint = _documentLocalPath is null ? null : SHA256.HashData(openedBytes);
            _pageFirst = false; // Page Properties from the previous report must not block section Delete.
            _tabs.SelectedIndex = 0;
            RefreshEverything();
            FocusActiveSectionAfterDocumentOpen();
            _status.Text = $"Opened '{_documentFileName}'.";
        }
        catch (Exception ex) { _status.Text = $"Open blocked: {ex.Message}"; }
    }

    private async Task<bool> SaveDefinitionAsync(bool forceAs = false)
    {
        // A failed LostFocus property commit must not be followed by a toolbar/menu
        // Save that silently persists the earlier valid revision instead of the typed value.
        if (_unresolvedPropertyValidationError)
        {
            _status.Text = "Save blocked: correct or reapply the rejected property value first.";
            return false;
        }
        try
        {
            // Freeze the exact immutable revision before any asynchronous picker or I/O.
            // Later edits remain unsaved even when this earlier revision commits successfully.
            var revision = _document.Definition;
            var epoch = _documentEpoch;
            var bytes = System.Text.Encoding.UTF8.GetBytes(DefinitionJson.ToJson(revision));
            if (!forceAs && _documentLocalPath is { } savedPath)
            {
                if (_documentLocalFingerprint is not { } expectedFingerprint)
                    throw new IOException("Saved report version is unknown. Use Save As to avoid overwriting external changes.");
                await LocalAtomicFile.WriteBytesIfUnchangedAsync(savedPath, bytes, expectedFingerprint);
                if (epoch != _documentEpoch)
                {
                    _status.Text = "An earlier report finished saving; current report was not marked saved.";
                    return false;
                }
                _documentLocalFingerprint = SHA256.HashData(bytes);
                _document.MarkSaved(revision);
                RefreshEverything();
                _status.Text = _document.IsModified
                    ? $"Saved an earlier revision to '{_documentFileName}'; newer edits remain unsaved."
                    : $"Saved '{_documentFileName}'.";
                return !_document.IsModified;
            }
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            { Title = forceAs ? "Save Visual Reports definition as" : "Save Visual Reports definition",
                SuggestedFileName = _documentFileName ?? "report.vr.json", DefaultExtension = "json",
                FileTypeChoices = [new FilePickerFileType("Visual Reports JSON") { Patterns = ["*.vr.json", "*.json"] }] });
            if (file is null) return false;
            if (epoch != _documentEpoch)
            {
                _status.Text = "Document changed during Save As; canceled outdated write.";
                return false;
            }
            var localPath = file.Path.IsFile ? file.Path.LocalPath : null;
            if (localPath is not null)
                await LocalAtomicFile.WriteBytesAsync(localPath, bytes);
            else
            {
                // Nonlocal storage providers expose only a stream, not an atomic rename operation.
                await using var stream = await file.OpenWriteAsync();
                if (stream.CanSeek) stream.SetLength(0);
                await stream.WriteAsync(bytes);
                await stream.FlushAsync();
            }
            if (epoch != _documentEpoch)
            {
                _status.Text = "An earlier report finished saving; current report was not marked saved.";
                return false;
            }
            _document.MarkSaved(revision);
            _documentFileName = file.Name;
            _documentLocalPath = localPath;
            _documentLocalFingerprint = localPath is null ? null : SHA256.HashData(bytes);
            RefreshEverything();
            _status.Text = _document.IsModified
                ? $"Saved an earlier revision to '{_documentFileName}'; newer edits remain unsaved."
                : $"Saved '{_documentFileName}'.";
            return !_document.IsModified;
        }
        catch (Exception ex) { _status.Text = $"Save blocked: {ex.Message}"; return false; }
    }

    private async Task ExportAsync()
    {
        try
        {
            // Precompose and encode before touching an existing destination. This is a
            // design-time layout proof, not an application-executed report.
            var composed = ComposeSample();
            var fontAware = _document.Definition.Sections.SelectMany(s => s.Fields).OfType<TextField>()
                .Any(t => t.FontName is not null);
            // For local files, write directly to the temporary sibling and commit
            // only after the full PDF has succeeded. There is no extra PDF byte[]
            // or intermediate write to the final destination. Nonlocal providers
            // do not offer atomic rename, so encode before opening their stream.
            void WritePdf(Stream destination)
            {
                if (fontAware)
                {
                    using var metrics = new SkiaMixedTextMetrics();
                    SkiaPdfWriter.Write(composed, destination, metrics);
                }
                else PdfWriter.Write(composed, destination);
            }
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            { Title = "Export layout proof PDF (not executed application output)", SuggestedFileName = "visual-report-layout-proof.pdf", DefaultExtension = "pdf",
                FileTypeChoices = [new FilePickerFileType("PDF document") { Patterns = ["*.pdf"] }] });
            if (file is null) return;
            if (file.Path.IsFile)
                await LocalAtomicFile.WriteAsync(file.Path.LocalPath, stream =>
                {
                    WritePdf(stream);
                    return Task.CompletedTask;
                });
            else
            {
                using var encoded = new MemoryStream();
                WritePdf(encoded); // Validation and encoding before touching nonlocal storage.
                await using var stream = await file.OpenWriteAsync();
                if (stream.CanSeek) stream.SetLength(0);
                encoded.Position = 0;
                await encoded.CopyToAsync(stream);
                await stream.FlushAsync();
            }
            _status.Text = $"Exported {composed.Pages.Count} layout-proof page(s) to PDF (not runtime data).";
        }
        catch (Exception ex) { _status.Text = $"PDF blocked: {ex.Message}"; }
    }

}

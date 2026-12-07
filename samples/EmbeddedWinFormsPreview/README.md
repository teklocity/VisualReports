# Embedded Visual Reports Preview in native WinForms — private candidate

This is a separate .NET 10 Windows Forms host, **not an Avalonia host** and **not Archy**. It demonstrates embedding the proposed native `VisualReports.Preview.WinForms.ReportPreviewControl` in a `Panel`, report replacement, view-only mode, and an optional native standalone `ReportPreviewForm` using the existing `VisualReports.Samples.SampleCatalog`.

**Qualification:** no actual Windows compile or GUI run yet. Current Linux SDK cannot resolve `Microsoft.WindowsDesktop.App.Ref`. Do not label this sample PASS or publish it before full Windows build, QA and owner acceptance. See the root `README-NATIVE-WINFORMS-PREVIEW-PRIVATE-20261120.md`.

## Current report standalone behavior — November 30, 2026

The standalone button opens the exact immutable report already displayed in the embedded viewer, using the current title and view-only restriction. It does not rotate the sample catalog or execute report sections again. Both viewers borrow the sample host’s in-memory pages; the standalone window starts at its normal initial page and zoom. The original qualification paragraph above is historical. Native baseline acceptance exists; this focused sample-host correction requires Windows delta verification. The optional `VR_EMBEDDED_WINFORMS_SMOKE_OUTPUT` smoke now checks standalone report/title/permission parity before and after replacement.

# Font properties and application-executed Print Preview

> Current baseline: [release status](release-status.md). Dated development evidence and earlier pending statements below describe their historical checkpoints; they do not override the current qualification ledger.

**Status:** Engineering implementation and ongoing v1.0 qualification. The product owner reported a successful Windows installation and physical-printer test on an earlier candidate; detailed driver scenarios, font parity and full legacy field-property acceptance remain open.

## Historical parity baseline

The original VB6 **Field Properties** dialog in the supplied `sparrowtech` documentation (the screenshot `tutorial/images/vrptp3.gif`) contains the following: Name, Default Value, Fore Color, Back Color, Width, Limit Size, Word Wrap, Border, Border Width, Border Style, Justification (Left, Right, Center), and **Font** (family, size, Underline, Bold, Italic). The new designer is intentionally checked against that historical reference rather than a generic modern property editor. See the audit in `engineering/ORIGINAL-FIELD-PROPERTIES-PARITY.md`.

## Select and change a text field's font

1. Open the Visual Reports designer and select an actual **text field** on the canvas (for instance the title field in the Invoice gallery sample). Do not select only the report section.
2. In the right-side **Properties** pane, choose the selected field in the object picker. Expand the **Text** and **Font** categories.
3. Choose **Font → Family** in the PropertyGrid for **Helvetica**, **Times**, or **Courier**, or click the Font row **…** for the modal font picker. Its small **PDF compatibility fonts** checkbox is inline beside **Font family**, checked by default. **Checked** limits the chooser to the portable Standard-14 families; **unchecked** enables installed system fonts for selection. The dialog has no persistent explanatory paragraph. A report with a nonstandard installed family opts into installed-font metrics and a Skia-backed PDF export; local availability, limited glyph coverage and font licensing still require independent verification. A family listed on the current workstation is not automatically portable to other machines.
4. The modal **Size (pt)** control is an editable dropdown: pick a standard size or type an exact value such as **10.5** or **18.5**. Change **Bold**, **Italic**, or **Underline** as needed.
5. PropertyGrid changes to standard families commit immediately; numeric edits commit on **Enter** or moving focus away; **Esc** cancels an uncommitted edit. The modal picker commits size, face, style and optional installed-family name **atomically** on OK, with Undo/Redo support; switching its filter or pressing Cancel does not change the report.
6. Save the report definition and preview/export. A standard-family text field uses the unchanged direct PDF writer (no external font embedded). When any text field chooses an installed family, designer/Print Preview export uses the optional Skia mixed-font backend, which resolves locally installed faces; missing fonts or unsupported shaping fail rather than silently substituting. This path can embed/subset local fonts in its PDF, but no font licenses or preview/PDF/printer parity have been approved.

For standalone code, run `dotnet run --project samples/FontSelection -c Release -- artifacts/examples/FontSelection.pdf`. The C# sample uses caller-supplied values and `PrintSection` calls. The ordinary direct-PDF route remains ASCII-only. A chosen installed face is stored as a text-only `fontName` in the provisional `.vr.json` schema; the underlying engine contracts remain output-neutral. An installed-font option uses the experimental per-field Skia metrics and PDF painter for a limited simple left-to-right subset. **Do not treat its font embedding as legally approved** or its layout as printer-certified. Advanced Unicode shaping remains limited; text-specific borders, Limit Size, opaque text-field BackColor and foreground RGB are implemented (see [Text foreground colors](text-foreground-color.md)).

## Run a true sample Print Preview

There are two intentionally distinct preview modes:

- **Designer Preview tab:** prints each named section once with default values to inspect layout, but does not represent the application's real section-order or record iteration.
- **Run sample preview:** runs the selected first-party C# scenario's actual `SetValue`/`PrintSection` calls, then opens the **Print Preview** window with the completed pages (including real invoice pagination, values and totals).

From the designer, choose **Multi-page invoice** in the Sample Gallery, open the sample, and click **Run sample preview**, or choose **File → Run sample — Print Preview**. The command retains the selected gallery scenario's own control flow. When an opened gallery definition has been edited, the sample runs against that edited definition, subject to validation.

Run the stand-alone GUI directly without the designer:

```powershell
dotnet run --project samples/PrintPreview -c Release -- invoice
```

Or open the designer and its modal sample preview in one command:

```powershell
dotnet run --project src/VisualReports.Designer.Avalonia -c Debug -- --sample-preview invoice
```

The invoice fixture generates **three** pages in current tests. Exercise **Previous**, **Next**, **Fit page/Fit width** or percent zoom, **Save PDF…**, and **Close**. Alternative gallery IDs include `picture` and `charts` (see `SampleCatalog.All`).

**Implemented but not fully accepted:** Direct Windows physical printing from executed-report Preview, printer selection, owned Print Settings, native printer-driver properties and spool integration are present. The owner reported a successful installed physical print, but detailed page-range/copies/duplex/driver-failure and cross-output fidelity evidence remains open. Complex-script shaping, installed-font portability/licensing and exact PDF/Preview/printer metrics remain unqualified. Limited mixed installed/standard font output is experimental; Save PDF and Print are distinct operations.

## Engineering checks

The preview and designer share the output-neutral `ComposedPage` abstraction and an Avalonia page-painter implementation from `VisualReports.Preview.Avalonia`; they do **not** reschedule sections or independently fetch data. The regression harness verifies PDF font resources/metrics, JSON compatibility, property editor selection/undo, and a three-page preview's navigation. Prior native Windows, small physical-print, DPI and large-report checks are recorded; broader typography and driver coverage remain limited.

### Preview navigation and recovery

The optional PDF font proof can be switched on and off without resetting the zoomed
viewport position; moving to another page intentionally starts at the top. The preview
prepares replacement page graphics before releasing the current page, so an invalid
image on a different page does not erase a valid page. Page-load and PDF-export
errors are shown in the preview status line instead of being silently discarded.
These behaviors have isolated Linux GUI smoke coverage, but Windows DPI and screen
reader acceptance remain open.

For a real Windows desktop diagnostic run after building Release, use:

```powershell
.\windows\Run-Windows-Ux-Smoke.ps1
```

It launches eight separate GUI diagnostics and records output under
`artifacts/qa/windows-ui-<timestamp>/`. Passing the runner does **not** establish
screen reader compliance, color/high-contrast accessibility, the complete physical-print acceptance matrix, or
visual correctness at 100%, 125%, and 150% scaling; perform those checks manually.

### Standard-14 preview baseline alignment (November 4)

Text in an output-neutral `DrawText` operation is positioned by its **baseline**.
The Avalonia page painter now measures the actual first-line baseline of each
`TextBlock` in its selected installed substitute face and places it at the
original report coordinate. This corrects the earlier `BaselineY - FontSize`
shortcut, which could vertically shift rendered text by several points. The
new isolated `VR_PDF_BASELINE_SMOKE_OUTPUT` check tests six combinations of
Helvetica/Times/Courier substitutes, point sizes and Bold/Italic styles.

This is **baseline coordinate parity**, not full typography parity: Arial or
Liberation Sans is not metric-identical to Helvetica; other substitute faces
and font shaping can change widths, wrapping or glyph appearance. The direct
Standard-14 PDF remains the output authority, and installed-font proof remains
available only for reports using the optional Skia text backend. The offline
`python3 tools/check_doc_links.py` preflight verifies documentation links and
API source projects; it is a separate preflight and **does not replace the full DocFX build** (which passed on Linux with DocFX 2.81.0 on November 4, 2026).

## Preview controls at reduced window width

The application-executed Print Preview toolbar wraps its controls into additional
rows when the window is narrowed. The **Save PDF…** and **Close** commands remain
available at the 680-DIP minimum width; **Previous**, **Next**, **Zoom**, and, when
applicable, **PDF font proof**, stay in the logical keyboard order. Native UI
automation names are provided for the page navigation, zoom, PDF export and Close
controls. The Linux integration suite checks 680-, 750- and 1120-DIP widths.
Windows 100%/125%/150% DPI, high contrast and Narrator behavior still require
native Windows acceptance.

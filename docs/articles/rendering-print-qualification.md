# Production qualification: Preview, PDF and Windows printing

> Current baseline: [release status](release-status.md). Dated development evidence and earlier pending statements below describe their historical checkpoints; they do not override the current qualification ledger.

**Status:** Engineering evidence is not release authorization. Real Windows spooler/physical printer acceptance remains mandatory.

## What is verified automatically

The `VisualReports.Printing.Tests` harness includes representative **Northwind sales overview, employee illustrations, invoice and stroke-style** reports. The same `ComposedReport` is passed to each output renderer; samples are not re-executed between outputs. Tests check:

- Real report operations for charts, aggregates and embedded employee images.
- Skia Preview rasterization and the Windows printer bitmap rasterization at matching DPI, comparing RGB pixels on a 3-pixel grid (tolerance of 4 channel values; at most 0.5% of sampled pixels may exceed it).
- Optional vector PDF export of the same composed pages, verifying that each output can be produced without mutating the report.
- Existing printer page-range, device-paper, hard-margin, printer selection data, cancellation/preflight and oversized-bitmap regressions.

Set `VR_PRINT_PARITY_EVIDENCE_DIR` to a directory before executing the printing tests to preserve the Preview PNG, printer-raster PNG, and PDF for each qualification sample. These are **test artifacts only**; the interactive Sample Dashboard still runs reports without creating PDF files automatically.

An optional second pass, for machines with Python, PyMuPDF, NumPy and Pillow, also compares PDF viewer rasterization with the saved Preview PNG:

```powershell
python engineering/qa/compare_output_parity.py artifacts\qa\release-qualification-<timestamp>\printer-preview-parity --strict
```

The script records mean RGB differences and the fraction of strongly mismatched pixels. The strict reference thresholds were verified on Linux with the current samples; PDF text rasterization varies by host and should be reviewed before treating a cross-platform difference as a defect.

The offscreen Skia Preview raster used in this check is **not a full test of the Avalonia on-screen Preview canvas**. The normal Preview window has an Avalonia rendering path as well as an optional Skia font-aware proof path; both must be examined on Windows. Likewise, the standard direct PDF writer has its own typography limits.

The printer bitmap parity check does **not** compare against a device-driver raster; a Windows GDI printer pipeline can still alter positioning, scaling, color or paper clipping. Vector PDF font substitutions and renderers are distinct, and PDF equivalence is not claimed from this pixel check alone.

## Windows release qualification

From the VisualReports source root, open Windows PowerShell (normal developer privileges):

```powershell
.\windows\Run-Release-Qualification.ps1
```

This command restores/builds **targeted Release projects**, runs all four regression harnesses and saves logs, output-parity images/PDFs, a JSON gate summary and human acceptance checklist into `artifacts\qa\release-qualification-<timestamp>`. It avoids building all sixteen standalone PDF tutorials, reducing storage consumption.

At the desktop's active 125% scale, optionally run Windows GUI checks:

```powershell
.\windows\Run-Release-Qualification.ps1 -IncludeGui -ExpectedRenderScale 1.25
```

Do not change Windows display scaling simply to make the script pass; set the desired Windows scaling first and rerun. The validation records actual rendering scale. Perform separate runs at 100%, 125% and 150%.

### Mandatory human printer checks

1. Select a real physical printer in Preview (not only Microsoft Print to PDF). Confirm it remains selected in the Windows print dialog; record the printer name, driver and paper size.
2. Print Northwind **Sales Overview** (aggregate numbers, two charts, table, header rule) and **Employee Portraits**. Inspect clipped text, image scaling, color and chart detail against Preview and Save PDF.
3. Print the multipage invoice as all pages, current page, selected range, two copies, and duplex if supported.
4. Cancel a print job and test an offline printer, unsupported paper size/orientation and a disconnected queue. Verify the dialog returns usable control to Preview and no incorrect printer receives a job.
5. Validate locked/network Save and PDF export behavior, Windows 100/125/150% scaling, Narrator/high contrast, and representative long-run resource growth.

The generated `windows-acceptance.md` is an evidence checklist. **Manual gates remain `PENDING` even if all automated gates pass.** No release candidate can be promoted until those tests and the product's legacy-functional-parity, supported-font contract, license/IP and API stability gates have evidence and owner signoff.

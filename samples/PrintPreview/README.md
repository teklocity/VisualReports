# Visual Reports Sample Dashboard — interactive developer-directed samples

This is the modern counterpart to the original Visual Reports sample launcher: a **dashboard**
that lets users choose which report to execute and inspect. Sample cases use real
application-directed `SetValue()` / `PrintSection()` calls; the engine composes the pages,
then the reusable Print Preview window displays them.

## Run the dashboard on Windows

From the `VisualReports` source directory:

```powershell
dotnet run --project samples/PrintPreview -c Release
```

Select any report card and click **Run report**. After inspecting it in Preview, print
via **Print…** or **Ctrl+P**, or save a PDF only when you explicitly select **Save PDF…**.
Close the Preview window to return to the dashboard and run another report. You can
keep more than one report Preview open while comparing outputs.

**No PDF is generated simply by launching a report from the dashboard.** The other
standalone command-line sample projects continue to export PDFs intentionally for
programmatic examples and test baselines; they are not the interactive demonstration app.

For existing automation, you can still open a particular report directly:

```powershell
dotnet run --project samples/PrintPreview -c Release -- invoice
dotnet run --project samples/PrintPreview -c Release -- charts
```

The Designer's existing Sample Gallery can independently open a sample definition for
editing or run its application-supplied preview. The dashboard is a distinct **runtime
sample application**, not another Design workspace or a self-running report definition.

## Chart showcase cards

Select **Chart showcase - nine styles** to explore all nine single-series chart
kinds in a three-page executable report. Select **Chart showcase - multiple series**
for six multi-series styles over two pages. Both are also editable in the Designer
Sample Gallery; both use explicitly identified synthetic chart data and preserve the
application-controlled report execution model.

## Northwind data and invoice parameters

The dashboard works offline with a curated Northwind JSON subset. To use all 93 customers,
830 orders, 2,155 order lines and 77 products, first run `windows/Get-Northwind.ps1`
while online. The script checks the downloaded table counts before replacing the local
file; later dashboard launches use it offline. Select **Northwind customer invoice** and
choose an order from the dropdown to demonstrate runtime parameters. See
`docs/articles/northwind-sample-dashboard.md` and `third_party/NORTHWIND-NOTICE.md`.

## Engineering/acceptance limitations

- Business sample cases read local Northwind JSON (a bundled curated subset, or the full snapshot downloaded using `windows/Get-Northwind.ps1`). The legacy VB6
  sample executable and its full catalog have not been ported byte-for-byte.
- Native Windows printer discovery, small-job output and standalone DPI were previously qualified within recorded scope; high-volume driver stress and remaining SDK-specific accessibility are separate.
- Preview-to-PDF font fidelity and complete historical sample parity remain open.

## Large Preview qualification (engineering-only Dashboard cards)

Two additional Dashboard cards exercise the real streaming/hybrid Preview pipeline with
**1,000** and **5,000** composed pages. The fixtures are intentionally kept out of
`SampleCatalog.All` so they do not affect the Designer's normal editable gallery or
its eager small-report examples. No PDF or printer job is created by opening either
stress sample.

Select **Large Preview qualification — 1,000 pages** first, then the 5,000-page card.
The Dashboard footer confirms the actual page count, `disk-backed: True`, the
initial decoded-page cache size, and the temporary file size. Preview is an ordinary
`ReportPreviewWindow`. Use **Ctrl+End** and **Ctrl+Home** to jump to the last/first
page; **Ctrl+Page Down/Up** advances to adjacent pages. Verify that the printed
`PAGE-ID` agrees with the displayed page label.

After closing Preview, the Dashboard footer confirms that the temporary file was
removed (unless a printer task remains active). Previously accepted native Windows large-report checks are preserved; this automatic self-test does not certify all driver or memory conditions.

Developers can reproduce the headless page-store/replay checks with:

```powershell
# From VisualReports source root; does not launch the GUI or print
 dotnet run --project samples/PrintPreview -c Release -- --verify-large-preview
```

See `engineering/QA-WINDOWS-LARGE-PREVIEW-20261112.md` for Windows acceptance
steps and evidence/limitations.

The Dashboard contains 17 cases, including the two authentic public-data reports, also present in the 15-item Designer Gallery.

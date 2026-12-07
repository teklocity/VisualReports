# Northwind Sample Dashboard

> Current baseline: [release status](release-status.md). Dated development evidence and earlier pending statements below describe their historical checkpoints; they do not override the current qualification ledger.

The Visual Reports sample dashboard is a **host application**, not an auto-running report-definition engine. It selects an individual report, obtains Northwind business records from local JSON, invokes explicit `SetValue()` / `PrintSection()` operations, and opens Print Preview. Running a sample **does not automatically write a PDF**. Printing directly from Preview is part of the release contract.

## Northwind datasets

- Bundled: `samples/data/northwind.sample.json`, a relationship-consistent offline subset (12 customers, 4 orders, 11 order-detail lines, 14 products, 8 categories, 5 employees).
- Optional complete snapshot: from the repository root run `windows/Get-Northwind.ps1` while online; it validates and installs `samples/data/northwind.json` (93 customers, 830 orders, 2,155 order details, 77 products, 9 employees). The complete dataset is **not** embedded in this source ZIP.
- You can override the JSON source by setting `VISUALREPORTS_NORTHWIND_JSON`. Business data is never stored in `.vr.json` report definitions.

## Run the samples

```powershell
.\windows\Get-Northwind.ps1  # optional, one time, while online
.\windows\Run-Sample-Dashboard.ps1
```

- **Northwind sales overview** combines four application-computed KPIs, category revenue bar/pie charts and a reconciled category revenue table **on one page**. This follows the spirit of the original VB6 `DemoChart/frmMainChart.frm`, which printed grouped employee/order aggregates alongside a pie chart in one composed report.
- **Northwind customer invoice** joins an order to its customer, products, line prices, discounts, freight and totals. Select an order in the dashboard.
- **Northwind customer directory**, **product catalog**, **sales by category** and **invoice** have actual vector separator rules under their column headers so the headers are visually distinct from detail text.
- **Northwind employee illustrations** uses first-party, nonphotographic synthetic images generated from `tools/generate_safe_sample_assets.py`. This release-review fork does not include historical Northwind employee pictures or assert employee likenesses. Each image retains the stable original resource key to test report picture rendering, Preview, native PDF and printing.
- Special-purpose synthetic typography, pagination, memo and line-style examples remain available for deterministic regression validation.

The Sample Dashboard now uses `HybridPageStore` to keep small reports in memory
and spill larger composed reports to a temporary indexed page store. Preview owns
and disposes the store. Running a sample still never auto-exports PDF. See
[large-report output](large-report-output.md).

## Known release boundaries

Prior small-job Windows printing qualification is preserved. Historical picture association, additional Northwind snapshot QA, font portability and distribution rights remain subject to documented scope and review.

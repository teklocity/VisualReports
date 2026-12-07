# Sample Gallery and Dashboard

**15 editable Gallery samples; 17 Dashboard demonstrations.** A definition is a layout, not a data pipeline. **Open sample** opens an editable layout. **Run sample preview** or Dashboard **Run report** executes the actual developer-directed scenario. Two large-report stress cards exist only in the Dashboard.

| Sample ID | Demonstration |
|---|---|
| `customers` | Northwind customer directory |
| `northwind-invoice` | Northwind invoice with order parameter |
| `invoice` | Synthetic pagination stress invoice |
| `picture` | Northwind synthetic employee illustrations |
| `charts` | Sales charts |
| `overview` | Northwind sales overview |
| `labels` | Northwind mailing labels |
| `memo` | Expandable memo |
| `sales` | Northwind sales by category, groups and totals |
| `products` | Northwind product catalog |
| `strokes` | Line and shape styles |
| `chart-showcase` | Nine single-series chart styles |
| `chart-multi-series` | Six multi-series chart styles |
| `public-microsoft` | Microsoft annual financial review — six pages |
| `public-economy` | U.S. economy GDP and Treasury rates — four pages |
| Dashboard only | Large Preview qualification — 1,000 pages |
| Dashboard only | Large Preview qualification — 5,000 pages |

From source run `dotnet run --project samples/PrintPreview -c Release -- public-microsoft` or omit the ID to see the full Dashboard. The standalone PDF tutorials are described in [code examples](code-examples.md); the source catalog is `src/VisualReports.Samples/SampleCatalog.cs` and `PublicDataShowcase.cs`. For explicit PDF/definition export use `samples/VisualReports.GalleryExport`. Opening a report does not automatically print or save.

![Actual Sample Dashboard](../assets/dashboard.png)

[Microsoft financial report (PDF)](../assets/microsoft-financial.pdf) · [U.S. economic report (PDF)](../assets/us-economic.pdf)

![Microsoft report preview](../assets/microsoft-preview.png)

These are actual earlier qualified report output and application screenshots, included in this private documentation review. Public dataset reuse and branding clearance are separate. The raw snapshots and attribution are under `samples/data/real-world`. See [real-data reports](real-data-showcase.md) and [Northwind](northwind-sample-dashboard.md). The original `.vrd` inventory is historical evidence, not a supported importer or claim of binary compatibility.

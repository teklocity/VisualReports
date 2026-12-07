# Real-world financial and economic reports

Both reports run offline from the authentic November 30, 2026 snapshot. They appear in both the Designer Gallery and Sample Dashboard, and the native WinForms sample selection correction passed December 1. Do not treat test sentinels as public data.

## Obtain the data once, replay offline

The `samples/data/real-world/data-source-manifest.json` file is the owner-approved list of direct upstream URLs. The standalone, .NET 10 `tools/VisualReports.PublicDataAcquire` utility requests only the three required endpoints. SEC fair-access identification requires an owner contact email (entered locally, not persisted). The utility limits each request to 45 seconds and 32 MiB, does not follow redirects, checks a JSON envelope and records the exact received bytes, URI, HTTP status, UTC timestamp, byte count and SHA-256 in `provenance.json`. It produces a timestamped folder and ZIP even if one or more sources are blocked. A successful envelope is not proof of semantically correct facts: the host adapter validates those separately.

```powershell
dotnet run --project tools/VisualReports.PublicDataAcquire -c Release
```

Alternatively, run the portable compiled acquisition kit using its included instructions. Extract a verified snapshot under `samples/data/real-world/snapshot`, so `provenance.json` and `raw/` are directly inside `snapshot/`. Or set the explicit local override:

```powershell
$env:VISUALREPORTS_PUBLIC_DATA = 'C:\path\to\PublicData-Snapshot-...'
```

The override fails closed rather than searching for another dataset. The repository-local directory is preferred; an adjacent `real-world` directory is the published sample fallback. The existing Northwind loader and JSON table names (`Categories`, `Customers`, `Employees`, `Products`, `Orders`, `Order Details`) remain unchanged. SEC facts, GDP and Treasury observations are different published schemas, so the sample-only `PublicDataRepository` adapts those exact schemas rather than inventing Northwind-style fictional financial records. Raw bytes are never modified. Do not insert test records in `snapshot/`.

## Run the same composed report in different hosts

```powershell
# Existing Sample Dashboard; new public-data cards at the top
dotnet run --project samples/PrintPreview -c Release
# Direct standalone Preview
dotnet run --project samples/PrintPreview -c Release -- public-microsoft
# Embedded native Avalonia sample host
dotnet run --project samples/EmbeddedAvaloniaPreview -c Release -- --public-data public-economy
# Embedded native WinForms sample host (Windows only)
dotnet run --project samples/EmbeddedWinFormsPreview -c Release -- --public-data public-microsoft
# Explicit headless export; use new output directory
dotnet run --project samples/VisualReports.GalleryExport -c Release -- --public-data public-microsoft artifacts/public-microsoft
```

Both IDs, `public-microsoft` and `public-economy`, use the same `SampleCase` definition and host execution callback in each sample host. Default host launch behavior remains the original sample cycle. The Showcase source uses the existing SDK-compatible contracts but these sample projects are source-project consumers, not independent package-only proof of the new reports. No SDK binary changed.

The actual composition implementation is `src/VisualReports.Samples/PublicDataShowcase.cs`. `PublicDataRepository.cs` loads, verifies and maps raw JSON. The host controls the report, for example:

```csharp
var sample = PublicDataShowcase.All.Single(x => x.Id == "public-microsoft");
var report = sample.Run(); // creates ReportExecution; host calls SetValue / PrintSection
var viewer = new VisualReports.Preview.Avalonia.ReportPreviewControl(report, sample.Title);
// Or on Windows: new VisualReports.Preview.WinForms.ReportPreviewControl(report, sample.Title)
// Attach to the host panel; remove and Dispose on replacement/closure.
```

No report-definition callback reads the network, and preview navigation operates on composed pages. `RunTo(HybridPageStore)` is the existing Dashboard path; the host transfers store ownership to Preview. Headless export uses the existing `PdfWriter`. The explicit `--public-data` exporter writes the editable `.vr.json` and PDF only after successful composition; no automatic output from the Dashboard.

## Report interpretation and source notes

- Microsoft: CIK 789019, `us-gaap` USD facts, 3–5 June 30 fiscal years. Duration facts must run exactly from July 1 to June 30; instant balance-sheet facts must have no start. Unamended 10-K facts only; latest filed comparative value as of capture, same-date conflicting values shown as unavailable. Use one revenue tag for the entire comparison, with `Revenues` as fallback only when the primary tag lacks three eligible periods. No annual/quarterly summing. Fiscal year / statement group / detail rows are explicitly sequenced with `SetValue` and `PrintSection`; missing facts produce conditional notes. Fact rows carry tag, period, form, filed date, accession, USD; raw JSON retains `fy`/`fp` and all other fields. Values are displayed in USD billions, not precise unrounded dollars. No inference of liabilities or cash flows from other metrics.
- World Bank: indicator `NY.GDP.MKTP.CD`, USA, complete single page as returned by the exact endpoint; recent ten calendar years ending at latest non-null observation, current USD trillions. Null and absent years are shown as unavailable; chart omits them (categorical, not continuous spacing); percentage change only between adjacent valid years with positive denominator. Nominal change is not real GDP growth.
- Treasury Fiscal Data: bounded first 100 rows sorted by `record_date` descending, exact selected descriptions Treasury Bills/Notes/Bonds where present. Group by security type and description, up to eight available months per series; conflicting same-month values fail closed, identical duplicate observations collapse. Values are already percentage units, not multiplied by 100. Adjacent valid months only for change in percentage points. Missing observations and omitted categories are not inferred; oldest page boundary can be partial. These are average rates on outstanding securities, not spot market yields or bond recommendations.

Source references: [SEC Companyfacts API](https://www.sec.gov/search-filings/edgar-application-programming-interfaces), [World Bank indicator API](https://datahelpdesk.worldbank.org/knowledgebase/articles/898599-indicator-api-queries), [Treasury dataset](https://fiscaldata.treasury.gov/datasets/average-interest-rates-treasury-securities/). Source attribution and retrieval date/hash appear on report pages. Data reuse/license terms and third-party rights are not cleared for redistribution. No optional sources acquired.

## Engineering qualification

```powershell
dotnet run --project tests/VisualReports.PublicData.Tests -c Release
dotnet run --project tools/VisualReports.PublicDataAcquire -c Release -- --self-test
```

These are isolated test-only records and mock HTTP, not substitute financial datasets. Tests create and remove temporary inputs. Run `python engineering/real-data-replay-20261130/verify_snapshot.py samples/data/real-world/snapshot actual-observations.json` to independently verify the snapshot, then `dotnet run --project tests/VisualReports.PublicData.Tests -c Release -- --actual actual-observations.json`. The actual-data qualification is deliberately separate from the sentinel cases. The November 27 frozen private production build, eight private SDK packages and prior Windows qualification evidence remain preserved; native sample and gallery delta qualification subsequently passed on Windows. Production/public distribution remains NO-GO.


## Explore output

[Microsoft financial review (PDF)](../assets/microsoft-financial.pdf) and [U.S. economic dashboard (PDF)](../assets/us-economic.pdf) were generated by the real reporting engine. See [release status](release-status.md) for distribution boundaries.

![Economic report preview](../assets/economy-preview.png)

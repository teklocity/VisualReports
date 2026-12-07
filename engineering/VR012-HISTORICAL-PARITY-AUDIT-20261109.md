# TEKlocity Visual Reports v1.0 — VR-012 original-product parity audit

**Date:** November 9, 2026 (America/Chicago)  
**Status:** Source-grounded historical audit; **NOT** a production acceptance or publication authorization.  
**Current modern baseline:** `VisualReports-v1-Complete-Source-Dashboard-Launch-VR005-VR010-20261109.zip` (716 entries), SHA-256 `fdb4eae85dd4a5fd7d2baf2fb4814812f0791a71eb5f4c67b9308434a2570569`.  
**Parent application code:** frozen, unchanged. A successful earlier Windows installation and real physical-print test was reported by the product owner; this audit is not a retest.

## Authority, references and integrity

The two original Sparrow Technologies archives were recovered from the project file library, materialized in a separate audit workspace, and SHA-256 verified against the historic handoffs:

| Artifact | Size | SHA-256 | Role |
|---|---:|---|---|
| `projects.zip` | 135,894,825 bytes | `ca693232cd44d88ec2fcd004b5d249b0b2a91832ab449037f6c8dff3200592ea` | Historical VB6/COM source, Visual Charts C++, samples, report definitions, and demo programs |
| `sparrowtech.zip` | 94,220,156 bytes | `bdcd10e0d7216e2a9b2c809074d17a89bfdf1f2e0ba284fae699890bc361de60` | Original product website and 14 tutorial steps |
| Modern 2026-11-09 cumulative source | 10,190,064 bytes | `fdb4eae85dd4a5fd7d2baf2fb4814812f0791a71eb5f4c67b9308434a2570569` | Actual modern architecture, engine, Designer, Preview, samples, QA and installer |

The archive inventory confirms **116 historical `.vrd` occurrences, 50 different SHA-256 hashes and 25 different filenames**. These are **not** 50 necessarily unique logical reporting capabilities and cannot be counted as imported reports. Historical archives are **not embedded in the open-source candidate**. Source references below are internal archive paths, not external licensed dependencies.

The controlling product-owner amendment is `engineering/ADR-20261105-MODERN-V1-SCOPE-AMENDMENT.md`: preserve **observable legacy functionality and modern improvements**; binary COM compatibility and old `.vrd` import require independent decisions, and neither is automatically accepted nor silently waived. The unbanded model remains fundamental: the host owns business data and chooses sections/order; the engine renders immutable composed pages.

## Confirmed functional gaps: source-to-source

### P0-A — `Limit Size`: confirmed behavioral divergence, not merely a missing checkbox

- Original `projects/reportwriter/SmartField.cls` **lines 149–155** defines a read/write boolean `LimitSize`; `Designer.frm` **lines 1337 and 1376** edits/persists it.
- Original `projects/reportwriter/Win32API.bas` **lines 1194–1275** first checks `LimitSize OR WordWrap`; when `WordWrap` is *false* and `LimitSize` is *true*, it computes an approximate maximum character count from field width and glyph metrics and sends that substring to `TextOut`. With both *false*, it passes the full value to `TextOut` regardless of specified field width. When `WordWrap` is true, the wrapping path takes precedence.
- Modern `src/VisualReports.Core/Definitions.cs` **lines 74–82** has no `LimitSize`. Modern `src/VisualReports.Engine/FieldHandlers.cs` **lines 225–232** throws `InvalidOperationException` for non-wrapped text wider than the field.
- **Release impact:** existing modern behavior can reject a report that would render in the original product. This is more than a missing Designer property. The modern implementation should preserve the legacy intended choices, using accurate renderer metrics instead of replicating an old GDI text-width approximation. Record whether overrun is clipped to page/section geometry as a separate output policy decision; do **not** shrink fonts or auto-expand bounds as a substitute.
- **Required evidence:** Definition JSON roundtrip/default compatibility, Designer editing and Undo/Redo, text `LimitSize` on/off with `WordWrap` on/off, narrow glyph cases and right/center justification, and output equality across Preview/PDF/physical printing.

### P0-B — Text-field borders: existing rectangle borders are not equivalent

- `SmartField.cls` **lines 56–68** exposes `Border` via `FieldBox` and `BorderWidth` via `LineWidth`; the historical Designer also edits `BorderStyle` (`Designer.frm` **lines 1340–1384**).
- `SmartReport.cls` **lines 64–74** enumerates original pen styles: solid, dashed, dotted, dash-dot, dash-dot-dot, transparent and inside-solid. `Win32API.bas` **lines 1100–1110 and 1472–1502** draws a rectangle when `FieldBox` is set; the GDI width uses `LineWidth * 20` in the original measurement units. The runtime's rectangle uses `ForeColor` (the Designer separately uses selection/preview border colors).
- Modern `TextField` has no border parameters and `TextFieldHandler.Draw` draws neither text-field border nor text inset. `RectangleField` has `BorderVisible/BorderWidth/BorderStyle`, but requires a separate field and does not supply the original text-border semantics.
- **Required evidence:** design-time and runtime border toggle, width/style/color persistence, text insets and multiline sizing, all output backends, and safe handling of legacy pen styles not directly supported by the modern stroke palette. No unreviewed enum remapping.

### P0-C — Picture auto-sizing and section growth

- `SmartReport.cls` **lines 800–845** handles string, byte-array and `StdPicture`-like values. With `AutoSizeImage` enabled, the image writer reports output dimensions; the runtime can increase the section's effective height.
- Modern `PictureField` defines fixed `Bounds` and a `PictureFit` mode; `PictureFieldHandler.Measure` returns `Bounds.Y + Bounds.Height` even if the image has different intrinsic size.
- **Required evidence:** derive precise legacy autosize behavior, define output-neutral bounded image sizing, and test it across explicit page breaks, multi-section layout and printer/PDF; retain image decoding/resource limits.

### P0-D — Visual Charts observable behavior exceeds nine modern chart kinds

The original `vchrts` COM C++ objects include `BarChart`, `LineChart`, `PieChart`, `XYLineChart` classes. The original C++ implementation demonstrably supports:

- Explicit **3D appearance and depth ratio** for Bar, Line and Pie (`BarChart.cpp` **lines 482–491**, `LineChart.cpp` **lines 481–490**, `PieChart.cpp` **lines 378–382**); the `XYLineChart.cpp` 3D path is commented out, so do **not** claim XY 3D support.
- Chart title, alignment, X/Y axis labels, grid lines, quadrants, axis/tick limits, and grouped series (`BarChart.h` **lines 49–75**, `BarChart.cpp` **lines 88–103 and 230–251**).
- Multiple grouped items with COM collection operations `Add`, `Count`, `Remove`, `RemoveAll`.

Modern `ChartField` only exposes `Kind` and `ShowLegend` and modern `ChartData` currently restricts simple data to **1–8** categories; `ChartSeriesData` offers useful additional multi-series capability. Nine modern chart kinds and a passing chart regression suite do **not** establish old chart configuration/3D parity. The historical **ChartDirector** demonstration under `demo/vb/DemoChart` uses a *separate external charting product* and must not be mistaken for owned Visual Charts functionality or a redistribution entitlement.

**Required evidence:** original native chart configuration to new output-neutral chart specification, accepted 2D/3D visuals and data-grouping behavior, 8+ category behavior, and renderer/print test images. Do not introduce COM, ChartDirector, GDI or EMF as mandatory engine dependencies.

## Implemented core worth preserving

| Capability | Original evidence | Modern evidence | Status |
|---|---|---|---|
| Developer-directed report execution | `SmartReport.cls` `PrintSection`; VB demonstration | `ReportExecution.SetValue`, `ClearSection`, `PrintSection` | Intent implemented; existing automated coverage |
| Named pages/sections and repeated detail | Original report class and `.vrd` samples | `ReportDefinition`, `SectionDefinition`, execution and pagination | Automated coverage; cross-output acceptance pending |
| Headers, footers and page breaks | `SmartReport.cls`, `demo/rpt/memo.vrd` | `ReportExecution`, page callbacks and regressions | Implemented; native case-level acceptance open |
| Text/line/rectangle/picture elements | `FieldTypes` enum in `SmartReport.cls` | `TextField`, `LineField`, `RectangleField`, `PictureField` | Broad equivalents; property-level gaps remain |
| Printing to paper | Original output options | Windows Preview/driver integration | Product owner reports installed physical-print PASS, not comprehensive printer matrix approval |
| Report charts | `vchrts` classes; original demos | Nine modern kinds, `ChartSeriesData` | Rich modern capabilities, historical 3D/config parity incomplete |
| External templates vs runtime values | Original reusable `.vrd` definitions | Provisional `.vr.json`, immutable composed reports | Modern contract implemented; serial format interoperability separate |

## Original format and compatibility boundaries

Original `.vrd` files are binary, not the present JSON report-definition format. The modern `DefinitionJson` explicitly rejects unknown types/properties and does not import `.vrd`. The Nov 5 amendment **does not authorize** automatic COM interoperability, `.vrd` conversion, or treating either as approved deferral. These decisions need separate owner disposition; they must not be confused with restoring user-observable field/chart functionality.

## Current remaining v1.0 gates

- **Known P0 historical feature gaps:** `Limit Size`/nonwrapped overflow semantics; text border suite; picture AutoSizeImage; Visual Charts 3D and configurable chart properties. The 23-item register distinguishes requirements from unknowns and decisions.
- **Supported-input policy:** current native Standard-14 PDF path handles ASCII; limited Skia installed-font path does **not** establish complex shaping, bidirectional text or full platform font parity. Source/Font rights remain open.
- **Known manual gates outstanding:** VR-003 save conflict; VR-008 PDF; VR-004/006 Windows GUI and DPI; VR-009 accessibility; VR-005/010 Windows soak; VR-001/002/007 native cross-output cases. User-reported installer/physical-print PASS remains intact.
- **Open source:** choose an explicit license and review original IP, font rights, third-party assets and Northwind portraits. Complete final DocFX site build and owner sign-off. None has been silently approved.

## Next engineering increments — prioritized, not speculative

**First controlled code increment:** implement *text `Limit Size` plus text Border/Width/Style* as a single coherent model→JSON→Designer→engine→renderers→tests slice, preserving all existing defaults. The original output behavior and enumeration are now supported by actual original source. Because no compatible Windows printer/Preview regression has been run on such a change yet, keep the existing installed candidate frozen while building and qualifying a separate cumulative candidate.

**Second controlled code increment:** picture `AutoSizeImage` measurement/pagination; minimize decode and memory risk and reuse current picture rasterization and page-fragment code.

**Third controlled code increment:** original Visual Charts feature/spec mapping, prioritizing 3D, chart title/axis/grid/limits/group semantics before assuming modern chart names imply parity. Retain 2D modern features as additions.

**Then:** original sample crosswalk, font policy, document/archive migration decision, licensing/DocFX and final human acceptance gate closure. No release authorization implied by any intermediate green suite.

## Validation of this audit

**Performed:** Verified both original archive SHA-256 digests; read actual source `SmartReport.cls`, `SmartField.cls`, `Field.cls`, `Win32API.bas`, `Designer.frm`, historical chart C++ headers/implementations and sample/tutorial files; compared modern `.cs` definitions/handlers/JSON/Charts and previous engineering records; enumerated historical `.vrd` hashes and names; generated a 23-requirement register.  
**Not performed:** no VB6 application execution, no native Windows install/runtime in this environment, no conversion of `.vrd`, no new modern compilation, no new C# changes, no owner release approval. Original source discovery is not proof every hidden historic behavior is now understood.

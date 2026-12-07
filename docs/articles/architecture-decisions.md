# Visual Reports architecture decision register

> Current baseline: [release status](release-status.md). Dated development evidence and earlier pending statements below describe their historical checkpoints; they do not override the current qualification ledger.

**Authority:** TEKlocity CTO. This file captures the agreed **product direction** and *provisional engineering implementations*; it is not a substitute for formal approval of unresolved ADRs.

| ID | Topic | Status | Foundation decision or gap |
|---|---|---|---|
| PDR-001 | Unbanded developer-directed reporting | CTO-established | Explicit caller-selected `PrintSection`; application owns data and rules. |
| PDR-002 | Open-source product | CTO-established | Release license and legal provenance **pending**. |
| PDR-003 | Visual designer framework | CTO-agreed direction | Avalonia for designer and integrated preview; optional WinForms preview adapter later. |
| PDR-004 | Exclude EMF-to-PDF converter | CTO-established | Direct PDF from composed pages; do not migrate converter. |
| PDR-005 | DocFX and XML docs | CTO-required | Public API XML comments, docs site, CI gate; DocFX runner pending. |
| ADR-F01 | Definition/execution state isolation | **Foundation provisional** | Immutable-ish definition records; per-execution runtime values. Validate versioned serialization. |
| ADR-F02 | Field extension contracts | **Foundation provisional** | `IReportField` + `IFieldHandler` + `IFieldCanvas` + injected handler registry. Needs CTO review after working slice. |
| ADR-F03 | Physical page representation | **Foundation provisional** | Points, output-neutral commands, page-local layout. Pending font/graphics strategy. |
| ADR-F04 | Pagination and callbacks | **Foundation provisional** | Explicit section printing, automatic transitions, footer/header callbacks and fail-closed guards; historical edge cases pending parity evidence. |
| ADR-F05 | PDF implementation | **Temporary technical probe** | Minimal ASCII/Helvetica PDF emitter proves direct path; not selected for production. |
| ADR-F06 | Designer usability | **Unverified scaffold** | Preview/geometry inspector source only. Restore, compile and human UX acceptance pending. |
| ADR-F07 | Report-definition persistence | **Open** | Experimental strict `.vr.json` v1 codec implemented for built-in fields; format approval and legacy import remain open. |
| ADR-F08 | Chart integration | **Initial prototype; parity open** | Output-neutral `VisualReports.Charts` nine-kind vector geometry and multi-series subset, `ChartFieldHandler`, vector PDF and Avalonia preview. Historical Visual Charts parity remains unverified. |
| ADR-F09 | Commercial/open-source license | **Open** | Confirm redistribution rights and choose license before public GitHub publication. |
| ADR-F10 | Optional Skia font/PDF experiment | **Technical probe; CTO selection pending** | Injected `ITextMetrics` validates simple LTR Unicode with installed font; no change to default PDF backend. |

## Scope authority

The previous draft Blueprint contained **proposed** ADRs. The CTO explicitly authorized building an incremental solution and agreed with Avalonia direction. That authorization permits this limited proof of capability, **not** silently selecting permanent rendering libraries, a report file format, licensing scheme, or production deployment approach.


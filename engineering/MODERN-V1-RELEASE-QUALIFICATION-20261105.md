# Modern Visual Reports v1.0 — release qualification register

**Created:** 2026-11-05 | **Release status:** **NOT APPROVED** | **Release strategy:** Option A / ADR-20261105-MODERN-V1-SCOPE.md

> **Amended 2026-11-05:** Physical printing from Preview is P0, legacy functional parity must be inventoried/verified, and implicit historical feature exclusions are withdrawn. See `ADR-20261105-MODERN-V1-SCOPE-AMENDMENT.md`.

A **PASS** is allowed only with evidence for the exact cumulative source SHA-256, applicable platform(s), acceptance criteria, and a named signoff. A past Linux PASS is not Windows acceptance. **The November 5 product-owner amendment supersedes blanket historical functional-parity exclusions:** original user-observable capabilities must be inventoried and verified, and any deferral requires explicit owner approval. This historical register does not itself close functional, safety or quality gates.

| Existing gate | Required modern-v1 acceptance | Status as of this increment |
| --- | --- | --- |
| VR-001 — Pagination | All supported primitives render correctly through page breaks and clipping; error cases preserve destination | OPEN: existing headless tests, missing native Windows/printed output checks |
| VR-002 — Text | Correct layouts/backgrounds for advertised fonts, wrapping and supported field properties | OPEN: Unicode/complex text policy and native fidelity evidence |
| VR-003 — Definition persistence | Round-trip stable v1 format, failed saves do not damage existing files, external edit conflict rejection, Windows/cloud/network/locked-path tests | **IN PROGRESS:** added external-edit guard and two engine tests; platform cases open |
| VR-004 — GUI QA | Native Windows GUI smoke (currently 16 diagnostics plus 2 workspace restart phases) and human keyboard/mouse/visual acceptance | OPEN: Windows automated qualification reported PASS by owner on Nov 9; per-gate logs not provided, and manual UI acceptance remains open |
| VR-005 — Designer | Responsive interactions, drawing and field property panels remain correct with large reports | OPEN: native large-document assessment and further modularity |
| VR-006 — Workspace | 100%, 125%, 150% DPI; minimum window; preferred pane widths; mixed-monitor check | OPEN: Linux checks, Windows signoff outstanding |
| VR-007 — Fonts | No silent substitutions for advertised supported cases; fonts/embedding permissions documented | OPEN: define v1 supported typography envelope and test |
| VR-008 — PDF/export | Save/Save As/export preflight, atomic local writes, failure recovery, verified PDF viewers | OPEN: Windows locked/network destinations, resource tests |
| VR-009 — Accessibility | Keyboard, visible focus, Narrator/UIA and high contrast | OPEN: native Windows human review |
| VR-010 — Resource safety | Large-report and long-running Windows memory/handle/GPU soak; no unbounded growth | OPEN: Linux low-retention benchmarks only |
| VR-011 — Output fidelity | Supported text/picture/chart/line/rectangle outputs match approved PDF/preview golden results | OPEN: native Windows baseline approval |
| VR-012 — Documentation/Charts/OSS | DocFX website, runnable examples, supported chart contract, licensing, trademark/IP and final approval | OPEN: DocFX local pass; provenance/licensing/approval not complete |

## Historical Option A exclusion — SUPERSEDED by the November 5 amendment

The original Option A interpretation had excluded complete historical `.vrd` import, all VB6-specific field properties and complete Visual Charts equivalence from v1.0. **That blanket functional exclusion is withdrawn.** The product owner requires an explicit capability-by-capability parity inventory and approval of any proposed functional deferral. Binary compatibility, proprietary serialization interoperability and internal implementation equivalence remain separately decidable; none is silently waived. See `ADR-20261105-MODERN-V1-SCOPE-AMENDMENT.md`.

## Open release decisions

**Physical printing from Preview (mandatory; owner deferred the physical-machine test to a home-workstation installed build, NOT the release requirement)**, supported Unicode/font policy, formal public API/definition compatibility promises, exact platform/distribution support and license/IP publication terms. None are implicitly approved by this ADR.

## Windows acceptance addition — external file edit preservation

1. In Designer, create a report, **Save As** `example.vr.json`, edit the report and save normally.
2. Open the same file in a text editor and modify it externally; without reopening in Designer, change a field and press **Save**. Expect an explicit **Save blocked: ...changed outside Visual Reports...** message. Verify the editor's external changes remain intact and the report is still marked modified.
3. Use **Save As** to a **different filename**, close/reopen that copy and verify the Designer edits were preserved. The original externally changed file remains unchanged.
4. Repeat by removing the original saved file outside the Designer before ordinary Save; it must refuse to silently recreate the deleted file. The report must remain open for Save As.
5. Repeat with Windows file locks and read-only/network destinations; document observed error, destination hash and leftover temporary siblings. Native OS behavior is not covered by the Linux test.

**Important limitation:** SHA-256 precommit checking is optimistic. Another process could theoretically change the destination between check and rename. It is not a cross-process transaction or shared network lock; do not market it as one.

## Evidence to collect before RC promotion

Source SHA-256, clean-extraction Debug/Release build results, test counts, 17 native Windows GUI logs at each DPI, manual screenshots/signoffs, locked/network failure logs, representative PDF golden hashes, high-volume RAM/handle profiling, DocFX warnings/errors, OSS license inventory and recorded product-owner decisions.

## VR-PRN-P0 — Direct physical printing from Preview (new mandatory gate)

**IN PROGRESS / NOT ACCEPTED:** Preview now uses an owned Avalonia Print Settings dialog plus native driver properties (on a separate STA worker) and GDI spooling. The earlier synchronous `PrintDlgW` Preview path is retired. Native Windows driver and spool behavior, cancellation, physical fidelity and hardware validation remain to be observed. Physical printing is deferred for testing on a home workstation from an installed build, **not waived**. This gate cannot be marked PASS until the [printing acceptance checklist](../docs/articles/physical-printing.md) passes on Windows.

## Rendering and printing qualification increment — 2026-11-06

The cumulative candidate adds output qualification of one-page Northwind sales overview, two-page employee portraits, three-page invoice, and the line/shape styles sample. The Printer suite composes each report once, compares the Preview PNG with the printer-path BGRA bitmap at 72 DPI, and emits vector PDF evidence when `VR_PRINT_PARITY_EVIDENCE_DIR` is set. **This is a software-raster comparison only** and does not certify the physical GDI spooler, printer-driver color, paper mapping or device output. Python/PyMuPDF secondary PDF-to-preview raster comparison is optional and explicitly subject to platform/font baselines.

Windows acceptance is scripted in `windows/Run-Release-Qualification.ps1`, with a JSON automated gate register and **all human release gates initially PENDING**. The launcher avoids the sixteen-PDF tutorial build by default, mitigating the observed MSB3026 disk-space failure. It does not automatically submit a physical print job.

User-approved cleaned Northwind portrait assets are retained in the new cumulative candidate; the core engine portrait SHA-256 regression was updated to recognize exactly those nine approved cleaned PNGs, preserving the original historical hashes as prior evidence. Licensing and photo/EmployeeID provenance remain open.

**No VR-001–VR-012 or VR-PRN-P0 gate closes from these additions alone.**

# ADR — Modern Visual Reports v1.0 release scope

**Date:** 2026-11-05  
**Authority:** Product owner selected **Option A: Modern Visual Reports v1.0** on 2026-11-05.  
**Decision status:** **Accepted for release *scope only***. This is not acceptance of a build, API freeze, or permission to publish.

> **NOVEMBER 5, 2026 PRODUCT-OWNER AMENDMENT:** This original scope ADR is partially superseded by `ADR-20261105-MODERN-V1-SCOPE-AMENDMENT.md`. The owner requires preserved legacy *functional* capabilities plus enhancements, and direct physical printing from Preview is mandatory. The exclusions below concerning complete legacy properties and Visual Charts are no longer accepted as blanket waivers. Historical binary and proprietary document compatibility still require individual decisions.

## Decision

Qualify a production-grade **modern, documented, developer-directed report writer** against an explicitly supported feature set instead of requiring complete historical VB6 Visual Reports / Visual Charts parity before v1.0. Preserve core architecture and never relabel missing functionality as tested.

### Modern v1.0 candidate product envelope

- **Execution:** Applications control section order, values, page breaks, `SetValue` and `PrintSection`. No implicit band scheduling/data binding or mandatory EMF.
- **Report definition:** Typed built-in text, line, rectangle, picture and chart fields; experimental `visualreports.definition` JSON v1, subject to explicit serialization/API freeze and saved-definition compatibility tests. Unsupported field types and versions must fail closed. Old v1 documents without later optional stroke/color metadata must remain usable.
- **Editing:** Avalonia desktop Designer with IDE-style properties, line/rectangle stroke controls, undo/redo, dragging and resizing, responsive panes, gallery and keyboard interactions, as qualified on native Windows.
- **Outputs:** PDF and Print Preview of supported reports, deterministic pagination, atomic local save/export, validation before export and bounded resource behavior. The preview/layout proof is not the same as executed application output.
- **Charts:** The implemented nine modern chart kinds and supported multi-series features are a **candidate** v1.0 contract, not a promise of all historical Visual Charts API/features.
- **Documentation:** Complete buildable DocFX website, runnable developer-directed samples, format/reference documentation and known limitations.

### Not required for the *initial* modern v1.0 release

- Full VB6 Designer equivalence, full legacy field-property semantics, and all original Visual Charts public APIs or chart capabilities.
- Automatic opening/conversion of original VB6 `.vrd` binary report files (unless separately approved for v1.0).
- Reproducing every legacy Visual Reports implementation detail in lieu of explicit modern output acceptance.

These are **scope exclusions**, not permission to drop existing modern functionality or silently degrade known behavior. Track each exclusion in an explicit compatibility note.

### Items requiring product-owner resolution *before release qualification can close*

1. **Physical printing:** Is a direct printer/spool workflow mandatory for modern v1.0, or is verified PDF-first delivery an acceptable v1.0 contract? Preview and PDF export already exist; they are not physical printing. No default waiver is inferred from choosing Option A.
2. **Font/Unicode promise:** What scripts, embedded/local-font restrictions, cross-machine portability, and PDF rendition fidelity are supported? Experimental installed-font/Skia behavior cannot be advertised as universal.
3. **JSON/API commitment:** Approve the format-version compatibility policy, public API freeze, and extensions policy. Current `.vr.json` documentation explicitly says provisional.
4. **Distribution:** Define supported Windows versions/CPU architecture, packaging/signing policy, support/updates, and licensing/provenance for code, fonts, assets, and dependencies.
5. **Historical interoperability notice:** Review the v1.0 compatibility statement and clear use of the original brand/product terms.

## Invariants and non-negotiable release gates

Reliability and native Windows quality are **not** traded away for a narrower scope. Preserve original report data on failed/canceled save/export; reject externally modified local report files before ordinary Save; avoid silent data loss; validate pagination, report output and supported charts; obtain keyboard, accessibility, DPI, memory, long-duration and Windows filesystem evidence. Require successful build, regressions, golden output checks, license/IP review, and human release authorization.

## Evidence at decision time

Latest parent: `VisualReports-Windows-Test-Build-Line-Shape-Styles-20261104.zip` (209/209 reported prior regressions, latest line/shape controls). That source is a development baseline, not an approved RC. All twelve acceptance areas remain open for final acceptance. This ADR changes the **scope and release strategy**, not the status of completed or uncompleted tests.

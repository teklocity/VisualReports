# Visual Reports — Font dialog, installed-font eligibility and toolbar alignment QA

**Engineering date:** November 3, 2026. **Scope:** response to CTO workstation feedback on pinned toolbar alignment and Font dialog behavior/density. **Status:** Linux-verified engineering candidate; native Windows approval still required.

## Four requested UX corrections

1. **Toolbar:** fixed vertical positioning of ALIGN and ARRANGE command groups to align button rows and captions with the other ribbon-like groups; see actual Xvfb designer screenshots in `engineering/evidence/2026-11-03-font-dialog`.
2. **Checkbox eligibility:** with **PDF compatibility fonts** *checked* by default, installed nonstandard fonts are disabled. **Unchecking** now enables installed font entries, lets the operator select one, and persists the exact chosen family name on an individual text field. Rechecking while an installed face is selected restores the previous Standard-14 choice without changing the document until OK.
3. **Checkbox visual density:** smaller inline checkbox/caption beside **Font family**, visually secondary to primary controls; no dedicated explanation panel.
4. **Dialog cleanup:** compact auto-height modal, no duplicate heading, no large blank filler row, full available space for family and size pickers, concise style flags, live preview and right-aligned OK/Cancel. Cancel/close remains non-mutating; invalid input cannot commit.

## Important functional boundary

Enabling installed fonts cannot stop at changing a disabled UI property; it requires real metrics and export support. This increment therefore adds optional per-text-field `FontName` (`fontName` only on text in provisional JSON) through Core, Engine drawing operations, PropertyGrid, Avalonia designer/print preview, and opt-in Skia mixed-font PDF. Standard Helvetica/Times/Courier reports continue through the existing direct PDF backend. Installed-face resolution is exact and fail-closed: missing face or unsupported text must not be silently rendered as a different family. No font data is distributed with source or definition files.

Experimental installed-face PDF rendering is restricted to simple LTR text and uses platform installed font files; downstream PDF font embedding rights, allowed redistribution, complex shaping, high-DPI/native Windows layout, physical printing, and full fidelity are **not approved or verified**. The printed name of a font does not establish embedding rights. The experimental `.vr.json` schema is not final. See `docs/articles/font-properties-and-print-preview.md` and `docs/articles/typography-experiment.md`.

## Executed QA and evidence

| Gate | Actual result |
| --- | --- |
| Toolchain | Linux .NET 10.0.402, offline Avalonia 12.1.2 packages |
| Desktop Debug/Release solution build | **PASS / PASS**, 0 warnings, 0 errors |
| Headless Debug/Release solution build | **PASS / PASS**, 0 warnings, 0 errors |
| Engine regression executable | **50/50 PASS** Debug and Release |
| Designer regression executable | **96/96 PASS** Debug and Release |
| Skia regression executable | **14/14 PASS** Debug and Release |
| **Distinct test cases in each configuration** | **160/160 PASS** |
| Twelve C# sample PDF exports | **12/12 PASS**; all parsed and nonempty; Invoice 3 pages, ExpandableMemo 4 pages |
| Opt-in mixed-font PDF | **PASS**: one searchable text page; PDF parser confirms two embedded subset TrueType/Type0 faces (`NotoSans-Regular`, `LiberationSerif`) |
| Actual Avalonia Linux Xvfb GUI smoke | **PASS**: checkbox enabling, installed font selection, JSON/Skia export, Cancel, atomic Undo/Redo |
| Current source DocFX article TOC paths | **23/23 PASS** (excluding generated API reference) |
| Full DocFX site build | **NOT RUN**: offline DocFX tool unavailable |
| Native Windows designer, scaling and printer | **NOT RUN / OPEN** |

Build/test logs, compact Font dialog screenshots (checked and unchecked), GUI smoke record and real mixed-font example PDF are retained under `engineering/evidence/2026-11-03-font-dialog/`. The regression suites are console executables; they are not `dotnet test` projects.

## Native Windows CTO acceptance instructions

From the ZIP's `VisualReports/` solution root with .NET 10 and required offline packages restored:

```powershell
.\windows\Build-And-Run.ps1
```

1. Compare **ALIGN** and **ARRANGE** toolbars against FILE/EDIT/TEXT; their command-button baselines and group captions should align. Check native display scaling if available.
2. Open **Customer directory** → **ReportTitle** → Properties → **Font …**. Confirm compact layout and small inline **PDF compatibility fonts** checkbox, with no explanatory paragraph or empty lower panel.
3. Open the font-family list with the checkbox checked: installed nonstandard fonts must be disabled. Uncheck: installed fonts should become enabled and be selectable. Choose a familiar installed family (for example Arial, if available); verify live preview. Recheck: a standard choice should be restored.
4. Uncheck again, choose an installed font, press OK. Verify title, PropertyGrid, Undo/Redo and JSON `fontName`; export PDF and verify it uses the chosen family. **Do not mistake available font names for legal embedding rights.**
5. Reopen and press Cancel or X, confirm no change. Validate typed font sizes. Confirm a standard-face selection still exports with the original direct PDF writer. Exercise Run sample Print Preview.

No automatic authority, database binding or report-section scheduling was added; applications still call `SetValue()`/`PrintSection()`.

# Visual Reports — PDF font label placement correction

**Date:** 2026-11-02. **Scope:** Font dialog presentation only, following native Windows CTO review.

## Accepted design direction

- Keep the PDF font-compatibility toggle **adjacent to Font family** on the top line, not below the preview. This explicitly supersedes `PDF-FONT-CHECKBOX-PLACEMENT-QA.md` (historical evidence of a rejected placement).
- Checkbox text is exactly **PDF compatibility fonts** and rendered at **12 pt**, smaller than normal dialog text; it remains checked by default.
- The selectable Font family and editable Size (pt) dropdowns remain directly below their labels; Bold/Italic/Underline and live Preview are unchanged.
- When checked, the explanatory PDF note appears immediately below the style checkboxes and above Preview. When unchecked, the note is hidden and only label annotations change.
- Compatibility hints are informational; font choices, stored definition, report execution, undo/redo and PDF output are unchanged.

## Executed QA

- Linux .NET 10.0.402, Avalonia 12.1.2: desktop and headless **Release** builds PASS, **zero warnings or errors**.
- Existing headless tests PASS: Designer **95/95**, Engine **44/44**, Skia **11/11** (total **150/150**).
- Actual Avalonia X11 GUI launch with Font dialog opened via `VR_SHOW_FONT_DIALOG=1`: **PASS**, screenshot `engineering/evidence/pdf-font-inline-label.png`; label and placement visually inspected.
- Existing in-process Font dialog interaction smoke: **PASS** (staging, Cancel, atomic OK and Undo/Redo).
- Native Windows .NET 10.0.302 appearance/DPI acceptance: **PENDING**. Full DocFX site build: **PENDING**.

## Windows visual review

Open a text field's Font `…` editor. Verify **Font family [✓ PDF compatibility fonts]** appears on the top row with the checkbox text slightly smaller and separated from the Font family label, with Size (pt) at right. Check that toggling the checkbox affects annotation only, and a custom typed font size and Cancel/OK behavior still work.

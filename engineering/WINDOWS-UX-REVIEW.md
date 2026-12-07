# Visual Reports — Windows UX Acceptance Checklist

**Status:** OPEN until reviewed and accepted by the TEKlocity CTO for this exact source snapshot. Record environment, scaling, steps, observed result and screen captures for failures.

| ID | Scenario | Expected result |
| --- | --- | --- |
| UX-01 | Launch and resize Windows designer at 100/125/150% DPI scaling | No clipped menus, panels, inspector, dividers or toolbars |
| UX-02 | Select sections and individual/multiple fields | Outline, canvas and inspector remain synchronized |
| UX-03 | Move/resize field and section-height divider | Validated positions/sizes; surrounding sections reflow, undo works |
| UX-04 | Adjust physical page width and page setup | Dimensions and paper preset update; too-narrow layout rejects and rolls back |
| UX-05 | Change units and zoom | Coordinates display in new units without changing geometry |
| UX-06 | Toggle Grid/Snap, use Align and Arrange, Undo/Redo | Commands execute on expected selection and rollback atomically |
| UX-07 | Change text and Picture field properties | Definition, preview and output reflect supported subset |
| UX-08 | Open gallery, navigate preview, export PDF | Pages display and PDF opens; runtime data distinctions are explicit |
| UX-09 | New/Open/Save a report and cancel unsaved changes | No silent data loss; round-trip preserves supported definitions |
| UX-10 | Exercise keyboard and accessibility | Focus/navigation, readable tooltips and assistive tech expectations reviewed |
| UX-11 | Run real developer-directed sample reports | Caller's section order, pagination and data are preserved |
| UX-12 | Scroll the report outline and selected-section field list at normal and minimum window heights | Every section/field, including the final item, is reachable; list keyboard focus survives selection | 
| UX-13 | Tab and Shift+Tab on the Design canvas, Space/Enter on focused fields and section headers | Focus is visibly distinct; activation selects the intended object, updates Properties, and does not edit report data |
| UX-14 | Focus a field/section list entry then press Up/Down; select canvas field and press arrow | List arrows navigate the list rather than nudge report geometry; selected canvas arrows nudge and remain undoable |


Full historical chart parity, complete print parity, DocFX site build and license/provenance review remain explicitly OPEN regardless of checklist results.


## Icon and developer-sample acceptance additions

- On Windows, verify the Visual Reports icon appears on the executable in Explorer, on the application title/window, in the taskbar and in the Alt+Tab switcher; verify 100%, 125%, and 150% display scaling where practical. Note that appearance is provisional until approved.
- Run `dotnet run --project samples/GettingStarted -c Release -- artifacts/examples/GettingStarted.pdf` and confirm it creates a readable report.
- Run `dotnet run --project samples/EmployeePictures -c Release -- artifacts/examples/EmployeePictures.pdf` and confirm embedded images render.
- Run `dotnet run --project samples/CustomField -c Release -- artifacts/examples/CustomField.pdf` and verify the custom runtime handler draws two horizontal rules without changes to the reporting engine.

## Initial chart-field UX validation

- Open the new **Sales charts** gallery report, compare the Design and Preview tabs, and export PDF. Confirm four vector bars, proportional pie sectors, and labels.
- Insert a Chart from the INSERT toolbar, select it and switch Chart type between **Bar** and **Pie** in the inspector. Verify the design placeholder changes without committing mock values to the definition.
- Edit chart position and dimensions, then undo/redo. Try adding it to a section below 88 points high; the command should reject without corrupting document state.
- Run `dotnet run --project samples/Charting -c Release -- artifacts/examples/Charting.pdf` and inspect the direct vector PDF output.

## IDE Properties acceptance (latest cumulative source)

- Select a **text field** on the canvas. The Properties window must display its object identity and an **Appearance** category containing an expandable **Font** row. Expand and collapse Font and edit its Name, Size, Bold, Italic and Underline subproperties. Changing Name to Times and undoing must restore Helvetica and the canvas text.
- Click **A–Z** to display a flat alphabetically ordered property list; click the categorized button to restore group headings. Expand and collapse Appearance; only that category's property rows should disappear.
- Drag the narrow vertical divider between the name/value columns to allocate more room to property names. Verify the setting remains useful across selection and mode changes at 100/125/150% display scaling.
- Select a Section, a Text field, Picture, Chart, and Page from the object selector. The property list must change appropriately. Select multiple fields; the grid should not present misleading, editable Section properties.
- Change a numeric field property through Enter/Tab and test Esc/invalid-value rollback. Confirm edit immediately appears in the canvas, and Undo/Redo works.
- Verify the description pane updates when a property name or its editor receives focus.
- Run `dotnet run --project samples/PrintPreview -c Release -- invoice` and verify a three-page interactive preview and Save PDF. This remains on-screen preview, not physical printing.

## Modal Font dialog acceptance — pending Windows CTO review

- Select a text field and click **…** on the expandable **Font** property row. The Avalonia-native modal dialog should open centered on the designer with the current font family, size and style preselected.
- Change family among Helvetica, Times and Courier; adjust size, Bold, Italic and Underline. The **Preview** sample should update immediately. A value of `0`, negative size or `201` must disable OK and explain why; `18.5` should be accepted.
- Press **Cancel** after changing values; the field’s appearance, definition and Undo history must remain unchanged. Closing with the title-bar X must have the same behavior.
- Reopen, change all font attributes, press **OK**, and confirm the designer text, individual Font subproperties and generated PDF reflect the new settings. One **Undo** should restore **all** attributes; one **Redo** should reinstate them.
- Click OK without changes: do not create an Undo record. Check Enter/Escape, keyboard focus and readability at 100%, 125%, and 150% scaling.
- The three PDF Standard-14 families remain selectable. Confirm the **PDF compatibility fonts** checkbox can be toggled without changing the selected field. In its checked state, Helvetica/Times/Courier display **PDF standard**; installed nonstandard families (such as Arial on Windows) display **PDF embedding required — not yet verified** and are visibly unavailable to commit pending output-neutral font support. Toggling the hints is a view-only preference, not an undoable report modification.
- The modal **Size (pt)** control is an editable dropdown. Choose 12 from the list, then type custom **10.5** and **18.5**, and validate 0, negative, and 201 rejection. The underlying current renderer still cannot persist/print nonstandard families. This is a known open capability, not a claimed PDF format restriction.

## Font compatibility checkbox placement — pending native Windows acceptance

The **PDF compatibility fonts** checkbox should appear **next to Font family** on the top row, in a slightly smaller font. The previously proposed location below Preview was rejected by the CTO. Toggle to verify display-only labels; no report mutation. See `engineering/PDF-FONT-INLINE-LABEL-QA.md`.

## ForeColor Windows acceptance — November 3 engineering candidate

1. Launch the designer: `dotnet run --project src/VisualReports.Designer.Avalonia -c Debug`.
2. Open **Customer directory**; select the `ReportTitle` text field. Inspect **Properties → Appearance → ForeColor**. Check the swatch, editable color action, and the normal categorized/A–Z property-grid behavior.
3. Use the ellipsis button; choose a palette color or type `#B91C1C`, then click **OK**. The text and swatch should update without losing field selection. Undo and Redo must restore/reapply the whole change.
4. Open the picker, modify its value and click **Cancel**. The report should remain unchanged. An invalid entry such as `#GGGGGG` must be rejected and **OK** disabled.
5. Run `dotnet run --project samples/ForegroundColors -c Release -- artifacts/examples/ForegroundColors.pdf`. Verify actual colored searchable text and matching underline color. Compare interactive executed-sample Print Preview and generated PDF where applicable; this is not physical printer QA.
6. Confirm the Font modal's **PDF compatibility fonts** checkbox remains inline beside Font family with its user-approved smaller label. Review at Windows display scale 100%, 125% and 150% if available.


## November 4 Preview keyboard and DPI acceptance extension

Keyboard-only Print Preview must expose the actual page number to UI Automation.
With Preview focused, verify **Ctrl+Page Up/Down** navigates backward/forward,
**Ctrl+Home/End** jumps to first/last, and ordinary **Page Up/Down** still
scrolls the zoomed page. **Escape** closes Preview when the Zoom popup is not
handling the key. Confirm page numbering with Narrator (automated UIA naming
checks alone are insufficient). The 14th isolated GUI smoke verifies routed
keyboard events and dynamic page-number automation names.

Run the Windows smoke suite once at each Windows Settings display scale,
changing the scale *before* launching the script and allowing the session to
reinitialize if Windows asks. Check actual render scale with:

```powershell
.\windows\Run-Windows-Ux-Smoke.ps1 -ExpectedRenderScale 1.0
.\windows\Run-Windows-Ux-Smoke.ps1 -ExpectedRenderScale 1.25
.\windows\Run-Windows-Ux-Smoke.ps1 -ExpectedRenderScale 1.5
```

These are **three separate runs**, not three commands to execute at one
unchanged display setting. The script verifies the live Avalonia window's
RenderScaling in the Preview keyboard smoke. Save each run's generated QA
folder. It does not automatically modify Windows display settings, prove
per-monitor DPI on a second display, or certify Narrator/high contrast.

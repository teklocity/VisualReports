# Visual Reports — Report outline scrolling and keyboard navigation QA

**Date:** November 3, 2026. **Scope:** CTO Windows feedback: clipped/uncrollable selected-section field list and lack of Tab/Space field selection. **Status:** local Linux/X11 verified engineering candidate; native Windows acceptance open.

## Root cause and corrections

1. The left outline was a vertically unconstrained `StackPanel` directly inside the main grid. With gallery controls, section list and field list stacked, the lower field entries could render outside the available screen with no usable scrolling. The outer outline now resides in a finite-height `ScrollViewer` with a vertical scrollbar, and both section and field lists are bounded (`MaxHeight`), retaining their own native list scrolling. The last field remains reachable at ordinary desktop heights.
2. Report-section header and field frames were pointer-only nonfocusable `Border` controls. They are now accessible Tab stops (`Focusable`, `IsTabStop`, automation names), with explicit focus border; **Space/Enter** activates section or field selection; Ctrl+Space supports multiselection. Focus returns to the replacement visual after a redraw, preserving the next Tab/Shift+Tab.
3. The window previously intercepted Up/Down/Left/Right anytime a field was selected, potentially hijacking arrow navigation from lists or inspectors. Nudging now requires a *selected, keyboard-focused canvas field*. Normal ListBox Up/Down remains available.
4. `RefreshEverything` previously rebound both `ItemsSource` properties for every selection change, which could discard the native item focus. It now replaces the list source only when names actually change.

**No changes** to the report schema, report execution, PDF output, font selection, ForeColor, printer integration or sample logic.

## Executed verification

| Gate | Result |
| --- | --- |
| Source toolchain | .NET SDK 10.0.402 and offline Avalonia 12.1.2 NuGet packages |
| Full Desktop and headless solutions, Debug and Release | **4/4 PASS**, zero warnings / errors |
| Existing engine regression harness | 50/50 PASS Debug, 50/50 PASS Release |
| Existing designer-model regression harness | 96/96 PASS Debug, 96/96 PASS Release |
| Existing Skia regression harness | 14/14 PASS Debug, 14/14 PASS Release |
| **Existing distinct regression cases** | **160/160 PASS** in both configurations; no new model tests claimed |
| In-process Avalonia outline/keyboard smoke under real Linux Xvfb | PASS. Outline extent **818** > viewport **747**; field and section Tab stops; routed Space/Enter selects desired model object with no data mutation; selection preserves outline ItemsSource instances |
| Real Linux X11 injected keyboard: mouse-select ReportTitle, Tab, Space | PASS. Focus traverses to **ReportDate**, which becomes selected; Properties shows ReportDate; screenshot retained |
| Real Linux X11 keyboard: Shift+Tab, Space | PASS. Returns to **ReportTitle** without changing report geometry; screenshot retained |
| Real Linux X11 ListBox keyboard: click ReportTitle, press Down | PASS. Selects **ReportDate**, object inspector updates, no field nudge; screenshot retained |
| Real X11 wheel scroll on field list/outline | PASS. Final field item becomes visible and field list/pane scroll rather than clipping; screenshots retained |
| Native Windows 100/125/150% DPI, keyboard and accessibility | **NOT RUN**: CTO workstation acceptance open |
| Full DocFX site / physical printers | **NOT RUN**, unchanged from previous baseline |

QA screenshots in `engineering/evidence/2026-11-03-outline-keyboard/`: `outline-keyboard.png`, `tab-space-activates-next-field.png`, `shift-tab-space-activates-previous-field.png`, `listbox-arrow-correct-hit.png`, `field-list-scrolled-to-last-item.png`, `outer-outline-scrolled.png`. Regression log files for the six harness/configuration runs are included. Keyboard injection used X11 XTest at the OS window, not just synthetic .NET event arguments.

## Windows CTO acceptance

From the new archive's `VisualReports/` root:

```powershell
.\windows\Build-And-Run.ps1
```

1. Open **Customer directory**. Inspect **Fields / selected section** at the bottom of the outline. Use the list scrollbar to reach **Phone** in Header; shorten the designer window, then use the outer outline scrollbar as well.
2. Click/select **ReportTitle** on the Design canvas, then press **Tab** to move focus to **ReportDate**. Press **Space**. Verify `ReportDate` becomes the selected field and its Properties appear. Press **Shift+Tab**, then **Space** to reselect `ReportTitle`. Repeat using **Enter**.
3. With a report-field list item focused, press **Down/Up** to navigate. Ensure its geometry is unchanged. Focus the selected canvas field and press an arrow to nudge; verify Undo can restore it. List navigation should not accidentally nudge the canvas.
4. Tab through report-section headers and press **Space**. Check active-section highlight and Properties. Continue Tab traversal after redraw and confirm scrolling brings focused objects into view.
5. Repeat at Windows 100%, 125%, and 150% display scaling and at the minimum window size. Check keyboard focus visibility and native screen-reader accessibility if available.

This slice does **not** establish complete Windows keyboard or assistive technology conformance; only the cited behaviors have been tested locally.

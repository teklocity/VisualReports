# Text foreground colors

Visual Reports preserves the original **Fore Color** concept for text fields. In the Avalonia IDE-style Properties pane, select a text field and open **Appearance → ForeColor**. A color swatch displays its saved value; use the **…** editor to open the cross-platform RGB color dialog. Choose one of the sample swatches or enter an exact six-digit `#RRGGBB` value. **OK** commits an atomic, validated, undoable model edit; **Cancel** or closing the dialog leaves the report unchanged. The designer renders the saved color, as does the interactive composed-page Print Preview.

The headless engine stores an opaque, output-independent `RgbColor` on each `TextField`, with black as its legacy-compatible default. The definition JSON optionally stores `foreColor` on text fields only. Text and associated underlines carry that same color through page-composition drawing operations; the direct PDF writer writes explicit RGB graphics state and restores it after the operation. Other field types do not have a `foreColor` definition property.

## Run the independent example

```powershell
dotnet run --project samples/ForegroundColors -c Release -- artifacts/examples/ForegroundColors.pdf
```

The example uses the original developer-directed `SetValue` / `PrintSection` execution model, not data binding. It produces searchable PDF text in multiple RGB colors. Use a PDF viewer to inspect the exported output.

## Limits and acceptance

This implementation covers **opaque RGB text foreground and underline only**, not BackColor, partial transparency, colored borders, chart palette editing, printer spool behavior or all historic VB6 color semantics. The opt-in Skia PDF experiment has its own font and rendering limitations. Native Windows interactive color-picker appearance and DPI acceptance are still required. Do not infer physical printing support or full preview/PDF typographic fidelity from these checks.

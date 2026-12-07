# Typography experiment — optional Skia PDF adapter

This is a **bounded, opt-in experiment**, not a production default or a decision that SkiaSharp
will be the final PDF technology. The baseline Helvetica/ASCII output is unchanged.

## Measurement and rendering must match

`ITextMetrics` is a new engine-facing abstraction. `TextFieldHandler` and
`FieldHandlerRegistry.BuiltIn()` retain their default standard-Helvetica behavior. To use
the alternate backend, create an instance of `SkiaTextMetrics` and inject **that same instance**
into both composition and PDF export:

```csharp
using var metrics = new SkiaTextMetrics(); // uses an installed system font
var engine = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn(metrics));
engine.SetValue("Detail", "Name", "François — Привет");
engine.PrintSection("Detail"); // application chooses the section
using var destination = File.Create("example.pdf");
SkiaPdfWriter.Write(engine.Finish(), destination, metrics);
```

See `samples/UnicodeTypography` for a complete runnable application.

## Explicit boundaries and risks

- The renderer is a **separate optional project**; no Skia dependency was added to Core,
  Engine, Charts or the existing `VisualReports.Pdf` project.
- Runtime fonts are discovered from the operating system. **No font files are bundled.**
  The caller/publisher must verify font embedding rights, font availability and redistribution
  requirements before distributing PDFs. The font is typically embedded/subset by Skia in PDF;
  inspect the output and local font licensing. Missing family names fail.
- This experiment validates a deliberately limited **simple left-to-right** character set:
  Latin, basic Greek/Cyrillic and selected punctuation. Glyphs absent from the selected font,
  combining marks, complex scripts and right-to-left scripts fail explicitly.
  **Full Unicode shaping and fallback are not implemented.**
- The PDF output preflights operations before writing bytes, but external I/O interruptions
  or native renderer failures can still produce an incomplete stream.
- An optional `SkiaPreviewRenderer` can now rasterize a `ComposedPage` to a PNG using
  **the same `SkiaPagePainter`** as the experimental PDF writer, with configurable DPI
  and a bounded image-size budget. The example emits both PDF and PNG.
  An independent PDF reader can still rasterize glyphs slightly differently; matching
  painter code is not a guarantee of pixel-identical preview and printer output.
- The Avalonia designer still uses platform text in its normal editable surface. When
  an executed report has explicitly installed fonts, its **Print Preview** now offers
  **PDF font proof** (enabled by default for that report): a 144-DPI, bounded bitmap
  painted using `SkiaMixedTextMetrics` and the same `SkiaPagePainter` used by the
  experimental Skia PDF exporter. Uncheck it to compare the regular Avalonia vector
  preview. This alignment is limited to installed-font reports; **Standard-14-only
  direct PDFs still use different font files/metrics in the Avalonia visual preview**.
  Pixel-identical native Windows PDF readers and physical printer output remain unverified.
- The public plugin/text/renderer contract and final licensing strategy require CTO review.
  `.vr.json` remains experimental.

## Verification

The headless test executable `tests/VisualReports.Skia.Tests` exercises font metrics,
caller-directed section execution, embedded-PDF creation, output stream ownership and
fail-closed rejection of unsupported scripts. The independent `UnicodeTypography` sample
produces PDF **and PNG preview** containing accented Western European names, Greek and Cyrillic names.

Inspect the output using an independent PDF parser/rendering tool; automated suite results do
not establish full document accessibility, font licensing or font rendering fidelity.

## Per-field installed-family selection from the designer (experimental)

In the Font dialog, uncheck **PDF compatibility fonts** to choose an installed system
family. The provisional text-field `fontName` is a name, not font data; the target machine
must resolve that exact family. `SkiaMixedTextMetrics` implements the engine's optional
installed-face metrics extension, and `SkiaPdfWriter` handles mixed standard/installed
faces for simple left-to-right text. The default direct PDF writer refuses a page that
requests an installed face rather than silently substituting Helvetica.

No redistribution or embedding rights are implied; font availability and glyph support
must be established in each deployment. Standard-14-only reports remain on the
original direct-PDF path. This does not add font files to the package or change which
application code authorizes section execution.

## Standard-14 printable-ASCII font acceptance proof

The independent, developer-directed `samples/StandardFontProof` tutorial generates a
searchable two-page PDF with all twelve Helvetica, Times, and Courier faces (regular,
bold, italic/oblique, and bold-italic). It remains on the default direct PDF path.

A separate optional `tools/verify_standard_font_pdf.py` QA utility uses PyMuPDF's
independent Standard-14 font implementation to check **all 1,140 printable-ASCII
advance widths** against our source metrics, and verifies **24 actual PDF text runs**
for font identity, font size, text, glyph advance, x-coordinate, and y-baseline.
This is a reproducible VR-007/VR-011 geometry proof, not evidence of pixel-identical
Avalonia preview typography, Unicode shaping, arbitrary font embedding, Windows
high-DPI fidelity, PDF accessibility, or printing.

```powershell
dotnet run --project samples/StandardFontProof -c Release -- artifacts/examples/StandardFontProof.pdf
python -m pip install pymupdf==1.26.7
python tools/verify_standard_font_pdf.py artifacts/examples/StandardFontProof.pdf
```

PyMuPDF is **an optional external QA dependency** and is not part of the product
runtime or the .NET project graph. The GitHub headless job separately provisions
it for the font acceptance check; offline developers can skip that independent
comparison without changing the normal builds.

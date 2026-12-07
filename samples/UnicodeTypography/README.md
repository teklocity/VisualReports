# Unicode Typography — experimental PDF adapter

This sample uses the **optional** Skia-based PDF adapter and PNG preview rasterizer rather than the baseline Helvetica/ASCII writer.
It is a bounded technical experiment for simple left-to-right Latin, Greek and Cyrillic text, **not production internationalization**.
Font discovery, licensing, shaping, fallback, screen/printer fidelity and API design remain under review.

Run: `dotnet run --project samples/UnicodeTypography -c Release -- artifacts/examples/UnicodeTypography.pdf`
Optionally supply a *locally installed* font family as the second argument.

The same `SkiaTextMetrics` object is injected into the `TextFieldHandler` via
`FieldHandlerRegistry.BuiltIn(textMetrics)` and passed to `SkiaPdfWriter.Write`.
This keeps measurement and PDF rendering consistent for the supported subset on the executing machine.
It never reads a data source or decides which sections to print. The developer supplies each name
through `SetValue()` and explicitly calls `PrintSection()`.

Skia embeds font resources in the resulting PDF when the selected system font supports it.
No fonts are bundled with the source. Only use fonts you are permitted to embed and distribute.
There is no bidi/complex shaping, font fallback, cross-machine metrics guarantee, or PDF/A claim.

It generates a same-named `.png` preview alongside the PDF using the shared Skia page painter.

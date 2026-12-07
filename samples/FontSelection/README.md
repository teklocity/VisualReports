# Font Selection — executable C# example

Run from the Visual Reports solution root:

```powershell
dotnet run --project samples/FontSelection -c Release -- artifacts/examples/FontSelection.pdf
```

This example uses the supported portable PDF Standard 14 families **Helvetica, Times, Courier**, with
bold/italic/underline styles. The generated PDF references standard font resources (`/BaseFont /Times-Roman`,
`/Courier`, etc.) as real PDF text, not rasterized images. No font binaries are embedded.

The current Designer Properties panel offers the same three families. This initial font selector is
**not** a complete installed-font chooser; proper custom font discovery, embedding, fallback and licensing
are open product requirements. The optional experimental Skia Unicode renderer does not yet support
per-field font-family overrides and will reject that scenario rather than silently substituting faces.

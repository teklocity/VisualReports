# Standard-14 PDF font proof

This is an executable developer-directed Visual Reports sample for all **twelve** built-in
Helvetica, Times and Courier faces (regular/bold/italic/bold-italic). It generates a
searchable two-page native-text PDF, with two ASCII glyph probes for each face.

```powershell
dotnet run --project samples/StandardFontProof -c Release -- artifacts/examples/StandardFontProof.pdf
```

For independent glyph advance verification, install **PyMuPDF** into a dedicated Python QA
environment and execute:

```powershell
python tools/verify_standard_font_pdf.py artifacts/examples/StandardFontProof.pdf
```

The verifier checks both spans for each face against PDF font names, exact text,
point sizes, glyph advances and baseline origins. It is an **optional diagnostic**,
not a new product runtime dependency. It does not prove OS font substitution,
Unicode shaping/embedding, printer fidelity or native Windows accessibility.

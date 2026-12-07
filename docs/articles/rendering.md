# Output-independent rendering

> Current baseline: [release status](release-status.md). Dated development evidence and earlier pending statements below describe their historical checkpoints; they do not override the current qualification ledger.

The historical implementation wrote report content to Windows Enhanced Metafiles (EMF) then replayed EMF for printing or converted EMF to PDF. The new design deliberately has **no EMF stage**:

`Caller -> section execution -> field measurement -> composed pages -> direct PDF writer / Preview / Windows printer adapter`

All geometry is expressed in PDF points, using a top-left origin in composed pages. The PDF writer converts top-left coordinates to PDF's bottom-left origin. Preview consumers read the same composed-page model. The Avalonia preview uses platform font substitution. For text operations it aligns glyphs to the composed PDF baseline using the measured first-line Avalonia text baseline (rather than assuming the baseline sits one font-size below the top). **Typeface outlines and glyph advance widths are still not guaranteed to match the PDF Standard-14 faces.**

## Standard-14 substitute advances (VR-007/VR-011)

The direct PDF writer emits unkerned `Tj` strings using fixed Standard-14
font advance tables. Avalonia otherwise applies OpenType kerning by default
when rendering locally installed substitutes. That could shorten text such as
`AV To Wa` by several points compared with the same direct PDF text run.
The interactive Preview and the Designer's text fields/chart captions now
**disable OpenType `kern` for portable Standard-14 text**. This preserves
individual font advances and much closer width alignment without changing
report definitions or the immutable composed-page model. Explicitly selected
installed fonts retain their normal shaping; this is not a global typography
switch.

The new `StandardFontWidthAudit` compares **96 real Avalonia text layouts**
(12 PDF faces × 2 sizes × 4 ASCII samples) against the independent built-in
PDF width calculations. Run the Linux diagnostic with
`VR_PDF_WIDTH_SMOKE_OUTPUT=/path/to/font-audit.txt` and
`VR_AUTO_EXIT_AFTER_SMOKE=1`, or run `windows/Run-Windows-Ux-Smoke.ps1`
for a Windows-local TSV beside the PASS result. A successful diagnostic
means **measurements were captured**, not that all 96 are equivalent on
that operating system. The TSV includes substitute family, both measured
widths, point drift, and percentage drift; a 0.5-point or 2% difference is
flagged as an **advisory** for native-platform review. Exact font outlines,
non-ASCII shaping, OS fallback, physical print output and embedded-font
licensing remain unaccepted.

The baseline PDF output now supports the portable Standard 14 families Helvetica, Times and Courier (with regular/bold/italic/bold-italic) using ASCII glyph metrics. Supporting Unicode, embedding fonts, sophisticated wrap and right-to-left shaping, advanced charting, comprehensive image formats and precise on-printer reproduction will require a professionally evaluated text/graphics stack. Do not treat the custom minimal PDF emitter as a preferred permanent dependency or general PDF solution.

## Rendering quality gates still required

1. Cross-platform typography, font availability and font embedding.
2. Image and chart fidelity: nine vector chart kinds and six multi-series layouts are implemented; historical Visual Charts feature parity, advanced chart customizations and production image codecs remain open.
3. Widow/orphan, split fields, repeated headers, footer interaction and page transition edge cases.
4. Preview-vs-PDF and PDF-vs-printer geometric comparisons at multiple scaling settings.
5. Large-report memory/backpressure and streaming.
6. Accessibility, language, metadata, document standards, and PDF/A requirements.

## Experimental font-backed PDF rendering

An **optional, separate** `VisualReports.Rendering.Skia` adapter now tests PDF text generated
from a locally installed system font. Unlike the baseline Helvetica writer, the adapter uses
`SkiaTextMetrics` to measure the same typeface and face (regular/bold/italic/bold-italic)
that `SkiaPdfWriter` renders. The host application explicitly selects the handler and writer;
there is no change to the unbanded execution contract.

See [Typography experiment](typography-experiment.md) and
`samples/UnicodeTypography`. Only uncomplicated
LTR Latin/Greek/Cyrillic runs are tested; complex shaping, font fallback, reliable
cross-machine output, PDF/A, printing and license/provenance authorization remain open.
The Avalonia designer still uses a platform preview substitute and **is not typography-parity
validated**. Selecting the alternate PDF renderer is not an architectural commitment.

## Interactive executed-report Print Preview

`VisualReports.Preview.Avalonia` consumes the immutable `ComposedReport` output from real caller-controlled section execution. It provides a paginated Avalonia window with page navigation, zoom and PDF export, and shares its drawing adapter with the designer's layout Preview tab. Print Preview now has an engineering Windows native GDI printing adapter and an interactive Print action; see [Direct Windows printing](physical-printing.md). Native printer fidelity and paper output remain unaccepted. The adapter substitutes installed Arial/Times New Roman/Courier New (or Liberation equivalents) for the PDF Standard 14 faces. Visual matching to PDF, font fallback, high DPI and actual printer output are still open QA gates.


## Bounded decoded-picture reuse in interactive Preview

The `ReportPreviewWindow` can now reuse the **same decoded image** when identical
picture content appears on several composed pages. The preview-only
`PreviewBitmapCache` owns up to **16 distinct images** and up to **16,000,000
decoded pixels** (approximately 64 MiB for four-byte pixels). Pictures beyond
those limits are decoded only for the current page and disposed when that page
is replaced. Closing the preview disposes all retained decoded pictures.
Within-page duplicate pictures continue to share one bitmap as before. Failed
page rendering retains the previous page, and the window releases its shared
cache even if the initial page fails to construct. If rendering a new page
fails after decoding one or more new images, those newly inserted cache entries
are rolled back; images belonging to the still-visible page remain intact.

This is a **VR-010 resource optimization**, not a claim that decoding, renderer
memory, GPU backing, or physical printing have passed native Windows acceptance.
Memory use of a full report may be higher than the cache budget because of the
active page, fonts, other controls and drawing surfaces. The Linux GUI lifecycle
smoke verifies 240 cross-page navigations, one decode for a repeated picture,
cache reuse, the distinct-image entry and decoded-pixel limits, successful disposal,
failed-page cache-insertion rollback and a safe subsequent retry. Native Windows GPU and long-duration soak checks remain open.


## Streaming and transactional local PDF exports (VR-008/VR-010)

`PdfWriter.Write(report, stream)` now writes the serialized PDF objects directly to
any writable destination stream, **including non-seekable streams**. The writer
computes its cross-reference offsets from bytes emitted; it does not allocate a
second complete output `MemoryStream`. **Each page-content stream and each
unique image XObject is now preflighted and discarded, then encoded on demand
when that PDF object is written.** The serializer retains object identifiers,
small PDF dictionaries and the caller's `ComposedReport` (including original
image payloads), **not an encoded copy of every PDF page and image**. Preflight
must finish successfully before the destination stream is touched; the second
encoding pass trades some CPU time for lower retained memory. This is not a
bounded-memory end-to-end reporting pipeline: the complete composed report
still occupies memory. The `PdfWriter.ToBytes` convenience API must also hold
its final output byte array.

For ordinary **local files**, the Designer's layout-proof PDF export and
executed-report Print Preview now use `LocalAtomicFile.WriteAsync` and a PDF
writer callback. The writer fills a temporary sibling; only a successfully
closed and flushed PDF is renamed over the destination. An exception leaves an
existing local PDF unchanged and removes the incomplete temporary file.
Application code may use the same pattern:

```csharp
await LocalAtomicFile.WriteAsync(outputPath, stream =>
{
    PdfWriter.Write(composedReport, stream);
    return Task.CompletedTask;
});
```

For storage providers **without a local filesystem path**, the UI encodes the
PDF in memory before opening the provider's write stream. No atomic replacement
claim is made for such providers. Font-aware experimental Skia PDFs also use the
local atomic-file callback, but font licensing, substitution and PDF embedding
remain separate approval topics. This change does not implement printer spooling.

The regression suite checks non-seekable output streams, large-document xref
offsets, the fail-before-output preflight invariant even for a bad last page,
atomic replacement, cancellation and post-write exceptions without changing an
existing destination. Six executable reference PDFs remain **byte-for-byte
unchanged**. An opt-in diagnostic (`VR_PDF_RESOURCE_DIAGNOSTIC=1` when running
`tests/VisualReports.SelfTests`) creates a 240-page/216,000-operation report
and records managed heap retention just as output begins, peak process working
set and elapsed time. This diagnostic is **advisory**, not a Windows acceptance
pass or a guarantee about peak native/GPU memory. Large-document resource
acceptance on native Windows remains open.

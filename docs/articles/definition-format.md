# Versioned report-definition format (experimental)

> Current baseline: [release status](release-status.md). Dated development evidence and earlier pending statements below describe their historical checkpoints; they do not override the current qualification ledger.

The `DefinitionJson` codec introduces a candidate new `.vr.json` definition. This is **not** the original VB6 binary `.vrd` format. The first supported format version is `1`, with a stable marker `"format": "visualreports.definition"`. The codec supports the built-in text, line, rectangle, picture and chart field definition types and rejects unknown versions, extraneous properties or unknown field types rather than silently discarding information.

The November 5 product-owner amendment requires preservation of observable historical behavior alongside modern improvements (see `engineering/ADR-20261105-MODERN-V1-SCOPE-AMENDMENT.md`). Binary COM interoperability and `.vrd` conversion remain separate, unapproved decisions; neither is silently rejected nor promised. The JSON format is still **provisional** pending separate approval of the serialization/API compatibility policy; release scope approval does not freeze the schema. Do not treat this version number as a permanent backwards-compatibility commitment yet.

For ordinary local saves the Designer now compares the destination bytes against the last opened or saved SHA-256 digest before committing a replacement. An external modification or deletion blocks Save and preserves the disk version; Save As to a different name remains available. This is an optimistic precommit check, **not** a race-free distributed file lock, and nonlocal storage providers cannot offer the same transactional protection.

See the actual saved sample in `samples/definitions/invoice-sample.vr.json`, generated from the same definition that produced the sample PDF.

A minimal example:

```json
{
  "format": "visualreports.definition",
  "version": 1,
  "name": "Simple report",
  "page": {
    "width": 612,
    "height": 792,
    "marginLeft": 48,
    "marginTop": 48,
    "marginRight": 48,
    "marginBottom": 48
  },
  "sections": [
    {
      "name": "Detail",
      "height": 28,
      "keepTogether": true,
      "expandable": false,
      "fields": [
        {
          "typeId": "text",
          "name": "Customer",
          "bounds": { "x": 0, "y": 0, "width": 300, "height": 20 },
          "fontSize": 11,
          "defaultValue": "",
          "wordWrap": true
        }
      ]
    }
  ]
}
```

The page usable height is derived at runtime from physical dimensions and margins; it is deliberately not stored in the document.

## Optional local installed font name

A text field may include `"fontName": "<installed family>"` in addition to its normal
font size/style attributes. This is an opt-in installed-family name and does **not**
bundle a font, guarantee its availability or assert embedding rights. The parser accepts
this property only on a text field; legacy definitions without `fontName` keep the
standard PDF family behavior. A local Skia adapter is required to render/export a
nonstandard installed name. The direct PDF backend intentionally rejects such fields
rather than substituting a different family.


## Text Limit Size and text border fields

Text definitions may include `"limitSize"` (default `false`), `"borderVisible"` (default `false`), `"borderWidth"` (default `1` typographic point), `"borderColor"` (nullable; defaults to `foreColor`), and `"textBorderStyle"` (default `0` = Solid). `textBorderStyle` deliberately uses the original numeric mapping: `0` Solid, `1` Dash, `2` Dot, `3` DashDot, `4` DashDotDot, `5` Transparent, `6` InsideSolid. These keys are valid on text fields only, except the shared border keys also used by rectangle fields. The rectangle field keeps its independent `borderStyle` (`StrokeStyle`) format. Unknown and wrong-type metadata fail closed.

When wrapping is disabled and `limitSize` is false, text may extend outside its defined box. When it is true, rendered text is truncated using output metrics without adding an ellipsis. Wrapping takes priority when enabled. This text-level behavior does not make existing data-bound or legacy binary definitions automatically migratable.

# Historical Northwind portraits — recovered from the owner's legacy archive

**November 6, 2026 — correction of an image extraction defect.**

The nine employee portrait images under `src/VisualReports.Samples/Assets/northwind-employee-*.png`
were recovered from the owner-provided original Visual Reports archive `projects.zip`, specifically
`projects/reportwriter/db/NWIND.MDB`. The previously packaged PNGs looked scrambled because the
initial binary-carving extraction included Jet4 MDB 16-byte **database page headers** between the
segments of each 4-bit BMP image. Although those PNGs decoded successfully, they did not contain
correct pixel data. **This was a sample asset extraction defect, not corruption introduced by the
PDF renderer or Windows printer backend.**

The corrected assets were generated from their original bitmap streams by reconstructing the
payload across 2048-byte MDB pages and omitting the 16-byte page wrappers. The nine outputs were
visually reviewed, and `VisualReports.SelfTests` now pins their SHA-256 checksums so that a future
packaging error cannot silently reintroduce the broken images. The originals are low-resolution
192x223/224, 4-bits-per-pixel BMPs; conversion to 24-bit RGB PNG is lossless with respect to the
available historical pixel colors, but does not increase their inherent fidelity.

`engineering/scripts/restore_northwind_portraits.py` documents the one-time extraction process.
It is an internal recovery tool requiring a separate owner-supplied `projects.zip` and Python's Pillow.
It is **not** an application/runtime dependency, nor is the original Access database redistributed.

## Verification boundaries

The portraits appear in the legacy database in a stable stream order. This sample currently maps
those nine images to EmployeeIDs 1–9 **by stream order**. The exact photo-to-primary-key mapping
still requires independent database-row verification before a public release.

The original images' origin and redistribution rights also require explicit licensing review before
public publication; the license for the separate DemoDB JSON dataset does not automatically cover
these historical bitmap images.

## Release-safe sample fork (November 17, 2026)

The optional release-safe fork replaces all nine of these embedded image
resources with first-party *synthetic*, clearly labeled illustration assets.
Resource keys and dimensions remain stable to exercise the same picture field
composition, export and printer paths. The historical portraits remain available
only in the separately maintained, non-public private RC baseline.
No historical portrait binary is included in this fork's Samples project.
This is not a claim that public distribution of the old photos is permitted.

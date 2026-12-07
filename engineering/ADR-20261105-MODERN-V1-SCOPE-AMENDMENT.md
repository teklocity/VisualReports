# Accepted product-owner amendment — functional parity and printing

**Date:** 2026-11-05 | **Authority:** TEKlocity product owner | **Supersedes conflicting exclusions in:** `ADR-20261105-MODERN-V1-SCOPE.md` and `MODERN-V1-RELEASE-QUALIFICATION-20261105.md`.

The product owner clarified that modern Visual Reports is a **functional replacement and enhancement** of the legacy product, not a reduced-feature reinterpretation of it. The intended difference is a modern implementation (C#/.NET/Avalonia instead of VB6) **plus more capabilities**. Preserve legacy **user-observable/reporting functionality**, including physical printing, even when an implementation mechanism changes. Compatibility of VB6 binaries, internal code, automation components and old proprietary serialized formats requires explicit separate engineering decisions; do not confuse lack of binary compatibility with removal of functional parity.

**Mandatory P0: direct physical printing from Print Preview.** Preview has a Print action and must offer printer selection, correct physical paper/orientation/margins, all/current/range selection, printer-managed copies and duplex where supported, no intermediate PDF-viewer step, cancellation and error handling. Production acceptance requires verified native Windows spool and physical-printer output. The current GDI path is an engineering candidate until that evidence is collected.

**Legacy feature verification:** maintain a capability inventory covering report elements and properties, report execution behaviors, page setup, output, printing, and Visual Charts. Any inability to verify a legacy behavior is an OPEN GAP—not an approved v1.0 omission. Deferrals require explicit product-owner approval.

This amendment establishes requirements; it does **not** close the physical-printing gate, approve full `.vrd` import, approve the public release, or assert physical output matches the PDF.

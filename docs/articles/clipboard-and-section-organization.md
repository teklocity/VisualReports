# Clipboard and section organization

> Current baseline: [release status](release-status.md). Dated development evidence and earlier pending statements below describe their historical checkpoints; they do not override the current qualification ledger.

**Status:** Controlled engineering increment. The new command contracts are not yet approved as stable public extension APIs. This guide describes verified behavior, not a general-purpose OS clipboard integration.

## Unbanded execution invariant

Visual Reports does not schedule report sections. Named sections are independent reusable presentation units; the calling application explicitly invokes `PrintSection(name)` and supplies runtime values. Reordering sections in the designer changes their display and serialized order **only**. Renaming a section changes its developer-facing name: applications using the old name must be updated. The designer presents this consequence in the inspector.

## Document-local clipboard

With a field selected, use **Edit → Copy** (Ctrl+C), **Cut** (Ctrl+X), or **Paste** (Ctrl+V) while focus is outside the property text boxes. Clipboard scope is one open report editor, not the system clipboard and not an interoperable serialization format. The clipboard is cleared when a new report definition is opened. Moving to another section in the same document retains it.

Copy does not change the definition or the undo stack. Cut removes selected fields as one undoable operation. Paste adds new field definitions into the active section, with fresh case-insensitive unique names such as `Title_Copy`, and offsets the group by 12 points horizontally and vertically on each successive paste. Pasted objects preserve their type, bounds relative to each other, formatting, and drawing order.

All mutations are validated before they commit. A paste that would violate a page boundary or fixed-height section is rejected **atomically**: no partial field is inserted, no undo entry is made, and no paste offset is consumed. If another field type lacks a registered editing/clipboard adapter, it is rejected explicitly; it must not be converted into a text field or lose properties silently.

## Section organization

Select a section in the Report Structure pane, then use **Up** or **Down** to change its design-time order. These commands are disabled at the first/last section. Undo and redo restore previous order. The new serialized section order is preserved by the current experimental JSON codec. In the right inspector, use **Section name → Rename section** to rename the selected section. This operation is undoable and must be reviewed against the calling application's use of `PrintSection`.

Section deletion is supported by the `DesignerDocument` model with a last-section invariant, but is **not exposed in the Avalonia shell** until an explicit confirmation design is approved. This avoids introducing destructive behavior without tested user feedback.

## Testing and important limits

The new model behavior has automated regressions for field type/style preservation, multi-selection, collision-safe naming, repeated paste, cross-section paste, validation rollback, cut undo, clipboard clearing on open, section reordering, renaming and section deletion. The full solution is compiled in Debug and Release; the running Linux Avalonia GUI is tested with an in-app routed-command smoke and an actual X11 Ctrl+C/Ctrl+V field duplication gesture.

Unresolved: native Windows acceptance, system clipboard interoperability, accessible command annunciation and keyboard navigation, rich inspector, paste-placement UI, field plugins, original `.vrd` import and production output fidelity. These are future work, not implicit features.

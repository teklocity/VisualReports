# Report field layout and editing

> Current baseline: [release status](release-status.md). Dated development evidence and earlier pending statements below describe their historical checkpoints; they do not override the current qualification ledger.

Visual Reports is an **unbanded** report writer. Its designer edits reusable named sections and fields; it does not schedule sections or retrieve data. Calling applications still decide when to call `PrintSection` and provide runtime values.

## Coordinate system

All field coordinates and dimensions use physical PDF points (72 points/inch), relative to the containing section. The report page determines the usable content width. Section height is fixed unless the section is expandable. Model validation rejects invalid geometry rather than silently clipping it.

## Selection and gestures

Click to select a field. Ctrl+click toggles additional fields within the same section. Drag a selected field to move the entire selection. The move is committed once on release and is one undo step. With snap enabled, the first selected field in section order is snapped to the grid; the same delta applies to every other selected field, preserving their offsets.

Text and rectangle fields have eight resize handles (corners and edges). Line fields have two horizontal endpoint handles because their height is zero. A resize preserves the edge opposite the manipulated handle and rejects any invalid definition state. Use keyboard arrows to nudge selected fields by one point, or Shift+arrows for six points when not editing text in a property box.

## Arrangement

The Format menu provides alignment, matching dimensions, distribution, and ordering. Primary size/distribute controls are also available on the command bar. Match size uses the first selected field in the section's saved order as an anchor. Distribution maintains the first and last selected centers and spaces intermediate centers evenly. Drawing-order commands move selected fields before or after other fields without changing field identities. All these operations participate in the existing undo/redo and definition validation boundary.

## Extensibility limitations

The experimental designer only implements editing adapters for text, line and rectangle definitions. Custom runtime field types remain supported through the engine's field-handler registry but do not automatically gain a design-time editor. No public plugin API is yet finalized. JSON schema v1 is experimental; original binary `.vrd` compatibility has not been implemented. GUI and renderer behavior are not yet release accepted.

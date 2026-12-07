# Visual Reports designer — contract and lifecycle

The designer operates on reusable `ReportDefinition` data, with a single view of all named sections.
It does not supply data or choose which sections print during a real execution; these remain application responsibilities.

`VisualReports.Designer.Model.DesignerDocument` is a UI-neutral editing session. It validates and commits changes to immutable-style records and records one undo snapshot per completed edit. Interactive drag is previewed on the canvas and committed once when the pointer is released. Text fields retain names, geometry, default text and font size; lines/rectangles expose geometry. Designer selection is not serialized into definitions.

The Avalonia shell renders a combined section design surface and maps field move/resize, section editing and alignment to the document model. The runtime engine and the PDF writer do not depend on the designer assembly.

Full legacy-designer parity and Windows UX acceptance remain OPEN. The JSON format and editor extension contracts remain provisional; see `engineering/STATUS.md`.

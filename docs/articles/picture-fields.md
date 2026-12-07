# Picture fields and runtime image values

Visual Reports preserves **developer-directed** image rendering: the host application supplies image bytes, chooses the section and decides when to call `PrintSection()`. The engine does not open files, consult a database or fetch images from a URL.

```csharp
using VisualReports.Core;
using VisualReports.Engine;

var definition = new ReportDefinition("Employee", new PageSettings(), [
    new SectionDefinition("Employee", 160, [
        new PictureField("Photo", new FieldBounds(10, 5, 150, 140), PictureFit.Contain)
    ])
]);
var report = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn());
report.SetValue("Employee", "Photo", new PictureData(
    File.ReadAllBytes("employee.jpg"), "image/jpeg"));
report.PrintSection("Employee");
var output = report.Finish();
```

The example reads a file in **host application code**, never inside the engine. `PictureData` holds an immutable copy of the encoded bytes. The engine emits output-neutral `DrawPicture` operations; PDF writes native image XObjects, without EMF conversion. Preview and printing consume already-composed pages.

## Picture fitting and original Auto Size Image behavior

- **Auto Size Image off (default for existing definitions):** `Contain` preserves aspect ratio inside the configured field bounds; `Stretch` fills the configured rectangle. Existing `.vr.json` picture fields without an `autoSizeImage` property retain this exact behavior.
- **Auto Size Image on:** reproduce the original `PictureBox.AutoSize`/`AutoSizeImage` behavior by positioning the image at the picture field's X/Y and using its **natural size**, independently of the configured Width, Height or Fit. The current deterministic screen basis is **96 DPI**: each pixel is `72/96 = 0.75` typographic points. A 180 × 160 px picture occupies 135 × 120 pt. This is not an image-density/EXIF-aware conversion; alternative embedded DPI and displays need separate compatibility review.
- An image's actual measured bottom (`field.Y + natural height`) expands the runtime **section height** when `Expandable` is enabled. This can move following printed sections down and can fragment an image across multiple pages. Every fragment retains the full original image destination geometry and receives a clip region; it must not be scaled to its fragment size.
- If the natural image extends beyond the section's defined height while the section is **not Expandable**, composition fails explicitly instead of silently overlapping the next section. `KeepTogether` still requires the full section to fit within one page.
- A picture with no supplied runtime value remains blank and reserves its original design-time bounds. Auto Size never mutates the saved definition.

In the Designer, **Insert → Picture** (or drag the Picture toolbar item) creates an undoable image field. New picture insertions enable Auto Size by default, matching the historical Designer's initial picture setting; the inspector allows it to be toggled. The **Image scaling** selector is used only when Auto Size is off. Designers still display a fixed-size field selection/placeholder because real runtime bytes may be unknown until execution. A **Sample asset key** is an optional logical identifier for first-party demonstrations—not an embedded image, path, URI, implicit data binding or file-read instruction.

## Known restrictions and qualification

Current image input is limited to supported 8-bit RGB JPEG/PNG, with limits of 16 MiB encoded data and 20 million pixels. Transparent RGBA, palette and grayscale/interlaced PNG, CMYK JPEG, SVG, animation, ICC color management and production image optimization are not established features. Unsupported input must fail explicitly. Embedded image DPI/EXIF is not yet used for natural-size calculation.

Cross-output acceptance for this new feature (Designer → Preview → PDF → actual printer), representative native Windows sizes, and Windows DPI/responsiveness remain **PENDING**; passing engine/model tests does not establish production release acceptance. A full site DocFX build and licensing review also remain required.

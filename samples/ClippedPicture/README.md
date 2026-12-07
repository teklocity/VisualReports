# Picture fragment across an expandable section

Run:

```powershell
dotnet run --project samples/ClippedPicture -c Release -- artifacts/examples/ClippedPicture.pdf
```

One image is positioned through `SetValue()` and explicitly printed with `PrintSection()`.
It is cropped at the page boundary without changing its full destination size or image bytes.
The PDF retains real image XObjects and clipping paths, not an EMF intermediate.

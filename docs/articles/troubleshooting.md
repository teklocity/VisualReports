# Support and troubleshooting

| Symptom | First action |
|---|---|
| `NU1403` package content mismatch | Preserve the lock and logs; verify exact package SHA-256 and source mapping; restore to a clean isolated cache using the approved sources. Never edit contentHash to bypass validation. |
| `NU3004` unsigned package | Private first-party binaries are unsigned; verify their known hashes. Third-party signature requirements remain in force. Do not globally disable verification. |
| Native WinForms cannot compile | Use a Windows .NET 10 SDK with WindowsDesktop references. Build `VisualReports.WinForms.slnx`. Linux runtime is not supported for WinForms. |
| Blank or unavailable public-data report | Check the three raw JSON files and provenance under `samples/data/real-world/snapshot` (or the documented explicit override). Do not substitute test fixtures. |
| Gallery preview differs from designer layout preview | **Run sample preview** executes the sample's host code; the ordinary layout preview prints each section with defaults. |
| Missing glyphs or different line breaks | Use supported Standard-14 fonts for portable output; installed-font paths require an available licensed font and platform checks. |
| No printer / unsupported OS | Printing requires Windows and an available queue. Export PDF or cancel; no physical print is required to explore samples. |
| Cannot save a locally modified file | Designer preserves externally changed files. Use Save As with a different name. |
| Large report consumes memory | Use `HybridPageStore`; avoid enumerating and materializing all pages; dispose owners after workers end. |
| Local DocFX search doesn't work | Serve generated site over loopback HTTP rather than `file://`. |

For a defect report provide OS, .NET SDK, product/SDK version, exact command, a minimal synthetic report definition and sanitized logs. Do not submit customer data, credentials or proprietary source. See [release boundaries](release-status.md). The private review owner determines the support channel; a public SLA or security mailbox has not been established.

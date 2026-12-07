# Contributing (private review)

Use a branch; do not push to a release branch or publish artifacts. Install the .NET 10 SDK, restore via approved feeds, build headless/desktop (and Windows-only WinForms on Windows). Run the test executables and documentation checks in CI. Keep host-directed report composition, shared rendering, resource ownership and framework separation intact. Add regression and negative cases for changed behavior. New dependencies require provenance, license and vulnerability review. Do not commit build output, credentials, customer data, private recovery files or local caches.

Pull requests describe impact, requirements, changes, actual tests and gaps, platform limitations, documentation and compatibility. A passing CI job does not authorize release. See [release status](docs/articles/release-status.md).

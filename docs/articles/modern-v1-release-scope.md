# Modern v1.0 scope

Visual Reports 1.0.0 is a modern .NET 10 implementation of developer-directed reporting. Preserve original observable functionality within the approved scope while adding modern report definitions, charting, reusable framework-native previews, PDF output and Windows printing. The original COM/OCX binary interface and `.vrd` conversion are not part of this release. The public schema/API compatibility policy has not been frozen.

The current private Release Candidate production build is qualified within recorded scope. Documentation, independent developer onboarding, enterprise integration, full SDK accessibility, installation lifecycle, licensing/signing and owner publication approval remain closure gates. See [current release status](release-status.md).

Local Designer Save detects external changes or deletion based on file fingerprints; it does not overwrite a changed destination. Save As to a different path remains available. This is an optimistic precommit check, not a race-free distributed lock. Nonlocal provider outputs may lack the same atomicity.

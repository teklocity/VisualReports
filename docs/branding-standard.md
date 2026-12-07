# TEKlocity documentation identity — proposed standard

Status: PRIVATE REVIEW, not an approved corporate identity or trademark clearance. Product owner visual acceptance required. The existing Visual Reports application icon is reused unchanged; the product icon and engineering screenshots remain subject to the provenance gate in NOTICE. No official corporate logo was supplied, so TEKlocity is represented as text, not a newly invented corporate mark.

## Reusable theme

- Shared DocFX 2.81.0 template layer: `templates/teklocity/public/main.css`, applied after `default` and `modern`. After generation, run `python tools/apply_docfx_brand.py docs/_site` (also invoked by Windows Build-DocFX and CI). The finalizer provides a content-hashed external stylesheet, matching inline fallback and explicit 34 × 34 logo dimensions on every page. Use the finalizer with the shared template on other products.
- Navy `#153A56`, blue `#266E96`, teal `#65B0B1` derived from the existing Visual Reports icon; proposed shared palette, not a previously established corporate standard.
- Light ink `#18374C`, muted `#435D70`, link `#215E83`; dark ink `#E5F2FA`, muted `#BFD0DC`, link `#9ED8F3`.
- System typography: Segoe UI with local sans-serif fallback. No remote font requests, tracking, external CSS or JS added.
- Native DocFX navigation, search, theme selection, API and code-copy functions retained. Homepage uses responsive cards and meaningful image alt text. Focus-visible and forced-colors rules included. Actual browser/device and assistive technology acceptance still required.
- For another product, copy the shared template directory, configure its own `_appTitle`, `_appName`, `_appLogoPath`, `_appFaviconPath`, `_appFooter` and `_enableSearch` in `docfx.json`, and use the same `tk-*` content classes where appropriate. Do not copy Visual Reports product artwork or release text into unrelated products. EDIParser and Archy are not changed by this increment.
- Use the same product icon, name, tagline and release qualifiers in the repository README and documentation. Keep source paths relative so deployment under a GitHub Pages project subpath remains possible; public hosting is not authorized.

## Verification

`python tools/check_docfx_brand.py docs/_site` checks generated search index, branding assets, homepage, relative links and stylesheet identity. Run the normal link and API gates too. A clean HTML build and static contrast checks do not prove rendered appearance, search interaction, keyboard behavior or mobile usability. Obtain owner browser review at desktop and narrow widths in light/dark before accepting the theme.

Hosted CI also executes `python tools/check_docfx_browser.py docs/_site-portable` after installing Playwright Chromium; screenshots are retained privately. This is a real HTTP/browser check, distinct from static and offline layout evidence.

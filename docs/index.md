---
title: Visual Reports | Developer-directed reporting for .NET
_layout: landing
---
<div class="tk-home">
<section class="tk-hero" aria-labelledby="visual-reports">
  <div>
    <p class="tk-eyebrow">TEKlocity · Developer tools</p>
    <h1 id="visual-reports">Visual Reports</h1>
    <p class="tk-lead">Developer-directed reporting for .NET 10.</p>
    <p>Build professional reports with the application logic you already own. Visual Reports handles layout, pagination, charts, preview, PDF and Windows printing — without a separate reporting server.</p>
    <div class="tk-actions"><a class="tk-button" href="articles/programming-guide.md">Start building</a><a class="tk-button tk-button-secondary" href="articles/sample-gallery.md">Explore samples</a></div>
    <p class="tk-status">Visual Reports 1.0.0<br><a href="articles/release-status.md">Platform support and release information</a></p>
  </div>
  <figure class="tk-visual"><img src="assets/designer.png" alt="Actual Visual Reports Designer showing a report definition, sections and property grid"><figcaption>Design report definitions visually; execute them from your application.</figcaption></figure>
</section>
<section class="tk-section" aria-labelledby="execution-model">
<h2 id="execution-model">Your application controls the report.</h2>
<p>Define layout once. Compose sections in the order your business rules require. No automatic database bands or separate subreport engine are needed for hierarchical composition.</p>
<ol class="tk-flow">
<li><strong>01 · Define</strong> Create named sections, fields, page geometry and charts in a reusable definition.</li>
<li><strong>02 · Compose</strong> Assign values with <code>SetValue()</code> and emit sections with <code>PrintSection()</code>.</li>
<li><strong>03 · Deliver</strong> Preview composed pages, generate a PDF or use native Windows printing.</li>
</ol>
<p><a href="articles/execution-model.md">Explore the execution architecture →</a></p>
</section>
<section class="tk-section" aria-labelledby="developer-resources">
<h2 id="developer-resources">Find your development path</h2>
<div class="tk-grid">
<div class="tk-card"><h3><a href="articles/programming-guide.md">Developer guide</a></h3><p>From a first PDF to conditional sections, calculations and hierarchical reports.</p></div>
<div class="tk-card"><h3><a href="articles/designer-manual.md">Designer manual</a></h3><p>Create, edit and inspect reusable definitions, fields and layouts.</p></div>
<div class="tk-card"><h3><a href="articles/private-nuget-sdk.md">SDK integration</a></h3><p>Library-first SDK; headless .NET and native application hosting.</p></div>
<div class="tk-card"><h3><a href="articles/embedded-avalonia-preview.md">Avalonia Preview</a></h3><p>Host an in-process reusable viewer inside an Avalonia application.</p></div>
<div class="tk-card"><h3><a href="articles/embedded-winforms-preview.md">WinForms Preview</a></h3><p>Use native Windows controls and standalone preview forms.</p></div>
<div class="tk-card"><h3><a href="articles/host-lifecycle.md">Advanced integration</a></h3><p>Understand resource ownership, cancellation and safe hosting.</p></div>
</div>
<p>Use <strong>API Reference</strong> in the navigation for types and members, or read the <a href="articles/troubleshooting.md">troubleshooting guide</a>.</p>
</section>
<section class="tk-section" aria-labelledby="showcase">
<h2 id="showcase">See what Visual Reports can produce</h2>
<div class="tk-grid tk-grid-two">
<div class="tk-card"><img src="assets/dashboard.png" alt="Actual Visual Reports Sample Dashboard"><h3>Sample Dashboard</h3><p>17 Dashboard demonstrations and 15 Designer gallery samples.</p><a href="articles/sample-gallery.md">Explore the catalog</a></div>
<div class="tk-card"><img src="assets/embedded-avalonia.png" alt="Actual embedded Avalonia preview example"><h3>Application integration</h3><p>Native previews reuse the composed report; the Designer is not required.</p><a href="articles/embedded-avalonia-preview.md">Read the integration guide</a></div>
<div class="tk-card"><img src="assets/microsoft-preview.png" alt="Actual Microsoft financial review report preview"><h3>Microsoft financial review</h3><p>Five fiscal years, charts, financial statements and SEC filing provenance.</p><a href="assets/microsoft-financial.pdf">Open the six-page example PDF</a></div>
<div class="tk-card"><img src="assets/economy-preview.png" alt="Actual U.S. economic report preview"><h3>U.S. economic dashboard</h3><p>Nominal GDP and Treasury average interest rates using public snapshots.</p><a href="assets/us-economic.pdf">Open the four-page example PDF</a></div>
</div>
<p><a href="articles/real-data-showcase.md">Real-data sources and attribution</a> · <a href="assets/chart-catalog.pdf">Visual Charts catalog (PDF)</a></p>
</section>
<section class="tk-section" aria-labelledby="review-status">
<h2 id="review-status">Release information</h2>
<p>See supported platforms, known limitations and current distribution status. <a href="articles/release-status.md">Read the complete status.</a></p>
</section>
</div>

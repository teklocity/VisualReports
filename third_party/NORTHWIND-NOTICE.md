# Northwind sample data — attribution and distribution

The bundled `samples/data/northwind.sample.json` is a **curated, reduced subset** of the classic Northwind database for offline demonstration. It is not the complete original database and must not be described as such.

Upstream: `jpwhite3/northwind-SQLite3` (`https://github.com/jpwhite3/northwind-SQLite3`), classic Northwind sample data derived from Microsoft Northwind. The curated snapshot includes original company names, product names, and invoice records. Original Northwind JSON conversion: DemoDB (`https://northwind.demodb.dev/downloads/`), source revision `4f56e7f5906d` as identified in its public provenance statement. DemoDB identifies this Northwind export as MIT-licensed, with source at `https://northwind.demodb.dev/about/`.

The full dataset is **not bundled in this candidate package**. Developers can run `windows/Get-Northwind.ps1` to download and validate `samples/data/northwind.json`; after download, it is used offline by the Dashboard. Follow the upstream MIT attribution/license requirements when redistributing the complete export. Release legal review remains open.

This sample data is separate from `.vr.json` report layout definitions. Data retrieval and report parameter selection remain responsibilities of the host application; reports are composed with `SetValue()` and `PrintSection()`.

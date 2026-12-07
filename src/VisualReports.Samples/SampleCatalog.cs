using System.Globalization;
using System.Text;
using VisualReports.Core;
using VisualReports.Engine;

namespace VisualReports.Samples;

/// <summary>One executable, application-directed sample; a definition never schedules itself.</summary>
/// <param name="Id">Stable sample identifier.</param>
/// <param name="Title">User-facing gallery name.</param>
/// <param name="Description">Demonstrated reporting behavior.</param>
/// <param name="Definition">Editable report layout.</param>
/// <param name="Execute">Explicit application-controlled PrintSection sequence.</param>
public sealed record SampleCase(string Id, string Title, string Description,
    ReportDefinition Definition, Action<ReportExecution> Execute)
{
    /// <summary>Run this sample using an optional edited definition, preserving explicit execution.</summary>
    public Action<ReportExecution, SampleRunParameters>? ParameterizedExecute { get; init; }

    /// <summary>
    /// Run the exact same developer-directed sample into a synchronous page sink.
    /// Unlike Run(), the reporting engine does not retain previously completed pages.
    /// The sink owns disposal and (for printer jobs) final spool completion.
    /// </summary>
    public int RunTo(IComposedPageSink sink, ReportDefinition? definition = null,
        ITextMetrics? textMetrics = null, SampleRunParameters? parameters = null)
    {
        ArgumentNullException.ThrowIfNull(sink);
        var execution = new ReportExecution(definition ?? Definition, FieldHandlerRegistry.BuiltIn(textMetrics), sink);
        if (ParameterizedExecute is { } runWithParameters)
            runWithParameters(execution, parameters ?? new SampleRunParameters());
        else Execute(execution);
        return execution.CompleteStreaming();
    }

    /// <summary>Execute report with optional runtime parameters, not stored in the report definition.</summary>
    public ComposedReport Run(ReportDefinition? definition = null, ITextMetrics? textMetrics = null,
        SampleRunParameters? parameters = null)
    {
        var execution = new ReportExecution(definition ?? Definition, FieldHandlerRegistry.BuiltIn(textMetrics));
        if (ParameterizedExecute is { } runWithParameters)
            runWithParameters(execution, parameters ?? new SampleRunParameters());
        else
            Execute(execution);
        return execution.Finish();
    }
}

/// <summary>Parameters belong to the host application, not the report definition.</summary>
public sealed record SampleRunParameters(int? OrderId = null);

/// <summary>First-party demonstrations of real original Visual Reports product concepts.</summary>
/// <remarks>
/// These are newly authored examples, not converted legacy .vrd reports.
/// The release-safe fork uses anonymized synthetic illustrations in place of historical images.
/// The legacy catalog is preserved separately for future parity work.
/// Business reports use local Northwind JSON; deliberate rendering stress tests remain synthetic.
/// </remarks>
public static partial class SampleCatalog
{
    private static readonly Lazy<IReadOnlyList<SampleCase>> Catalog = new(CreateSamples);
    /// <summary>Available editable examples, each with a real executable developer scenario.</summary>
    public static IReadOnlyList<SampleCase> All => Catalog.Value;

    /// <summary>Return original synthetic demo artwork by stable logical key, or null.</summary>
    public static PictureData? GetSampleImage(string? assetKey)
    {
        if (assetKey is null) return null;
        string file;
        if (assetKey.StartsWith("northwind-employee-", StringComparison.Ordinal) &&
            int.TryParse(assetKey.AsSpan("northwind-employee-".Length), out var employeeId) &&
            employeeId is >= 1 and <= 9)
            file = $"northwind-employee-{employeeId:00}.png";
        else if (assetKey == "demo-portrait") file = "demo-portrait.png";
        else if (assetKey == "demo-badge") file = "demo-badge.jpg";
        else return null;
        using var stream = typeof(SampleCatalog).Assembly.GetManifestResourceStream(
            "VisualReports.Samples.Assets." + file)
            ?? throw new InvalidOperationException($"Built-in image resource missing: {file}");
        using var mem = new MemoryStream(); stream.CopyTo(mem);
        return new PictureData(mem.ToArray(), file.EndsWith(".png", StringComparison.Ordinal) ? "image/png" : "image/jpeg");
    }

    /// <summary>Synthetic chart values for gallery preview; application supplies its own ChartData at runtime.</summary>
    public static ChartData GetSampleChart() => new([
        new("Software", 420, 1), new("Services", 310, 2), new("Support", 180, 3), new("Training", 90, 4)
    ]);

    private static PageSettings Page => new(612, 792, 42, 42, 42, 42);
    private static TextField T(string name, double x, double y, double width, string defaultValue = "",
        double size = 11, bool bold = false, double height = 18) =>
        new(name, new(x, y, width, Math.Max(height, size * 1.3)), size, defaultValue, true, bold);

    private static IReadOnlyList<SampleCase> CreateSamples()
    {
        var samples = new List<SampleCase>();
        // The same named section can print any number of times. Data acquisition is outside the engine.
        var customer = new ReportDefinition("Northwind customer directory", Page,
        [new("Header", 64, [T("Title", 0, 0, 450, "CUSTOMER DIRECTORY", 18, true),
            T("Columns", 0, 35, 510, "Customer                        City                        Country", 10, true),
            new LineField("ColumnRule", new(0, 59, 513, 0), new RgbColor(63, 84, 117), 1.3)]),
         new("Detail", 34, [T("Customer", 0, 2, 245, height: 30), T("City", 254, 2, 125, height: 30),
             T("Region", 396, 2, 112, height: 30)]),
         new("Footer", 24, [T("Summary", 0, 4, 500)])]);
        samples.Add(new("customers", "Northwind customer directory", "Actual Northwind customers with repeating sections and pagination", customer,
            r =>
            {
                r.PrintSection("Header");
                var rows = NorthwindRepository.Current.Data.Customers
                    .OrderBy(c => c.CompanyName, StringComparer.OrdinalIgnoreCase).ToArray();
                foreach (var row in rows)
                {
                    r.SetValue("Detail", "Customer", ReportText(row.CompanyName));
                    r.SetValue("Detail", "City", ReportText(row.City));
                    r.SetValue("Detail", "Region", ReportText(row.Country));
                    r.PrintSection("Detail");
                }
                r.SetValue("Footer", "Summary", $"Customers: {rows.Length} - application-calculated");
                r.PrintSection("Footer");
            }));

        var invoice = new ReportDefinition("Invoice and pagination", new PageSettings(612, 480, 42, 30, 42, 32),
        [new("Header", 55, [T("Title", 0, 0, 450, "INVOICE 10842", 18, true),
            T("Columns", 0, 32, 510, "Line                  Item description                            Amount", 10, true),
            new LineField("ColumnRule", new(0, 52, 513, 0), new RgbColor(63, 84, 117), 1.3)]),
         new("Detail", 23, [T("LineNo", 0, 2, 45), T("Description", 90, 2, 280), T("Amount", 425, 2, 90)]),
         new("Footer", 25, [T("Page", 0, 4, 330, "Developer-controlled page footer")]),
         new("Totals", 31, [T("Total", 300, 5, 210, "", 13, true)])]);
        samples.Add(new("invoice", "Pagination stress test", "Purpose-built 37-line synthetic invoice exercising pagination callbacks", invoice,
            r =>
            {
                r.SetPageFooter("Footer");
                r.PrintFooter += current =>
                {
                    current.SetValue("Footer", "Page", $"Invoice 10842  /  Page {current.PageNumber}");
                    current.PrintSection("Footer");
                };
                r.PrintSection("Header");
                decimal total = 0;
                for (var i = 1; i <= 37; i++)
                {
                    var cost = 4.25m + i * .45m;
                    r.SetValue("Detail", "LineNo", i.ToString("00"));
                    r.SetValue("Detail", "Description", $"Service item {i:00}");
                    r.SetValue("Detail", "Amount", cost.ToString("0.00"));
                    r.PrintSection("Detail");
                    total += cost;
                }
                r.SetValue("Totals", "Total", "Total: $" + total.ToString("0.00"));
                r.PrintSection("Totals");
            }));

        // An actual Northwind invoice; use the same data/definition with a different
        // OrderID supplied by the dashboard. Never store OrderID or data in the layout.
        var northwindInvoice = new ReportDefinition("Northwind customer invoice", Page,
        [new("Header", 162, [
            T("Title", 0, 0, 490, "NORTHWIND TRADERS - INVOICE", 17, true),
            T("OrderNumber", 0, 26, 280, "", 13, true),
            T("OrderDate", 320, 28, 190, ""),
            T("Customer", 0, 54, 480, "", 12, true),
            T("ShipTo", 0, 76, 515, "", 10, height: 50),
            T("Columns", 0, 140, 515, "Qty    Product                                      Price     Disc.         Net", 9, true),
            new LineField("ColumnRule", new(0, 157, 513, 0), new RgbColor(63, 84, 117), 1.3)]),
         new("Detail", 27, [
            T("Qty", 3, 3, 40), T("Product", 51, 3, 258),
            T("Price", 309, 3, 66), T("Discount", 390, 3, 55),
            T("Net", 453, 3, 68)]),
         new("Totals", 76, [
            T("Subtotal", 302, 0, 216, "", 11, true),
            T("Freight", 302, 24, 216),
            T("GrandTotal", 302, 48, 216, "", 13, true)])]);
        samples.Insert(1, new SampleCase("northwind-invoice", "Northwind customer invoice",
            "Choose a real Northwind order; joined products, quantities, discounts and freight",
            northwindInvoice, r => PrintNorthwindInvoice(r, null))
        {
            ParameterizedExecute = (r, options) => PrintNorthwindInvoice(r, options.OrderId)
        });

        // The legacy Demo/VB PrintEmployeeReport used Northwind Employees.Photo.
        // This public-review fork uses nine first-party synthetic illustrations.
        // Resource keys remain identical; images are not stored in report definitions.
        var picture = new ReportDefinition("Northwind employee directory", Page,
        [new("Header", 63, [T("Title", 0, 1, 485, "NORTHWIND / EMPLOYEE DIRECTORY", 17, true),
            T("SubTitle", 0, 31, 490, "Sales team  |  Synthetic employee illustrations", 10),
            new LineField("HeaderRule", new(0, 58, 513, 0), new RgbColor(63, 84, 117), 1.4)]),
         new("Employee", 163, [
             new RectangleField("PhotoFrame", new(0, 3, 113, 143), new RgbColor(242, 247, 252),
                 BorderColor: new RgbColor(184, 201, 219)),
             new PictureField("Photo", new(4, 7, 105, 135), PictureFit.Contain),
             T("Name", 131, 12, 370, "", 16, true),
             T("Department", 131, 48, 360, "", 11),
             T("Location", 131, 74, 360, "", 10),
             T("Phone", 131, 99, 360, "", 10),
             new LineField("EmployeeRule", new(0, 156, 513, 0), new RgbColor(214, 222, 233), .9)
         ], KeepTogether: true)]);
        samples.Add(new("picture", "Northwind employee illustrations",
            "First-party synthetic illustrations demonstrating employee picture fields", picture,
            r =>
            {
                r.PrintSection("Header");
                foreach (var employee in NorthwindRepository.Current.Data.Employees.OrderBy(e => e.EmployeeID))
                {
                    r.SetValue("Employee", "Photo", GetSampleImage($"northwind-employee-{employee.EmployeeID}"));
                    r.SetValue("Employee", "Name", ReportText($"{employee.FirstName} {employee.LastName}"));
                    r.SetValue("Employee", "Department", ReportText(employee.Title ?? "Northwind team"));
                    r.SetValue("Employee", "Location", ReportText(employee.City ?? "Northwind Traders"));
                    r.SetValue("Employee", "Phone", ReportText(employee.HomePhone ?? ""));
                    r.PrintSection("Employee");
                }
            }));

        // Charts remain runtime values; the definition only specifies named chart positions and styles.
        var chartReport = new ReportDefinition("Sales charts", Page,
        [new("Header", 57, [T("Title", 0, 1, 505, "CATEGORY SALES ANALYSIS", 18, true),
            T("Description", 0, 34, 500, "Charts are supplied and printed by the caller", 10)]),
         new("Bars", 235, [new ChartField("RevenueBars", new(5, 10, 510, 210), ChartKind.Bar)]),
         new("Pie", 235, [new ChartField("RevenuePie", new(5, 10, 510, 210), ChartKind.Pie)])]);
        samples.Add(new("charts", "Sales charts", "Bar and pie chart fields, vector PDF and application-owned ChartData", chartReport,
            r =>
            {
                var values = new ChartData(NorthwindRepository.Current.CategorySales()
                    .Select((c, i) => new ChartPoint(c.Category, (double)c.Revenue, i + 1)).ToArray());
                r.SetValue("Header", "Description", "Revenue from actual Northwind order details");
                r.PrintSection("Header");
                r.SetValue("Bars", "RevenueBars", values);
                r.PrintSection("Bars");
                r.SetValue("Pie", "RevenuePie", values);
                r.PrintSection("Pie");
            }));
        // Keep chart demonstrations together in both the Designer gallery and
        // the interactive Sample Dashboard so operators can discover them easily.
        AddChartShowcaseSamples(samples);

        // Mirrors the legacy chart demonstration's combined aggregate table + chart
        // instead of treating every chart as an independent page/report.
        var overview = new ReportDefinition("Northwind sales overview", Page,
        [new("Title", 75, [
            T("Heading", 0, 0, 510, "NORTHWIND  /  SALES OVERVIEW", 19, true),
            T("Tagline", 0, 32, 510, "Sales performance  -  order-line revenue net of discount", 10),
            new LineField("TitleRule", new(0, 67, 514, 0), new RgbColor(38, 74, 125), 2.0)
        ]),
         new("Kpis", 84, [
            new RectangleField("Card1", new(0, 1, 122, 72), new RgbColor(230, 240, 250), BorderVisible: false),
            new RectangleField("Card2", new(131, 1, 122, 72), new RgbColor(230, 240, 250), BorderVisible: false),
            new RectangleField("Card3", new(262, 1, 122, 72), new RgbColor(230, 240, 250), BorderVisible: false),
            new RectangleField("Card4", new(393, 1, 121, 72), new RgbColor(230, 240, 250), BorderVisible: false),
            T("RevenueLabel", 8, 9, 107, "NET REVENUE", 8, true),
            T("Revenue", 8, 34, 110, "", 15, true),
            T("OrdersLabel", 139, 9, 110, "ORDERS", 8, true),
            T("Orders", 139, 34, 110, "", 15, true),
            T("CustomersLabel", 270, 9, 108, "CUSTOMERS", 8, true),
            T("Customers", 270, 34, 108, "", 15, true),
            T("AverageLabel", 401, 9, 108, "AVG. ORDER", 8, true),
            T("Average", 401, 34, 106, "", 15, true)
        ]),
         new("Charts", 255, [
            T("BarTitle", 5, 3, 235, "SALES BY CATEGORY", 11, true),
            T("PieTitle", 274, 3, 235, "REVENUE SHARE", 11, true),
            new ChartField("Bars", new(2, 26, 252, 212), ChartKind.Bar),
            new ChartField("Pie", new(264, 26, 248, 212), ChartKind.Pie)
         ]),
         new("TableHeader", 40, [
            T("TableTitle", 0, 0, 513, "CATEGORY BREAKDOWN", 11, true),
            T("CategoryColumn", 2, 19, 255, "CATEGORY", 9, true),
            T("RevenueColumn", 335, 19, 172, "NET REVENUE", 9, true),
            new LineField("ColumnRule", new(0, 38, 514, 0), new RgbColor(63, 84, 117), 1.2)
         ]),
         new("TableRow", 22, [
            T("Category", 2, 2, 295, "", 10),
            T("Revenue", 335, 2, 170, "", 10),
            new LineField("RowRule", new(0, 21, 514, 0), new RgbColor(226, 232, 239), .5)
         ]),
         new("GrandTotal", 28, [
            new LineField("TotalRule", new(0, 1, 514, 0), new RgbColor(38, 74, 125), 1.3),
            T("GrandTotal", 300, 9, 207, "", 11, true)
         ]),
         new("Footnote", 26, [
            T("Source", 0, 5, 510, "Northwind sample data  |  totals computed by host application", 8)
         ])]);
        samples.Add(new("overview", "Northwind sales overview",
            "One-page executive overview combining revenue metrics, two charts and a reconciled category table",
            overview, r =>
            {
                var db = NorthwindRepository.Current.Data;
                var categories = NorthwindRepository.Current.CategorySales().ToArray();
                var revenue = categories.Sum(x => x.Revenue);
                var joinedOrders = db.OrderDetails.Select(x => x.OrderID).Distinct().ToHashSet();
                var count = joinedOrders.Count;
                var servedCustomers = db.Orders.Where(o => joinedOrders.Contains(o.OrderID))
                    .Select(o => o.CustomerID).Distinct().Count();
                r.PrintSection("Title");
                r.SetValue("Kpis", "Revenue", $"${revenue:N0}");
                r.SetValue("Kpis", "Orders", $"{count:N0}");
                r.SetValue("Kpis", "Customers", $"{servedCustomers:N0}");
                r.SetValue("Kpis", "Average", $"${(count == 0 ? 0 : revenue / count):N0}");
                r.PrintSection("Kpis");
                var chartData = new ChartData(categories.Select((row, i) =>
                    new ChartPoint(ReportText(row.Category), (double)row.Revenue, i + 1)).ToArray());
                r.SetValue("Charts", "Bars", chartData);
                r.SetValue("Charts", "Pie", chartData);
                r.PrintSection("Charts");
                r.PrintSection("TableHeader");
                foreach (var row in categories)
                {
                    r.SetValue("TableRow", "Category", ReportText(row.Category));
                    r.SetValue("TableRow", "Revenue", $"${row.Revenue:N2}");
                    r.PrintSection("TableRow");
                }
                r.SetValue("GrandTotal", "GrandTotal", $"TOTAL: ${revenue:N2}");
                r.PrintSection("GrandTotal");
                r.SetValue("Footnote", "Source", NorthwindRepository.Current.IsFullSnapshot
                    ? "Full Northwind dataset  |  reconciled historical order lines"
                    : "Bundled Northwind subset  |  download full data for extended results");
                r.PrintSection("Footnote");
            }));

        var labels = new ReportDefinition("Mailing labels", Page,
        [new("Label", 52, [T("Recipient", 0, 2, 300, ""), T("Address", 0, 21, 350, "")])]);
        samples.Add(new("labels", "Northwind mailing labels", "Actual customer addresses; repeated application-directed label sections", labels,
            r =>
            {
                foreach (var customer in NorthwindRepository.Current.Data.Customers.OrderBy(c => c.CompanyName))
                {
                    r.SetValue("Label", "Recipient", ReportText(customer.CompanyName));
                    r.SetValue("Label", "Address", ReportText($"{customer.Address}, {customer.City} {customer.PostalCode}  {customer.Country}"));
                    r.PrintSection("Label");
                }
            }));

        var memo = new ReportDefinition("Expandable memo", new PageSettings(612, 410, 42, 38, 42, 38),
        [new("Header", 45, [T("Title", 0, 0, 480, "SERVICE MEMORANDUM", 16, true)]),
         new("Memo", 80, [T("MemoText", 0, 0, 520, "", 11, false, 75)], Expandable: true)]);
        samples.Add(new("memo", "Expandable memo", "Long developer-supplied text continues across pages", memo,
            r =>
            {
                r.PrintSection("Header");
                r.SetValue("Memo", "MemoText", string.Join(" ", Enumerable.Repeat(
                    "A reusable section can grow while the application controls report sequence and data.", 95)));
                r.PrintSection("Memo");
            }));

        var sales = new ReportDefinition("Sales summary", Page,
        [new("Header", 55, [T("Title", 0, 0, 490, "NORTHWIND / SALES BY CATEGORY", 17, true),
            T("Columns", 16, 32, 490, "PRODUCT                                                        NET REVENUE", 9, true),
            new LineField("ColumnRule", new(0, 52, 513, 0), new RgbColor(63, 84, 117), 1.3)]),
         new("Group", 35, [T("GroupName", 0, 4, 440, "", 13, true)]),
         new("Detail", 24, [T("Product", 16, 2, 320), T("Revenue", 370, 2, 136)]),
         new("Subtotal", 27, [T("GroupTotal", 300, 4, 205, "", 11, true)]),
         new("Note", 45, [T("Warning", 10, 10, 475, "")])]);
        samples.Add(new("sales", "Northwind sales by category", "Northwind sales subtotals, group headers and conditional sections", sales,
            r =>
            {
                r.PrintSection("Header");
                var db = NorthwindRepository.Current.Data;
                var products = db.Products.ToDictionary(p => p.ProductID);
                foreach (var category in db.Categories.OrderBy(c => c.CategoryName))
                {
                    var lines = db.OrderDetails.Where(d => products.TryGetValue(d.ProductID, out var p) &&
                            p.CategoryID == category.CategoryID)
                        .GroupBy(d => d.ProductID)
                        .Select(g => (Product: products[g.Key].ProductName, Revenue: g.Sum(d => d.NetAmount)))
                        .OrderByDescending(p => p.Revenue).ToArray();
                    if (lines.Length == 0) continue;
                    r.SetValue("Group", "GroupName", category.CategoryName); r.PrintSection("Group");
                    decimal total = 0;
                    foreach (var line in lines)
                    {
                        r.SetValue("Detail", "Product", ReportText(line.Product));
                        r.SetValue("Detail", "Revenue", line.Revenue.ToString("N2"));
                        r.PrintSection("Detail"); total += line.Revenue;
                    }
                    r.SetValue("Subtotal", "GroupTotal", $"Subtotal: {total:N2}"); r.PrintSection("Subtotal");
                    if (total < 500m)
                    {
                        r.SetValue("Note", "Warning", "Below $500 in this dataset: caller conditional logic");
                        r.PrintSection("Note");
                    }
                }
            }));
        foreach (var sample in samples) ReportDefinitionValidator.Validate(sample.Definition);
        var productsReport = new ReportDefinition("Northwind product catalog", Page,
        [new("Header", 55, [T("Title", 0, 0, 510, "NORTHWIND PRODUCT CATALOG", 18, true),
            T("Columns", 0, 32, 510, "Product                                  Category                  Stock", 10, true),
            new LineField("ColumnRule", new(0, 52, 513, 0), new RgbColor(63, 84, 117), 1.3)]),
         new("Detail", 25, [T("Product", 0, 3, 240), T("Category", 249, 3, 180),
             T("Stock", 454, 3, 55)]),
         new("Summary", 26, [T("Total", 0, 3, 490)])]);
        samples.Add(new("products", "Northwind product catalog",
            "Actual product names, categories and inventory quantities", productsReport,
            r =>
            {
                var db = NorthwindRepository.Current.Data;
                var categories = db.Categories.ToDictionary(c => c.CategoryID);
                r.PrintSection("Header");
                foreach (var product in db.Products.OrderBy(p => p.ProductName))
                {
                    r.SetValue("Detail", "Product", ReportText(product.ProductName));
                    r.SetValue("Detail", "Category", product.CategoryID is int id &&
                        categories.TryGetValue(id, out var category) ? category.CategoryName : "Unknown");
                    r.SetValue("Detail", "Stock", product.UnitsInStock?.ToString() ?? "-");
                    r.PrintSection("Detail");
                }
                r.SetValue("Summary", "Total", $"Products: {db.Products.Count}");
                r.PrintSection("Summary");
            }));
        // Explicit visual test fixture for line and shape stroke properties in the Designer.
        var strokeReport = new ReportDefinition("Line and rectangle styles", Page,
        [new("Appearance", 410, [
            T("Title", 5, 0, 500, "LINE AND SHAPE PROPERTIES", 17, true),
            T("SolidLabel", 5, 45, 125, "Solid (1 pt)"),
            new LineField("Solid", new(145, 55, 330, 0)),
            T("DashedLabel", 5, 80, 125, "Dashed (2 pt)"),
            new LineField("Dashed", new(145, 90, 330, 0), new RgbColor(35, 87, 147), 2, StrokeStyle.Dashed),
            T("DottedLabel", 5, 115, 125, "Dotted (3 pt)"),
            new LineField("Dotted", new(145, 125, 330, 0), new RgbColor(115, 45, 105), 3, StrokeStyle.Dotted),
            T("DoubleLabel", 5, 150, 125, "Double (2 pt)"),
            new LineField("Double", new(145, 160, 330, 0), new RgbColor(15, 105, 90), 2, StrokeStyle.Double),
            T("SplitLabel", 5, 185, 125, "Split (2 pt)"),
            new LineField("Split", new(145, 195, 330, 0), RgbColor.Black, 2, StrokeStyle.Split),
            T("Box1Label", 8, 235, 145, "Solid border"),
            T("Box2Label", 180, 235, 145, "No border"),
            T("Box3Label", 350, 235, 155, "Dotted border"),
            new RectangleField("SolidBox", new(10, 263, 140, 95), new RgbColor(229, 239, 252),
                BorderColor: new RgbColor(35, 87, 147), BorderWidth: 3),
            new RectangleField("FillOnly", new(180, 263, 140, 95), new RgbColor(225, 244, 232),
                BorderVisible: false),
            new RectangleField("DottedBox", new(350, 263, 140, 95), null,
                BorderColor: new RgbColor(130, 50, 50), BorderWidth: 3, BorderStyle: StrokeStyle.Dotted)
        ])]);
        samples.Add(new("strokes", "Line and shape styles",
            "Editable solid, dashed, dotted, double, split lines and borderless rectangle proof",
            strokeReport, r => r.PrintSection("Appearance")));

        return samples;
    }
    private static void PrintNorthwindInvoice(ReportExecution r, int? requestedOrder)
    {
        var repository = NorthwindRepository.Current;
        var database = repository.Data;
        var order = repository.InvoiceOrders().FirstOrDefault(o => o.OrderID == requestedOrder)
            ?? (requestedOrder is null ? repository.InvoiceOrders().First() :
                throw new ArgumentOutOfRangeException(nameof(requestedOrder), "Order not found in the loaded Northwind data."));
        var customer = database.Customers.Single(c => c.CustomerID == order.CustomerID);
        var products = database.Products.ToDictionary(p => p.ProductID);
        var details = database.OrderDetails.Where(d => d.OrderID == order.OrderID).ToArray();
        r.SetValue("Header", "OrderNumber", $"Order #{order.OrderID}");
        r.SetValue("Header", "OrderDate", order.OrderDate ?? "");
        r.SetValue("Header", "Customer", ReportText(customer.CompanyName));
        r.SetValue("Header", "ShipTo", ReportText($"Ship to: {order.ShipName}\n{order.ShipAddress}\n{order.ShipCity}, {order.ShipPostalCode} {order.ShipCountry}"));
        r.PrintSection("Header");
        decimal subtotal = 0;
        foreach (var detail in details)
        {
            r.SetValue("Detail", "Qty", detail.Quantity.ToString());
            r.SetValue("Detail", "Product", ReportText(products[detail.ProductID].ProductName));
            r.SetValue("Detail", "Price", detail.UnitPrice.ToString("N2"));
            r.SetValue("Detail", "Discount", (detail.Discount * 100m).ToString("0.#") + "%");
            r.SetValue("Detail", "Net", detail.NetAmount.ToString("N2"));
            r.PrintSection("Detail");
            subtotal += detail.NetAmount;
        }
        r.SetValue("Totals", "Subtotal", $"Subtotal: {subtotal:N2}");
        r.SetValue("Totals", "Freight", $"Freight: {order.Freight:N2}");
        r.SetValue("Totals", "GrandTotal", $"Total: {subtotal + order.Freight:N2}");
        r.PrintSection("Totals");
    }

    // Standard-14 PDF text currently accepts printable ASCII. Keep the original
    // Unicode Northwind data intact; transliterate only its display strings until
    // the Unicode font/embedding release gate is completed.
    private static string ReportText(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        var b = new StringBuilder(value.Length);
        foreach (var c in value.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (c is >= ' ' and <= '~') b.Append(c);
            else b.Append(c switch
            {
                'ß' => "ss", 'Æ' => "AE", 'æ' => "ae", 'Ø' => "O", 'ø' => "o",
                'Ł' => "L", 'ł' => "l", 'Œ' => "OE", 'œ' => "oe",
                '’' => "'", '“' or '”' => "\"", '–' or '—' => "-",
                _ => "?"
            });
        }
        return b.ToString();
    }

}

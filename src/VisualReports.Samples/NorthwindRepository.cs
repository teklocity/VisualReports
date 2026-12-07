using System.Text.Json;
using System.Text.Json.Serialization;

namespace VisualReports.Samples;

/// <summary>
/// Business data belongs to the host application, never to the Visual Reports engine.
/// This sample repository reads Northwind's original table-shaped JSON rather than
/// embedding business records in a report definition.
/// </summary>
public sealed class NorthwindRepository
{
    private static readonly Lazy<NorthwindRepository> Shared = new(LoadDefault);
    /// <summary>Process-local sample data; restart the application after replacing the JSON snapshot.</summary>
    public static NorthwindRepository Current => Shared.Value;

    /// <summary>Deserialized Northwind source tables.</summary>
    public NorthwindDatabase Data { get; }
    /// <summary>Identifies the input used for this sample session.</summary>
    public string Source { get; }
    /// <summary>Whether a full classic Northwind export rather than the curated offline subset is loaded.</summary>
    public bool IsFullSnapshot => Data.Customers.Count >= 93 && Data.Orders.Count >= 830
        && Data.OrderDetails.Count >= 2155 && Data.Products.Count >= 77;

    private NorthwindRepository(NorthwindDatabase data, string source)
    {
        Data = data;
        Source = source;
        Validate(data);
    }

    /// <summary>Load a checked local Northwind JSON snapshot, without database or network dependencies.</summary>
    public static NorthwindRepository FromFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Parse(stream, Path.GetFullPath(path));
    }

    /// <summary>Parse a Northwind database export with original table names and relationships.</summary>
    public static NorthwindRepository Parse(Stream stream, string source = "stream")
    {
        var database = JsonSerializer.Deserialize<NorthwindDatabase>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString
        }) ?? throw new InvalidDataException("Northwind JSON document is empty.");
        return new NorthwindRepository(database, source);
    }

    private static NorthwindRepository LoadDefault()
    {
        // Explicit override: fail instead of silently switching to a different dataset.
        var overridePath = Environment.GetEnvironmentVariable("VISUALREPORTS_NORTHWIND_JSON");
        if (!string.IsNullOrWhiteSpace(overridePath)) return FromFile(overridePath);

        // Running from repository root uses the downloaded snapshot. Published sample
        // applications can ship northwind.json alongside their executable instead.
        var candidates = new[]
        {
            Path.Combine(Directory.GetCurrentDirectory(), "samples", "data", "northwind.json"),
            Path.Combine(AppContext.BaseDirectory, "northwind.json")
        };
        foreach (var file in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
            if (File.Exists(file)) return FromFile(file);

        using var embedded = typeof(NorthwindRepository).Assembly.GetManifestResourceStream(
            "VisualReports.Samples.Data.northwind.sample.json")
            ?? throw new InvalidOperationException("Bundled Northwind sample JSON is missing.");
        return Parse(embedded, "bundled Northwind subset (offline)");
    }

    /// <summary>List only orders that have joined customers, products and detail rows.</summary>
    public IReadOnlyList<NorthwindOrder> InvoiceOrders() => Data.Orders
        .Where(o => Data.Customers.Any(c => c.CustomerID == o.CustomerID)
            && Data.OrderDetails.Any(d => d.OrderID == o.OrderID))
        .OrderBy(o => o.OrderID).ToArray();

    /// <summary>Compute category sales from order-line historical prices and discounts.</summary>
    public IReadOnlyList<(string Category, decimal Revenue)> CategorySales()
    {
        var products = Data.Products.ToDictionary(p => p.ProductID);
        var categories = Data.Categories.ToDictionary(c => c.CategoryID);
        return Data.OrderDetails
            .Where(d => products.ContainsKey(d.ProductID))
            .GroupBy(d => products[d.ProductID].CategoryID)
            .Select(group => (Category: categories.TryGetValue(group.Key ?? -1, out var cat)
                    ? cat.CategoryName : "Other",
                Revenue: group.Sum(d => d.UnitPrice * d.Quantity * (1m - d.Discount))))
            .OrderByDescending(row => row.Revenue).ToArray();
    }

    /// <summary>Validate referential integrity of the report subset and reject corrupt inputs.</summary>
    public static void Validate(NorthwindDatabase d)
    {
        if (d.Customers.Count == 0 || d.Products.Count == 0 || d.Orders.Count == 0 ||
            d.OrderDetails.Count == 0 || d.Categories.Count == 0)
            throw new InvalidDataException("Northwind JSON must include Customers, Products, Orders, Order Details and Categories.");
        static void Unique<T>(IEnumerable<T> ids, string name) where T : notnull
        {
            var keys = ids.ToArray();
            if (keys.Length != keys.Distinct().Count())
                throw new InvalidDataException($"Northwind contains duplicate {name} identifiers.");
        }
        Unique(d.Customers.Select(c => c.CustomerID), "customer");
        Unique(d.Orders.Select(o => o.OrderID), "order");
        Unique(d.Products.Select(p => p.ProductID), "product");
        Unique(d.Categories.Select(c => c.CategoryID), "category");
        var customers = d.Customers.Select(c => c.CustomerID).ToHashSet();
        var orders = d.Orders.Select(o => o.OrderID).ToHashSet();
        var products = d.Products.Select(p => p.ProductID).ToHashSet();
        var categories = d.Categories.Select(c => c.CategoryID).ToHashSet();
        if (d.Orders.Any(o => !string.IsNullOrEmpty(o.CustomerID) && !customers.Contains(o.CustomerID)) ||
            d.OrderDetails.Any(x => !orders.Contains(x.OrderID) || !products.Contains(x.ProductID)) ||
            d.Products.Any(p => p.CategoryID is int category && !categories.Contains(category)))
            throw new InvalidDataException("Northwind customer/order/product/category relationships are inconsistent.");
        if (d.OrderDetails.Any(x => x.Quantity < 1 || x.UnitPrice < 0 || x.Discount is < 0 or > 1))
            throw new InvalidDataException("Northwind order details contain invalid pricing/quantity/discount values.");
    }
}

/// <summary>Canonical Northwind JSON table export (the source table name includes a space).</summary>
#pragma warning disable CS1591 // Northwind's source-schema DTO members mirror external JSON field names.
public sealed class NorthwindDatabase
{
    public List<NorthwindCustomer> Customers { get; set; } = [];
    public List<NorthwindOrder> Orders { get; set; } = [];
    [JsonPropertyName("Order Details")]
    public List<NorthwindOrderDetail> OrderDetails { get; set; } = [];
    public List<NorthwindProduct> Products { get; set; } = [];
    public List<NorthwindCategory> Categories { get; set; } = [];
    public List<NorthwindEmployee> Employees { get; set; } = [];
}

public sealed class NorthwindCustomer
{
    public string CustomerID { get; set; } = "";
    public string CompanyName { get; set; } = "";
    public string? ContactName { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? Region { get; set; }
    public string? PostalCode { get; set; }
    public string? Country { get; set; }
}

public sealed class NorthwindOrder
{
    public int OrderID { get; set; }
    public string CustomerID { get; set; } = "";
    public int EmployeeID { get; set; }
    public string? OrderDate { get; set; }
    public decimal Freight { get; set; }
    public string? ShipName { get; set; }
    public string? ShipAddress { get; set; }
    public string? ShipCity { get; set; }
    public string? ShipPostalCode { get; set; }
    public string? ShipCountry { get; set; }
}

public sealed class NorthwindOrderDetail
{
    public int OrderID { get; set; }
    public int ProductID { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal Discount { get; set; }
    public decimal NetAmount => UnitPrice * Quantity * (1m - Discount);
}

public sealed class NorthwindProduct
{
    public int ProductID { get; set; }
    public string ProductName { get; set; } = "";
    public int? CategoryID { get; set; }
    public decimal UnitPrice { get; set; }
    public int? UnitsInStock { get; set; }
}

public sealed class NorthwindCategory
{
    public int CategoryID { get; set; }
    public string CategoryName { get; set; } = "";
}

public sealed class NorthwindEmployee
{
    public int EmployeeID { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string? Title { get; set; }
    public string? City { get; set; }
    public string? HomePhone { get; set; }
}

#pragma warning restore CS1591

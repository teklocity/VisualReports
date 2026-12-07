using VisualReports.Engine;

namespace VisualReports.Printing.Windows;

/// <summary>Validated page plan from the native Windows Print dialog; 1-based inclusive ranges.</summary>
public sealed record PrintPagePlan(int TotalPages, int FromPage, int ToPage)
{
    /// <summary>Create the pages selected by the user without re-executing the report.</summary>
    public static PrintPagePlan Create(int totalPages, bool selectedRange, int fromPage, int toPage)
    {
        if (totalPages < 1 || totalPages > ushort.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(totalPages), "Windows Print dialog supports 1 to 65535 pages.");
        if (!selectedRange) return new(totalPages, 1, totalPages);
        if (fromPage < 1 || fromPage > toPage || toPage > totalPages)
            throw new ArgumentOutOfRangeException(nameof(fromPage), "Print page range must be within the composed report.");
        return new(totalPages, fromPage, toPage);
    }

    /// <summary>Zero-based indices to the immutable, already-composed page list.</summary>
    public IEnumerable<int> PageIndices()
    {
        for (var page = FromPage; page <= ToPage; page++) yield return page - 1;
    }
}

/// <summary>Physical page mapping: report points to printer pixels, compensating for hard margins.</summary>
public sealed record PrinterPageGeometry(int DestinationX, int DestinationY, int DestinationWidth, int DestinationHeight)
{
    /// <summary>
    /// Require matching paper size/orientation instead of silently shrinking or cropping an
    /// unrelated paper format. The driver non-printable margin is accounted for via offsets.
    /// </summary>
    public static PrinterPageGeometry Create(ComposedPage page, int dpiX, int dpiY,
        int physicalWidth, int physicalHeight, int hardMarginX, int hardMarginY)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (!double.IsFinite(page.Width) || !double.IsFinite(page.Height) ||
            page.Width <= 0 || page.Height <= 0 || page.Width > 2000 || page.Height > 2000 ||
            dpiX <= 0 || dpiY <= 0 || physicalWidth <= 0 || physicalHeight <= 0 ||
            hardMarginX < 0 || hardMarginY < 0)
            throw new ArgumentException("Invalid report or printer page dimensions.");
        var width = checked((int)Math.Round(page.Width * dpiX / 72));
        var height = checked((int)Math.Round(page.Height * dpiY / 72));
        // Drivers round paper dimensions; allow up to 2% difference for that rounding,
        // but reject incorrect orientation, Letter/A4 mismatches and other wrong stock.
        if (Math.Abs(width - physicalWidth) > Math.Max(2, physicalWidth * .02) ||
            Math.Abs(height - physicalHeight) > Math.Max(2, physicalHeight * .02))
            throw new InvalidOperationException(
                $"Printer paper/orientation does not match the report ({page.Width / 72:F2} × {page.Height / 72:F2} inches). " +
                "Choose matching paper and orientation in the printer's Properties and retry.");
        return new(-hardMarginX, -hardMarginY, width, height);
    }
}

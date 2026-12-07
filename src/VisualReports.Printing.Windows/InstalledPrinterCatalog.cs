using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace VisualReports.Printing.Windows;

/// <summary>Enumerates Windows printer queues visible to the current user, independently of PrintDlgW.</summary>
public static class InstalledPrinterCatalog
{
    private const uint Local = 2, Connections = 4;
    private const int BufferTooSmall = 122;

    /// <summary>List locally installed and connected network printer queues; call off the UI thread.</summary>
    public static IReadOnlyList<InstalledPrinter> GetInstalledPrinters()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Printer discovery requires Windows.");
        if (!EnumPrintersW(Local | Connections, null, 4, 0, 0, out var needed, out _)
            && Marshal.GetLastPInvokeError() != BufferTooSmall)
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "Unable to discover Windows printer queues.");
        if (needed == 0) return Array.Empty<InstalledPrinter>();
        var memory = Marshal.AllocHGlobal(checked((int)needed));
        try
        {
            if (!EnumPrintersW(Local | Connections, null, 4, memory, needed, out _, out var count))
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "Unable to enumerate Windows printers.");
            var printers = new List<InstalledPrinter>(checked((int)count));
            var stride = Marshal.SizeOf<PrinterInfo4>();
            for (var i = 0; i < count; i++)
            {
                var info = Marshal.PtrToStructure<PrinterInfo4>(memory + checked(i * stride));
                var name = Marshal.PtrToStringUni(info.Name);
                if (!string.IsNullOrWhiteSpace(name)) printers.Add(new InstalledPrinter(name));
            }
            var defaultName = DefaultPrinter();
            return printers.DistinctBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .Select(x => x with { IsDefault = string.Equals(x.Name, defaultName, StringComparison.OrdinalIgnoreCase) })
                .OrderByDescending(x => x.IsDefault)
                .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        }
        finally { Marshal.FreeHGlobal(memory); }
    }

    // Read queue identity once so renamed Microsoft Print to PDF queues cannot
    // bypass the large-raster safeguard simply by changing their display name.
    internal static string GetPrinterPort(string printerName) => GetPrinterDetails(printerName).Port;

    internal static (string Port, string Driver) GetPrinterDetails(string printerName)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        ArgumentException.ThrowIfNullOrWhiteSpace(printerName);
        if (!OpenPrinterW(printerName, out var printer, 0))
            throw new Win32Exception(Marshal.GetLastPInvokeError(), $"Unable to open selected printer '{printerName}'.");
        try
        {
            if (!GetPrinterW(printer, 2, 0, 0, out var needed)
                && Marshal.GetLastPInvokeError() != BufferTooSmall)
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "Unable to query the selected printer.");
            if (needed == 0) throw new InvalidOperationException("The selected printer returned no configuration.");
            var memory = Marshal.AllocHGlobal(checked((int)needed));
            try
            {
                if (!GetPrinterW(printer, 2, memory, needed, out _))
                    throw new Win32Exception(Marshal.GetLastPInvokeError(), "Unable to read selected printer details.");
                var info = Marshal.PtrToStructure<PrinterInfo2>(memory);
                return (Marshal.PtrToStringUni(info.PortName) ?? string.Empty,
                    Marshal.PtrToStringUni(info.DriverName) ?? string.Empty);
            }
            finally { Marshal.FreeHGlobal(memory); }
        }
        finally { ClosePrinter(printer); }
    }

    private static string? DefaultPrinter()
    {
        uint size = 0;
        if (!GetDefaultPrinterW(null, ref size) && size > 0)
        {
            var buffer = new StringBuilder(checked((int)size));
            if (GetDefaultPrinterW(buffer, ref size)) return buffer.ToString();
        }
        return null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PrinterInfo4 { public nint Name, ServerName; public uint Attributes; }
    [StructLayout(LayoutKind.Sequential)]
    private struct PrinterInfo2
    {
        public nint ServerName, PrinterName, ShareName, PortName, DriverName, Comment, Location, DevMode,
            SeparatorFile, PrintProcessor, DataType, Parameters, SecurityDescriptor;
        public uint Attributes, Priority, DefaultPriority, StartTime, UntilTime, Status, JobCount, AveragePagesPerMinute;
    }
    [DllImport("winspool.drv", EntryPoint = "EnumPrintersW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumPrintersW(uint flags, string? server, uint level, nint buffer,
        uint bufferSize, out uint needed, out uint returned);
    [DllImport("winspool.drv", EntryPoint = "GetDefaultPrinterW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetDefaultPrinterW(StringBuilder? name, ref uint length);
    [DllImport("winspool.drv", EntryPoint = "OpenPrinterW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenPrinterW(string name, out nint handle, nint defaults);
    [DllImport("winspool.drv", EntryPoint = "GetPrinterW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPrinterW(nint handle, uint level, nint buffer, uint size, out uint needed);
    [DllImport("winspool.drv", EntryPoint = "ClosePrinter", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ClosePrinter(nint handle);
}

/// <summary>An installed Windows printer queue, physical or virtual.</summary>
public sealed record InstalledPrinter(string Name, bool IsDefault = false)
{
    /// <inheritdoc/>
    public override string ToString() => IsDefault ? $"{Name} (default)" : Name;
}

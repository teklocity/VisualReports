using System.ComponentModel;
using System.Runtime.InteropServices;

namespace VisualReports.Printing.Windows;

/// <summary>
/// One printer's driver-validated, per-job DEVMODE including any private driver data.
/// The settings are never written to the Windows default-printer configuration.
/// A saved selection must never be reused with a different printer queue.
/// </summary>
public sealed class WindowsPrinterPreferences
{
    private readonly byte[] _devMode;

    internal WindowsPrinterPreferences(string printerName, byte[] devMode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(printerName);
        WindowsPrinterPreferencesService.ValidateDeviceMode(devMode);
        PrinterName = printerName;
        _devMode = (byte[])devMode.Clone();
    }

    /// <summary>Name of the installed queue whose driver created these settings.</summary>
    public string PrinterName { get; }

    /// <summary>Driver-reported paper, orientation and duplex settings when available.</summary>
    public string Summary
    {
        get
        {
            var fields = BitConverter.ToUInt32(_devMode, 72);
            var labels = new List<string>();
            if ((fields & 0x1) != 0)
                labels.Add(BitConverter.ToInt16(_devMode, 76) == 2 ? "Landscape" : "Portrait");
            if ((fields & 0x2) != 0)
            {
                var paper = BitConverter.ToInt16(_devMode, 78);
                labels.Add(paper switch { 1 => "Letter", 5 => "Legal", 9 => "A4", 11 => "A5", _ => $"Paper ID {paper}" });
            }
            if ((fields & 0x1000) != 0 && _devMode.Length >= 96)
            {
                var duplex = BitConverter.ToInt16(_devMode, 94);
                labels.Add(duplex switch { 1 => "One-sided", 2 => "Duplex (long edge)", 3 => "Duplex (short edge)", _ => $"Duplex mode {duplex}" });
            }
            return labels.Count == 0 ? "Driver-specific preferences selected" : string.Join(" · ", labels);
        }
    }

    internal byte[] CopyDeviceModeForPrinter(string printerName)
    {
        if (!string.Equals(PrinterName, printerName, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Driver preferences belong to a different printer queue.", nameof(printerName));
        return (byte[])_devMode.Clone();
    }
}

/// <summary>
/// Opens native driver-specific *per-job* preferences on a dedicated Windows STA thread.
/// DocumentProperties is not called on Avalonia's UI dispatcher. Driver dialogs can
/// still wait on an OS/driver prompt; Windows acceptance is mandatory.
/// </summary>
public static class WindowsPrinterPreferencesService
{
    private const uint DmOutBuffer = 0x00000002;
    private const uint DmInBuffer = 0x00000008;
    private const uint DmInPrompt = 0x00000004;

    /// <summary>
    /// Open the selected printer driver's preferences UI. Null indicates user cancellation.
    /// The owner is the *visible Print Settings HWND*, not the Preview's root owner.
    /// The returned DEVMODE is applied to this print job only; it does not change queue defaults.
    /// </summary>
    public static Task<WindowsPrinterPreferences?> ShowPreferencesAsync(string printerName,
        WindowsPrinterPreferences? previous = null, nint owner = 0)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Printer properties require Windows.");
        ArgumentException.ThrowIfNullOrWhiteSpace(printerName);
        if (previous is not null)
            _ = previous.CopyDeviceModeForPrinter(printerName);
        var completion = new TaskCompletionSource<WindowsPrinterPreferences?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { completion.TrySetResult(ShowPreferencesCore(printerName, previous, owner)); }
            catch (Exception error) { completion.TrySetException(error); }
        }) { IsBackground = true, Name = "Visual Reports printer driver preferences" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static WindowsPrinterPreferences? ShowPreferencesCore(string printerName,
        WindowsPrinterPreferences? previous, nint owner)
    {
        if (!OpenPrinterW(printerName, out var printer, 0))
            throw new Win32Exception(Marshal.GetLastPInvokeError(),
                $"Unable to open printer '{printerName}' for properties.");
        try
        {
            var required = DocumentPropertiesW(0, printer, printerName, 0, 0, 0);
            if (required < 96 || required > ushort.MaxValue * 2 + 4096)
                throw new InvalidOperationException($"Printer driver returned an invalid DEVMODE size ({required}).");
            var input = Marshal.AllocHGlobal(required);
            var output = Marshal.AllocHGlobal(required);
            try
            {
                // Ask the driver to create a valid initial DEVMODE, preserving any
                // private extension and its own defaults before presenting its UI.
                var initial = DocumentPropertiesW(0, printer, printerName, input, 0, DmOutBuffer);
                if (initial != 1) ThrowDriverError("load printer defaults", initial);
                if (previous is not null)
                {
                    var prior = previous.CopyDeviceModeForPrinter(printerName);
                    if (prior.Length != required)
                        throw new InvalidOperationException("The printer driver configuration changed. " +
                            "Reopen Properties to load this printer's current settings.");
                    Marshal.Copy(prior, 0, input, prior.Length);
                }
                var result = DocumentPropertiesW(owner, printer, printerName, output, input,
                    DmInBuffer | DmOutBuffer | DmInPrompt);
                if (result is 0 or 2) return null; // driver dialog cancelled
                if (result != 1) ThrowDriverError("edit printer preferences", result);
                var bytes = new byte[required];
                Marshal.Copy(output, bytes, 0, bytes.Length);
                ValidateDeviceMode(bytes);
                // The Avalonia dialog owns the requested collated copy count.
                // Avoid multiplying it by a driver's per-job dmCopies value.
                NormalizeDriverCopies(bytes);
                return new WindowsPrinterPreferences(printerName, bytes);
            }
            finally
            {
                Marshal.FreeHGlobal(output);
                Marshal.FreeHGlobal(input);
            }
        }
        finally { ClosePrinter(printer); }
    }

    internal static void ValidateDeviceMode(byte[] devMode)
    {
        ArgumentNullException.ThrowIfNull(devMode);
        if (devMode.Length < 96) throw new ArgumentException("Printer DEVMODE is too short.", nameof(devMode));
        var publicSize = BitConverter.ToUInt16(devMode, 68);
        var driverExtra = BitConverter.ToUInt16(devMode, 70);
        if (publicSize < 96 || (uint)publicSize + driverExtra != devMode.Length)
            throw new ArgumentException("Printer driver returned malformed DEVMODE data.", nameof(devMode));
    }

    internal static void NormalizeDriverCopies(byte[] mode)
    {
        ValidateDeviceMode(mode);
        const uint dmCopies = 0x00000100;
        if ((BitConverter.ToUInt32(mode, 72) & dmCopies) != 0)
            BitConverter.TryWriteBytes(mode.AsSpan(86, sizeof(short)), (short)1);
    }

    private static void ThrowDriverError(string action, int code)
    {
        var lastError = Marshal.GetLastPInvokeError();
        throw lastError != 0
            ? new Win32Exception(lastError, $"Unable to {action} (driver result {code}).")
            : new InvalidOperationException($"Unable to {action} (driver result {code}).");
    }

    [DllImport("winspool.drv", EntryPoint = "OpenPrinterW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenPrinterW(string name, out nint handle, nint defaults);
    [DllImport("winspool.drv", EntryPoint = "ClosePrinter", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ClosePrinter(nint handle);
    [DllImport("winspool.drv", EntryPoint = "DocumentPropertiesW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int DocumentPropertiesW(nint owner, nint printer, string deviceName,
        nint output, nint input, uint mode);
}

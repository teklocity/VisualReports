using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using VisualReports.Engine;
using VisualReports.Rendering.Skia;

namespace VisualReports.Printing.Windows;

/// <summary>
/// Windows-only native printer path. Uses the standard Windows printer/driver dialog,
/// not a PDF viewer or a shell command. The returned HDC owns the user's printer
/// selection, paper, duplex and driver-managed copies/collation settings.
/// </summary>
public static class WindowsPrinterService
{
    private const uint PdPageNumbers = 0x0002;
    private const uint PdNoSelection = 0x0004;
    private const uint PdReturnDc = 0x0100;
    private const uint PdDriverCopiesAndCollate = 0x00040000;
    private const uint PdHidePrintToFile = 0x00100000;

    /// <summary>Open the Windows printer dialog on the UI/STA thread; null means user cancelled.</summary>
    public static WindowsPrintJob? ShowDialog(nint owner, int totalPages, int currentPage, bool currentPageOnly,
        string documentTitle, string? preferredPrinterName = null)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Direct printing requires Windows.");
        _ = PrintPagePlan.Create(totalPages, false, 1, totalPages);
        if (currentPage < 1 || currentPage > totalPages) throw new ArgumentOutOfRangeException(nameof(currentPage));
        if (string.IsNullOrWhiteSpace(documentTitle)) throw new ArgumentException("A print job title is required.");
        var dlg = new PrintDialogData
        {
            Size = (uint)Marshal.SizeOf<PrintDialogData>(),
            Owner = owner,
            Flags = PdReturnDc | PdNoSelection | PdDriverCopiesAndCollate | PdHidePrintToFile |
                (currentPageOnly ? PdPageNumbers : 0),
            FirstPage = (ushort)(currentPageOnly ? currentPage : 1),
            LastPage = (ushort)(currentPageOnly ? currentPage : Math.Min(totalPages, ushort.MaxValue)),
            MinimumPage = 1,
            MaximumPage = (ushort)totalPages,
            Copies = 1
        };
        try
        {
            // Windows 11's modern Win32 dialog may list fewer queues than Winspool.
            // Initialize its printer selection from Preview's explicit queue selection.
            if (!string.IsNullOrWhiteSpace(preferredPrinterName))
                dlg.DeviceNames = AllocateDeviceNames(preferredPrinterName,
                    InstalledPrinterCatalog.GetPrinterPort(preferredPrinterName));
            if (!PrintDlgW(ref dlg))
            {
                var error = CommDlgExtendedError();
                if (error != 0) throw new InvalidOperationException($"Windows Print dialog failed (0x{error:X}).");
                return null; // user cancelled; this is not a failed print job
            }
            if (dlg.PrinterDc == 0) throw new InvalidOperationException("The selected printer returned no device context.");
            var selected = PrintPagePlan.Create(totalPages, (dlg.Flags & PdPageNumbers) != 0,
                dlg.FirstPage, dlg.LastPage);
            var chosenPrinter = ReadPrinterName(dlg.DeviceNames);
            if (!string.IsNullOrWhiteSpace(preferredPrinterName) &&
                !string.Equals(chosenPrinter, preferredPrinterName, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Windows selected '{chosenPrinter ?? "an unknown printer"}' " +
                    $"instead of '{preferredPrinterName}'. Printing was stopped to avoid using the wrong printer. " +
                    "Choose the intended printer in Preview and reopen Print.");
            var job = new WindowsPrintJob(dlg.PrinterDc, selected, documentTitle, chosenPrinter);
            dlg.PrinterDc = 0; // ownership transferred to job
            return job;
        }
        finally
        {
            if (dlg.PrinterDc != 0) DeleteDC(dlg.PrinterDc);
            if (dlg.DeviceMode != 0) GlobalFree(dlg.DeviceMode);
            if (dlg.DeviceNames != 0) GlobalFree(dlg.DeviceNames);
        }
    }

    /// <summary>
    /// Create a device context for the explicitly selected installed printer, without opening
    /// the blocking Win32 PrintDlgW modal dialog. Call on a background thread.
    /// Uses the selected driver preferences if supplied; otherwise Windows queue defaults.
    /// </summary>
    public static WindowsPrintJob CreateForPrinter(string printerName, PrintPagePlan pages,
        string documentTitle, int copies = 1, WindowsPrinterPreferences? preferences = null)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Direct printing requires Windows.");
        ArgumentException.ThrowIfNullOrWhiteSpace(printerName);
        ArgumentNullException.ThrowIfNull(pages);
        _ = PrintPagePlan.Create(pages.TotalPages, true, pages.FromPage, pages.ToPage);
        if (string.IsNullOrWhiteSpace(documentTitle)) throw new ArgumentException("A print job title is required.");
        // Reject a known PDF queue before even asking the driver for details.
        // Then validate driver identity for renamed Microsoft PDF queues.
        ValidatePrintDestinationWorkload(printerName, pages, copies);
        var queue = InstalledPrinterCatalog.GetPrinterDetails(printerName);
        ValidatePrintDestinationWorkload(printerName, pages, copies, queue.Driver);
        nint dc;
        int createError;
        nint mode = 0;
        try
        {
            if (preferences is not null)
            {
                var bytes = preferences.CopyDeviceModeForPrinter(printerName);
                mode = Marshal.AllocHGlobal(bytes.Length);
                Marshal.Copy(bytes, 0, mode, bytes.Length);
            }
            dc = CreateDCW("WINSPOOL", printerName, null, mode);
            createError = Marshal.GetLastPInvokeError();
        }
        finally { if (mode != 0) Marshal.FreeHGlobal(mode); }
        if (dc == 0) throw new Win32Exception(createError,
            $"Unable to open printer '{printerName}'. Check that its queue and driver are available.");
        return new WindowsPrintJob(dc, pages, documentTitle, printerName, copies);
    }

    /// <summary>
    /// Create a forward-only printer sink that writes each page as the host composes it.
    /// No full ComposedReport, PDF, temporary report file or Preview is required.
    /// This mode deliberately prints all pages once, in order, to a known queue.
    /// Page ranges, extra copies and total-page-dependent fields require a replayable store.
    /// For Microsoft Print to PDF (including renamed queues using that driver), the
    /// host must declare maximumPages in the range 1–100; an unbounded request is
    /// refused before opening a device context. The limit is checked on every page.
    /// Physical queues remain unbounded when maximumPages is omitted.
    /// </summary>
    public static StreamingWindowsPrintJob CreateStreamingForPrinter(string printerName,
        string documentTitle, CancellationToken cancellationToken = default, int? maximumPages = null)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Direct printing requires Windows.");
        ArgumentException.ThrowIfNullOrWhiteSpace(printerName);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentTitle);
        cancellationToken.ThrowIfCancellationRequested();
        // Reject known PDF queues before querying the driver; then check the
        // installed driver identity for queues renamed by the administrator.
        // Physical printers remain unbounded unless their host specifies a cap.
        ValidateStreamingDestinationWorkload(printerName, maximumPages);
        var queue = InstalledPrinterCatalog.GetPrinterDetails(printerName);
        ValidateStreamingDestinationWorkload(printerName, maximumPages, queue.Driver);
        var dc = CreateDCW("WINSPOOL", printerName, null, 0);
        if (dc == 0) throw new Win32Exception(Marshal.GetLastPInvokeError(),
            $"Unable to open printer '{printerName}'.");
        return new StreamingWindowsPrintJob(dc, documentTitle, cancellationToken, maximumPages);
    }

    /// <summary>
    /// Synchronous backpressured GDI printer sink; rasterizes and spools one page
    /// at a time as the application emits it. The caller must call Complete after
    /// ReportExecution.CompleteStreaming and dispose the job even on exceptions.
    /// </summary>
    public sealed class StreamingWindowsPrintJob : IComposedPageSink, IDisposable
    {
        private nint _dc;
        private readonly string _title;
        private readonly CancellationToken _cancellation;
        private readonly int? _maximumPages;
        private readonly AbortProcedure _abortProcedure;
        private bool _started;
        private bool _completed;
        private bool _faulted;
        private int _pageCount;
        internal StreamingWindowsPrintJob(nint dc, string title, CancellationToken cancellation, int? maximumPages)
        {
            _dc = dc;
            _title = title;
            _cancellation = cancellation;
            _maximumPages = maximumPages;
            _abortProcedure = (_, _) => cancellation.IsCancellationRequested ? 0 : 1;
        }
        /// <summary>Number of pages successfully handed to the Windows spooler.</summary>
        public int PagesSpoolSubmitted => _pageCount;

        /// <inheritdoc/>
        public void WritePage(ComposedPage page)
        {
            ArgumentNullException.ThrowIfNull(page);
            if (_dc == 0) throw new ObjectDisposedException(nameof(StreamingWindowsPrintJob));
            if (_completed || _faulted) throw new InvalidOperationException("Printer job is not accepting pages.");
            try
            {
                _cancellation.ThrowIfCancellationRequested();
                // A bounded host must not send page (maximumPages + 1) to GDI.
                // AbortDoc on failure; earlier physical pages cannot be recalled.
                if (_maximumPages is int limit && _pageCount >= limit)
                    throw new InvalidOperationException($"Direct-print job exceeded its declared maximum of {limit} pages. " +
                        "Printing was aborted before the next page could be submitted.");
                var dpiX = CheckedCap(_dc, 88);
                var dpiY = CheckedCap(_dc, 90);
                var physicalWidth = CheckedCap(_dc, 110);
                var physicalHeight = CheckedCap(_dc, 111);
                var offsetX = GetDeviceCaps(_dc, 112);
                var offsetY = GetDeviceCaps(_dc, 113);
                var geometry = PrinterPageGeometry.Create(page, dpiX, dpiY,
                    physicalWidth, physicalHeight, offsetX, offsetY);
                using (var metrics = new SkiaMixedTextMetrics()) SkiaPrinterRasterizer.Validate(page, metrics);
                // Validate and rasterize BEFORE starting a page, so most page-level
                // failures cannot create a half-finished page in the GDI spool job.
                using var bitmap = SkiaPrinterRasterizer.Render(page, dpi: 300);
                _cancellation.ThrowIfCancellationRequested();
                if (!_started)
                {
                    if (SetAbortProc(_dc, _abortProcedure) <= 0) CheckWin32("SetAbortProc");
                    var info = new DocInfo { Size = Marshal.SizeOf<DocInfo>(), Name = _title };
                    if (StartDocW(_dc, ref info) <= 0) CheckWin32("StartDoc");
                    _started = true;
                }
                if (StartPage(_dc) <= 0) CheckWin32("StartPage");
                var bitmapInfo = new BitmapInfo
                {
                    Header = new BitmapInfoHeader
                    {
                        Size = 40, Width = bitmap.Width, Height = -bitmap.Height,
                        Planes = 1, BitsPerPixel = 32, Compression = 0
                    }
                };
                _ = SetStretchBltMode(_dc, 4);
                var lines = StretchDIBits(_dc, geometry.DestinationX, geometry.DestinationY,
                    geometry.DestinationWidth, geometry.DestinationHeight,
                    0, 0, bitmap.Width, bitmap.Height, bitmap.GetPixels(), ref bitmapInfo, 0, 0x00CC0020);
                if (lines <= 0) CheckWin32("StretchDIBits");
                _cancellation.ThrowIfCancellationRequested();
                if (EndPage(_dc) <= 0) CheckWin32("EndPage");
                _pageCount++;
            }
            catch
            {
                _faulted = true;
                if (_started) { AbortDoc(_dc); _started = false; }
                throw;
            }
        }

        /// <summary>Complete the spool job after the report's final page; failure aborts the job.</summary>
        public void Complete()
        {
            if (_dc == 0) throw new ObjectDisposedException(nameof(StreamingWindowsPrintJob));
            if (_completed || _faulted) throw new InvalidOperationException("Printer job is no longer active.");
            if (!_started || _pageCount == 0) throw new InvalidOperationException("Cannot print an empty report.");
            try
            {
                _cancellation.ThrowIfCancellationRequested();
                if (EndDoc(_dc) <= 0) CheckWin32("EndDoc");
                _completed = true;
                _started = false;
            }
            catch
            {
                _faulted = true;
                if (_started) { AbortDoc(_dc); _started = false; }
                throw;
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            var dc = Interlocked.Exchange(ref _dc, 0);
            if (dc != 0)
            {
                if (_started && !_completed) AbortDoc(dc);
                DeleteDC(dc);
            }
            GC.KeepAlive(_abortProcedure);
        }
    }

    /// <summary>
    /// Validate the safety bound for forward-only direct printing before creating a
    /// printer device context. Microsoft Print to PDF needs a declared 1–100 page
    /// maximum because its GDI path rasterizes each page; a physical printer has
    /// no application-imposed page limit. A host may supply its own maximum for
    /// any destination. Also checks the installed driver identity for renamed queues.
    /// </summary>
    public static void ValidateStreamingDestinationWorkload(string printerName, int? maximumPages,
        string? driverName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(printerName);
        if (maximumPages is <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumPages), "Maximum pages must be positive.");
        if (!IsMicrosoftPrintToPdf(printerName, driverName)) return;
        if (maximumPages is null || maximumPages > 100)
            throw new InvalidOperationException(
                "Microsoft Print to PDF cannot accept an unbounded or over-100-page direct raster job. " +
                "Specify maximumPages between 1 and 100, or use the native Save PDF export for large reports.");
    }

    private static bool IsMicrosoftPrintToPdf(string printerName, string? driverName = null) =>
        string.Equals(printerName, "Microsoft Print to PDF", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(driverName, "Microsoft Print To PDF", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Reject unusually large raster jobs targeting the built-in Microsoft Print to PDF queue.
    /// This queue receives 300-DPI page bitmaps, not the native vector PDF written by
    /// Visual Reports. A large job can require many gigabytes of spool data and leave
    /// the Windows PDF driver processing a locked, incomplete output for a long time.
    /// Use Preview's Save PDF for large digital reports. This limit does not apply to
    /// physical printers or to the direct PDF export path.
    /// </summary>
    public static void ValidatePrintDestinationWorkload(string printerName, PrintPagePlan pages, int copies,
        string? driverName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(printerName);
        ArgumentNullException.ThrowIfNull(pages);
        ValidateCopies(copies);
        // Name matches the known built-in Windows queue. Other PDF drivers have
        // different behavior and must be qualified independently; do not guess.
        if (IsMicrosoftPrintToPdf(printerName, driverName)
            && (long)(pages.ToPage - pages.FromPage + 1) * copies > 100)
            throw new InvalidOperationException(
                "Microsoft Print to PDF is not suitable for this large raster print job " +
                "(over 100 printed pages). Cancel Print Settings and use Save PDF in " +
                "Visual Reports Preview for the complete report, or select a smaller " +
                "page range. This protects against an extremely large Windows spool job.");
    }

    /// <summary>Reject invalid copy counts before any driver or spooler work.</summary>
    public static void ValidateCopies(int copies)
    {
        if (copies < 1 || copies > 99)
            throw new ArgumentOutOfRangeException(nameof(copies), "Copies must be between 1 and 99.");
    }

    /// <summary>Selected printer and page range; dispose even if printing is cancelled or fails.</summary>
    public sealed class WindowsPrintJob : IDisposable
    {
        private nint _dc;
        private readonly PrintPagePlan _pages;
        private readonly string _title;
        private readonly int _copies;
        internal WindowsPrintJob(nint dc, PrintPagePlan pages, string title, string? printerName, int copies = 1)
        { _dc = dc; _pages = pages; _title = title; PrinterName = printerName; _copies = copies; }
        /// <summary>Queue selected by the Windows print dialog.</summary>
        public string? PrinterName { get; }
        /// <summary>One-based page plan from the Preview print settings.</summary>
        public PrintPagePlan Pages => _pages;

        /// <summary>
        /// Print the already composed pages at bounded 300 DPI raster resolution. Runs
        /// on a background worker so the Preview cancellation control stays responsive.
        /// Copies are collated by replaying the immutable composed pages in one GDI job.
        /// A job created via the old native dialog always uses one application-side copy.
        /// </summary>
        public void Print(ComposedReport report, CancellationToken cancellationToken, IProgress<int>? pageProgress = null)
        {
            if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
            ArgumentNullException.ThrowIfNull(report);
            if (report.Pages.Count != _pages.TotalPages) throw new ArgumentException("Report changed after printer selection.");
            // Also enforce for callers that obtained this job through the older
            // native PrintDlgW path instead of CreateForPrinter.
            if (!string.IsNullOrWhiteSpace(PrinterName))
            {
                ValidatePrintDestinationWorkload(PrinterName, _pages, _copies);
                var queue = InstalledPrinterCatalog.GetPrinterDetails(PrinterName);
                ValidatePrintDestinationWorkload(PrinterName, _pages, _copies, queue.Driver);
            }
            var dc = _dc;
            if (dc == 0) throw new ObjectDisposedException(nameof(WindowsPrintJob));
            cancellationToken.ThrowIfCancellationRequested();
            var dpiX = CheckedCap(dc, 88); // LOGPIXELSX
            var dpiY = CheckedCap(dc, 90); // LOGPIXELSY
            var paperWidth = CheckedCap(dc, 110); // PHYSICALWIDTH
            var paperHeight = CheckedCap(dc, 111); // PHYSICALHEIGHT
            var hardX = GetDeviceCaps(dc, 112); // PHYSICALOFFSETX
            var hardY = GetDeviceCaps(dc, 113); // PHYSICALOFFSETY
            // Preflight every selected page before opening a spool job, but do not
            // hold a second array of page references/geometry for huge disk-backed
            // reports. Check cancellation throughout, including before StartDoc.
            using (var metrics = new SkiaMixedTextMetrics())
                foreach (var index in _pages.PageIndices())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var page = report.Pages[index];
                    _ = PrinterPageGeometry.Create(page, dpiX, dpiY,
                        paperWidth, paperHeight, hardX, hardY);
                    SkiaPrinterRasterizer.Validate(page, metrics);
                }
            cancellationToken.ThrowIfCancellationRequested();
            // A printer driver can invoke this callback while StartPage/EndPage spools.
            // Keep the delegate rooted for the whole GDI job.
            AbortProcedure abort = (_, _) => cancellationToken.IsCancellationRequested ? 0 : 1;
            if (SetAbortProc(dc, abort) <= 0) CheckWin32("SetAbortProc");
            var info = new DocInfo { Size = Marshal.SizeOf<DocInfo>(), Name = _title };
            if (StartDocW(dc, ref info) <= 0) CheckWin32("StartDoc");
            var completed = false;
            try
            {
                var pageNumber = 0;
                for (var copy = 0; copy < _copies; copy++)
                foreach (var index in _pages.PageIndices())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var page = report.Pages[index];
                    var geometry = PrinterPageGeometry.Create(page, dpiX, dpiY,
                        paperWidth, paperHeight, hardX, hardY);
                    // Paint one page into a bounded, disposable surface; the original
                    // report remains immutable. No PDF or temp files are created.
                    using var bitmap = SkiaPrinterRasterizer.Render(page, dpi: 300);
                    cancellationToken.ThrowIfCancellationRequested();
                    if (StartPage(dc) <= 0) CheckWin32("StartPage");
                    var infoHeader = new BitmapInfo
                    {
                        Header = new BitmapInfoHeader
                        {
                            Size = 40,
                            Width = bitmap.Width,
                            Height = -bitmap.Height, // top-down BGRA, first scanline at top
                            Planes = 1, BitsPerPixel = 32,
                            Compression = 0 // BI_RGB; white opaque background
                        }
                    };
                    _ = SetStretchBltMode(dc, 4); // HALFTONE for downsampling
                    var lines = StretchDIBits(dc, geometry.DestinationX, geometry.DestinationY,
                        geometry.DestinationWidth, geometry.DestinationHeight, 0, 0,
                        bitmap.Width, bitmap.Height, bitmap.GetPixels(), ref infoHeader, 0, 0x00CC0020);
                    if (lines <= 0) CheckWin32("StretchDIBits");
                    cancellationToken.ThrowIfCancellationRequested();
                    if (EndPage(dc) <= 0) CheckWin32("EndPage");
                    pageProgress?.Report(++pageNumber);
                }
                cancellationToken.ThrowIfCancellationRequested();
                if (EndDoc(dc) <= 0) CheckWin32("EndDoc");
                completed = true;
            }
            finally
            {
                if (!completed) AbortDoc(dc); // fail closed/cancel pending spool job
                GC.KeepAlive(abort);
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            var dc = Interlocked.Exchange(ref _dc, 0);
            if (dc != 0) DeleteDC(dc);
        }
    }

    // DEVNAMES: four WORD offsets (in WCHARs), then driver/device/port strings.
    internal static byte[] BuildDeviceNamesData(string name, string port)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(port);
        const string driver = "winspool";
        var deviceOffset = checked(4 + driver.Length + 1);
        var portOffset = checked(deviceOffset + name.Length + 1);
        if (portOffset + port.Length + 1 > ushort.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(name), "Printer identity is too long for Windows DEVNAMES.");
        var utf16 = Encoding.Unicode.GetBytes(driver + "\0" + name + "\0" + port + "\0");
        var result = new byte[8 + utf16.Length];
        BitConverter.TryWriteBytes(result.AsSpan(0, 2), (ushort)4);
        BitConverter.TryWriteBytes(result.AsSpan(2, 2), (ushort)deviceOffset);
        BitConverter.TryWriteBytes(result.AsSpan(4, 2), (ushort)portOffset);
        utf16.CopyTo(result, 8); // wDefault=0 for a specific queue.
        return result;
    }

    private static nint AllocateDeviceNames(string printerName, string portName)
    {
        var bytes = BuildDeviceNamesData(printerName, portName);
        var handle = GlobalAlloc(0x0002u | 0x0040u, (nuint)bytes.Length); // GMEM_MOVEABLE | GMEM_ZEROINIT
        if (handle == 0) throw new Win32Exception(Marshal.GetLastPInvokeError(), "Unable to initialize printer.");
        try
        {
            var ptr = GlobalLock(handle);
            if (ptr == 0) throw new Win32Exception(Marshal.GetLastPInvokeError(), "Unable to initialize printer.");
            try { Marshal.Copy(bytes, 0, ptr, bytes.Length); }
            finally { GlobalUnlock(handle); }
            return handle;
        }
        catch { GlobalFree(handle); throw; }
    }

    private static string? ReadPrinterName(nint handle)
    {
        if (handle == 0) return null;
        var ptr = GlobalLock(handle);
        if (ptr == 0) throw new Win32Exception(Marshal.GetLastPInvokeError(), "Unable to inspect selected printer.");
        try
        {
            var offset = (ushort)Marshal.ReadInt16(ptr, 2);
            if ((nuint)(offset * 2L) >= GlobalSize(handle))
                throw new InvalidOperationException("Windows returned invalid selected-printer information.");
            return Marshal.PtrToStringUni(ptr + offset * 2);
        }
        finally { GlobalUnlock(handle); }
    }

    private static int CheckedCap(nint dc, int code)
    {
        var value = GetDeviceCaps(dc, code);
        if (value <= 0) throw new InvalidOperationException($"Printer driver supplied invalid device capability {code}.");
        return value;
    }

    private static void CheckWin32(string operation)
    {
        var error = Marshal.GetLastPInvokeError();
        throw error > 0 ? new Win32Exception(error, $"Printer operation {operation} failed.") :
            new InvalidOperationException($"Printer operation {operation} failed; the printer driver returned no error code.");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PrintDialogData
    {
        public uint Size; public nint Owner; public nint DeviceMode; public nint DeviceNames;
        public nint PrinterDc; public uint Flags;
        public ushort FirstPage; public ushort LastPage; public ushort MinimumPage;
        public ushort MaximumPage; public ushort Copies;
        public nint Instance; public nint Data; public nint PrintHook; public nint SetupHook;
        public nint PrintTemplate; public nint SetupTemplate;
        public nint Template; public nint SetupTemplateHandle;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DocInfo
    {
        public int Size;
        [MarshalAs(UnmanagedType.LPWStr)] public string Name;
        public nint Output;
        public nint DataType;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size; public int Width; public int Height; public ushort Planes;
        public ushort BitsPerPixel; public uint Compression; public uint SizeImage;
        public int XPelsPerMeter; public int YPelsPerMeter; public uint ColorsUsed; public uint ImportantColors;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo { public BitmapInfoHeader Header; public uint Color; }
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int AbortProcedure(nint deviceContext, int errorCode);

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, EntryPoint = "PrintDlgW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PrintDlgW(ref PrintDialogData dialog);
    [DllImport("comdlg32.dll", EntryPoint = "CommDlgExtendedError")]
    private static extern uint CommDlgExtendedError();
    [DllImport("kernel32.dll", EntryPoint = "GlobalAlloc", SetLastError = true)]
    private static extern nint GlobalAlloc(uint flags, nuint size);
    [DllImport("kernel32.dll", EntryPoint = "GlobalLock", SetLastError = true)]
    private static extern nint GlobalLock(nint handle);
    [DllImport("kernel32.dll", EntryPoint = "GlobalUnlock", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalUnlock(nint handle);
    [DllImport("kernel32.dll", EntryPoint = "GlobalSize", SetLastError = true)]
    private static extern nuint GlobalSize(nint handle);
    [DllImport("kernel32.dll", EntryPoint = "GlobalFree")]
    private static extern nint GlobalFree(nint handle);
    [DllImport("gdi32.dll", EntryPoint = "CreateDCW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateDCW(string driver, string device, string? output, nint initData);
    [DllImport("gdi32.dll", EntryPoint = "DeleteDC")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll", EntryPoint = "GetDeviceCaps")]
    private static extern int GetDeviceCaps(nint dc, int index);
    [DllImport("gdi32.dll", EntryPoint = "StartDocW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int StartDocW(nint dc, ref DocInfo doc);
    [DllImport("gdi32.dll", EntryPoint = "EndDoc", SetLastError = true)]
    private static extern int EndDoc(nint dc);
    [DllImport("gdi32.dll", EntryPoint = "AbortDoc", SetLastError = true)]
    private static extern int AbortDoc(nint dc);
    [DllImport("gdi32.dll", EntryPoint = "StartPage", SetLastError = true)]
    private static extern int StartPage(nint dc);
    [DllImport("gdi32.dll", EntryPoint = "EndPage", SetLastError = true)]
    private static extern int EndPage(nint dc);
    [DllImport("gdi32.dll", EntryPoint = "SetAbortProc", SetLastError = true)]
    private static extern int SetAbortProc(nint dc, AbortProcedure procedure);
    [DllImport("gdi32.dll", EntryPoint = "SetStretchBltMode", SetLastError = true)]
    private static extern int SetStretchBltMode(nint dc, int mode);
    [DllImport("gdi32.dll", EntryPoint = "StretchDIBits", SetLastError = true)]
    private static extern int StretchDIBits(nint dc, int xDst, int yDst, int dstWidth, int dstHeight,
        int xSrc, int ySrc, int srcWidth, int srcHeight, nint pixels,
        ref BitmapInfo bitmap, uint usage, uint rasterOperation);
}

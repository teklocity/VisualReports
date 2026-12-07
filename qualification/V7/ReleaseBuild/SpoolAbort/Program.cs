using VisualReports.Engine;
using VisualReports.Printing.Windows;

// Real Windows-only proof of cancellation AFTER first EndPage, not preflight.
// The wrapper checks the exact virtual queue driver/port, and monitors only the unique title.
if (!OperatingSystem.IsWindows())
{
    try { WindowsPrinterService.CreateForPrinter("Microsoft Print to PDF", PrintPagePlan.Create(2, false, 1, 2), "guard"); }
    catch (PlatformNotSupportedException) { Console.WriteLine("PASS unsupported platform guard; native spool NOT exercised"); return 0; }
    return 1;
}
if (args.Length != 1 || !args[0].StartsWith("VR7-ABORT-", StringComparison.Ordinal) || args[0].Length > 64)
    throw new InvalidOperationException("Run only via the virtual-queue-checked operator wrapper.");
const string queue = "Microsoft Print to PDF";
if (!InstalledPrinterCatalog.GetInstalledPrinters().Any(p => p.Name == queue))
    throw new InvalidOperationException("Virtual queue missing; no fallback.");
var report = new ComposedReport([new ComposedPage(612,792,[new DrawText("Synthetic abort test 1",40,60,12)]),new ComposedPage(612,792,[new DrawText("Synthetic abort test 2",40,60,12)])]);
using var cancel = new CancellationTokenSource();
var calls = 0;
using var job = WindowsPrinterService.CreateForPrinter(queue, PrintPagePlan.Create(2,false,1,2), args[0], copies:1);
try
{
    job.Print(report,cancel.Token,new InlineProgress(n => {
        calls++;
        Console.WriteLine($"AFTER_ENDPAGE {n}");
        if(n != 1 || calls != 1) throw new InvalidOperationException("Unexpected print progress");
        cancel.Cancel();
        Console.WriteLine("CANCEL_REQUESTED after first EndPage; second page must not print");
    }));
    throw new InvalidOperationException("Print completed rather than canceling");
}
catch(OperationCanceledException) when(calls==1 && cancel.IsCancellationRequested)
{
    Console.WriteLine("PASS post-EndPage cancellation propagated; source finally calls AbortDoc; check virtual queue separately");
    return 0;
}
sealed class InlineProgress(Action<int> action): IProgress<int> { public void Report(int value)=>action(value); }

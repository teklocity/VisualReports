using System.Collections;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using VisualReports.Engine;
using VisualReports.Pdf;

// Package-only PDF boundary tests. No UI or simulated Windows driver acceptance.
var root = Path.Combine(Path.GetTempPath(), "vr-v7-pdf-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
var passed = 0;
try
{
    Console.WriteLine("Engine assembly: " + typeof(ComposedReport).Assembly.FullName);
    Console.WriteLine("PDF assembly: " + typeof(PdfWriter).Assembly.FullName);
    await Case("active worker cancel, existing valid local PDF preserved, temporary sibling deleted", () => Cancel(true));
    await Case("active worker cancel, new destination absent, temporary sibling deleted", () => Cancel(false));
    await Case("late invalid page leaves existing PDF unchanged", Failure);
    await Case("disk-backed 1000 pages: cache bounds, output, store cleanup", () => Large(1000));
    await Case("disk-backed 5000 pages: cache bounds, output, store cleanup", () => Large(5000));
    Console.WriteLine($"RESULT {passed}/5 PASS (PDF boundary only)");
}
finally { Directory.Delete(root, true); }

async Task Case(string name, Func<Task> test)
{
    await test(); ++passed; Console.WriteLine("PASS " + name);
}
static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
static ComposedPage Page(int i) => new(612, 792, [new DrawText($"Page {i}", 20, 40, 12)]);
static ComposedReport Original() => new([Page(0)]);
static Task Export(ComposedReport report, string path, CancellationToken token = default) =>
    LocalAtomicFile.WriteAsync(path, stream => { PdfWriter.Write(report, stream, token); return Task.CompletedTask; }, token);
static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
async Task Cancel(bool existing)
{
    var dir = Directory.CreateDirectory(Path.Combine(root, existing ? "existing" : "new")).FullName;
    var file = Path.Combine(dir, "result.pdf");
    if (existing) await Export(Original(), file);
    var hash = existing ? Hash(file) : null;
    using var cts = new CancellationTokenSource();
    using var pages = new GatedPages(64);
    var work = Task.Run(() => Export(new ComposedReport(pages), file, cts.Token));
    try
    {
        await pages.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Require(!work.IsCompleted, "Worker completed before cancellation; NOT EXERCISED");
        Require(Directory.GetFiles(dir, "*.tmp").Length == 1, "Atomic output did not open its temporary sibling");
        Require(pages.InRead, "Worker is not inside page read");
        cts.Cancel();
    }
    finally { pages.Release.Set(); }
    try { await work.WaitAsync(TimeSpan.FromSeconds(10)); throw new InvalidOperationException("Expected actual cancellation"); }
    catch (OperationCanceledException) when (cts.IsCancellationRequested) { }
    Require(!pages.InRead, "Worker did not exit page read");
    Require(existing ? File.Exists(file) && Hash(file) == hash : !File.Exists(file), "Destination changed");
    Require(Directory.GetFiles(dir).Length == (existing ? 1 : 0), "Temporary sibling leaked");
    Console.WriteLine($"  worker entered/exited; cancellation observed; original hash={hash ?? "not present"}");
}
async Task Failure()
{
    var dir = Directory.CreateDirectory(Path.Combine(root, "failure")).FullName;
    var file = Path.Combine(dir, "result.pdf");
    await Export(Original(), file);
    var hash = Hash(file);
    var invalid = new ComposedPage(612, 792, [new DrawText("unsupported \u4e2d", 20, 40, 12)]);
    try { await Export(new ComposedReport([Page(1), invalid]), file); throw new InvalidOperationException("Invalid late page accepted"); }
    catch (NotSupportedException) { }
    Require(Hash(file) == hash && Directory.GetFiles(dir).Length == 1, "Failure changed destination or leaked temp");
}
async Task Large(int count)
{
    var file = Path.Combine(root, $"large-{count}.pdf");
    string? storePath;
    using (var store = new HybridPageStore(memoryBudgetBytes: 8192, maxInMemoryPages: 2, maxCachedPages: 4))
    {
        for (var i = 0; i < count; i++) store.WritePage(Page(i));
        storePath = store.TemporaryFilePath;
        Require(store.IsDiskBacked && storePath is not null && File.Exists(storePath), "No disk-backed store");
        var watch = Stopwatch.StartNew();
        await Export(store.AsComposedReport(), file);
        Require(store.CachedPageCount <= 4 && store.RetainedPageBytes <= 8192, "Store cache exceeds budget");
        var text = Encoding.ASCII.GetString(File.ReadAllBytes(file));
        Require(text.StartsWith("%PDF-") && text.Contains($"/Count {count} ") && text.TrimEnd().EndsWith("%%EOF"), "PDF structure/page count mismatch");
        Console.WriteLine($"  pages={count}; store retained={store.RetainedPageBytes}; cached={store.CachedPageCount}; PDF bytes={new FileInfo(file).Length}; elapsed={watch.Elapsed.TotalMilliseconds:F0}ms");
    }
    Require(!File.Exists(storePath), "Disk page-store file leaked");
}

sealed class GatedPages(int count) : IReadOnlyList<ComposedPage>, IDisposable
{
    private int _entered;
    private int _inRead;
    public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public ManualResetEventSlim Release { get; } = new(false);
    public bool InRead => Volatile.Read(ref _inRead) != 0;
    public int Count => count;
    public ComposedPage this[int i]
    {
        get
        {
            if (i < 0 || i >= count) throw new ArgumentOutOfRangeException(nameof(i));
            if (Interlocked.Exchange(ref _entered, 1) == 0)
            {
                Volatile.Write(ref _inRead, 1); Entered.TrySetResult();
                try { if (!Release.Wait(TimeSpan.FromSeconds(15))) throw new TimeoutException("Worker barrier timed out"); }
                finally { Volatile.Write(ref _inRead, 0); }
            }
            return new ComposedPage(612, 792, [new DrawText($"Page {i}", 20, 40, 12)]);
        }
    }
    public IEnumerator<ComposedPage> GetEnumerator() { for (var i = 0; i < Count; i++) yield return this[i]; }
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    public void Dispose() => Release.Dispose();
}

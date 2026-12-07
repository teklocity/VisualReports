using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Preview.Avalonia;

// Independent binary-only test. Real Avalonia UI and export worker; deterministic
// injected file-picker result, NOT native dialog or native printer acceptance.
AppBuilder.Configure(() => new LifecycleApp()).UsePlatformDetect()
    .With<IStorageProviderFactory>(new PickerFactory())
    .StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);

sealed class LifecycleApp : Application
{
    public override void Initialize() => Styles.Add(new FluentTheme());
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new Window { Width = 900, Height = 650, Title = "Private integrated PDF lifecycle qualification" };
            desktop.MainWindow = window;
            window.Opened += (_, _) => Dispatcher.UIThread.Post(async () =>
            {
                int exit = 1;
                try { await new Suite(window).Run(); exit = 0; }
                catch (Exception ex) { Console.Error.WriteLine("FAIL " + ex); }
                finally { desktop.Shutdown(exit); }
            });
        }
        base.OnFrameworkInitializationCompleted();
    }
}
sealed class PickerFactory : IStorageProviderFactory
{
    public static string? Destination;
    public static int Requests;
    public IStorageProvider CreateProvider(TopLevel topLevel) => Proxy.Make<IStorageProvider>((method, _) =>
        method.Name switch
        {
            "get_CanSave" => true,
            "get_CanOpen" or "get_CanPickFolder" => false,
            "SaveFilePickerAsync" => Task.FromResult<IStorageFile?>(Pick()),
            _ => throw new NotSupportedException("Unexercised storage API: " + method.Name)
        });
    static IStorageFile? Pick()
    {
        Requests++;
        return Destination is string path ? Proxy.Make<IStorageFile>((method, _) => method.Name switch
        {
            "get_Path" => new Uri(path), "get_Name" => Path.GetFileName(path),
            "Dispose" => null, _ => throw new NotSupportedException("Unexercised file API: " + method.Name)
        }) : null;
    }
}
class Proxy : DispatchProxy
{
    Func<MethodInfo, object?[]?, object?>? _handler;
    public static T Make<T>(Func<MethodInfo, object?[]?, object?> handler) where T : class
    {
        var instance = Create<T, Proxy>(); ((Proxy)(object)instance)._handler = handler; return instance;
    }
    protected override object? Invoke(MethodInfo? method, object?[]? args) => _handler!(method!, args);
}
sealed class Suite(Window window)
{
    readonly string _root = Path.Combine(Path.GetTempPath(), "vr7-ui-" + Guid.NewGuid().ToString("N"));
    static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    static ComposedPage Page(int i) => new(612,792,[new DrawText("Page " + i,20,40,12)]);
    static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    static void Seed(string path) { using var stream = File.Create(path); PdfWriter.Write(new ComposedReport([Page(-1)]),stream); }
    static Button ButtonFor(ReportPreviewControl viewer, string content) => viewer.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Content,content));
    static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    static async Task Until(Func<bool> condition, string label)
    {
        var limit = DateTime.UtcNow.AddSeconds(8);
        while (!condition()) { if (DateTime.UtcNow > limit) throw new TimeoutException(label); await Task.Delay(15); }
    }
    ReportPreviewControl Attach(TrackedPages pages, bool owned, bool viewOnly = false)
    {
        var viewer = new ReportPreviewControl(new ComposedReport(pages), "Lifecycle report", owned ? pages : null, usesInstalledFonts:false, viewOnly:viewOnly);
        window.Content = viewer; window.UpdateLayout(); return viewer;
    }
    public async Task Run()
    {
        Directory.CreateDirectory(_root);
        try
        {
            await Borrowed();
            await CancelDialogAndSuccess();
            await ActiveCancel(false);
            await ActiveCancel(true);
            await StandaloneClose();
            Console.WriteLine("RESULT 5/5 PASS (integrated Avalonia PDF lifecycle, injected picker, no print)");
        }
        finally { window.Content = null; Directory.Delete(_root,true); }
    }
    async Task Borrowed()
    {
        using var pages = new TrackedPages();
        var viewer = Attach(pages,false,true);
        Require(viewer.ViewOnly && !viewer.GetVisualDescendants().OfType<Button>().Any(b => Equals(b.Content,"Save PDF…") || Equals(b.Content,"Print…")),"View-only output present");
        try { viewer.ShowPage(-1); throw new Exception("Invalid page accepted"); } catch (ArgumentOutOfRangeException) {}
        window.Content = null; await Task.Delay(25); Require(pages.Disposals == 0,"Detach disposed borrowed store");
        window.Content = viewer; viewer.ShowPage(2); Require(viewer.DisplayedPageNumber == 3,"Reattach navigation failed");
        viewer.Dispose(); viewer.Dispose(); window.Content = null;
        Require(pages.Disposals == 0 && File.Exists(pages.StorePath) && pages[0].Width == 612,"Borrowed resource disposed");
        Console.WriteLine("PASS borrowed ownership, view-only, invalid index, detach/reattach, repeated viewer disposal");
    }
    async Task CancelDialogAndSuccess()
    {
        using var pages = new TrackedPages(); var viewer = Attach(pages,false);
        var save = ButtonFor(viewer,"Save PDF…"); var prior = PickerFactory.Requests;
        PickerFactory.Destination = null; Click(save);
        await Until(() => PickerFactory.Requests == prior+1 && save.IsEnabled,"Cancelled picker did not return");
        Require(pages.WorkerReads == 0,"Cancelled picker initiated export");
        var path = Path.Combine(_root,"success.pdf"); PickerFactory.Destination = path; Click(save);
        await Until(() => save.IsEnabled && viewer.Status.Contains("successfully"),"PDF success did not complete: " + viewer.Status);
        Require(File.Exists(path) && File.ReadAllText(path).StartsWith("%PDF-") && pages.WorkerReads > 0,"Actual UI PDF export invalid");
        viewer.Dispose(); window.Content = null; File.Delete(path);
        Console.WriteLine("PASS cancelled picker no worker; actual Save PDF click worker and valid local PDF");
    }
    async Task StandaloneClose()
    {
        var dir = Directory.CreateDirectory(Path.Combine(_root,"standalone")).FullName;
        var path = Path.Combine(dir,"standalone.pdf");
        var pages = new TrackedPages();
        var report = new ComposedReport(pages);
        var wrapper = new ReportPreviewWindow(report,"Standalone lifecycle",pages,usesInstalledFonts:false);
        int events = 0; bool eventOnUi = false;
        wrapper.OwnedPageStoreReleased += (_,_) => { events++; eventOnUi = Dispatcher.UIThread.CheckAccess(); };
        wrapper.Show(window); wrapper.UpdateLayout();
        var viewer = wrapper.Content as ReportPreviewControl ?? throw new InvalidOperationException("Wrapper does not host shared control");
        var save = ButtonFor(viewer,"Save PDF…");
        PickerFactory.Destination = path; Click(save);
        await Until(() => save.IsEnabled && viewer.Status.Contains("successfully"),"Standalone export failed");
        var direct = Path.Combine(dir,"direct.pdf"); using (var stream = File.Create(direct)) PdfWriter.Write(report,stream);
        Require(Hash(path) == Hash(direct),"Standalone UI PDF and shared direct PDF differ");
        File.Delete(direct); var hash = Hash(path);
        try
        {
            pages.Arm(); Click(save); await pages.Entered.Task.WaitAsync(TimeSpan.FromSeconds(8));
            Require(pages.InRead && pages.Disposals == 0,"Standalone worker not active");
            wrapper.Close(); Require(events == 0 && pages.Disposals == 0,"Wrapper closed released active store");
        }
        finally { pages.Release.Set(); }
        await Until(() => events == 1,"Standalone deferred release not observed");
        Require(eventOnUi && pages.Disposals == 1 && !pages.InRead && !File.Exists(pages.StorePath),"Standalone release failed");
        Require(Hash(path) == hash && Directory.GetFiles(dir).Length == 1,"Standalone rollback failed");
        Console.WriteLine("PASS standalone shared viewer and direct PDF byte equality; actual preview window close during export; deferred release, atomic rollback");
    }
    async Task ActiveCancel(bool dispose)
    {
        var dir = Directory.CreateDirectory(Path.Combine(_root,dispose?"dispose":"cancel")).FullName;
        var path = Path.Combine(dir,"original.pdf"); Seed(path); var hash = Hash(path);
        var pages = new TrackedPages(); var viewer = Attach(pages,true);
        int events = 0; bool eventOnUi = false;
        viewer.OwnedPageStoreReleased += (_,_) => { events++; eventOnUi = Dispatcher.UIThread.CheckAccess(); };
        var save = ButtonFor(viewer,"Save PDF…"); var cancel = ButtonFor(viewer,"Cancel operation");
        try
        {
            PickerFactory.Destination = path; pages.Arm(); Click(save);
            await pages.Entered.Task.WaitAsync(TimeSpan.FromSeconds(8));
            Require(pages.InRead && pages.Disposals == 0 && File.Exists(pages.StorePath),"Worker not active or early release");
            Require(!save.IsEnabled && cancel.IsVisible,"Active operation controls incorrect");
            var requests = PickerFactory.Requests; Click(save); Require(PickerFactory.Requests == requests,"Concurrent export accepted");
            viewer.ShowPage(3); Require(viewer.DisplayedPageNumber == 4,"UI navigation blocked during worker");
            Require(Directory.GetFiles(dir,"*.tmp").Length == 1,"Atomic sibling missing");
            if (dispose) { window.Content = null; viewer.Dispose(); viewer.Dispose(); Require(events == 0 && pages.Disposals == 0 && File.Exists(pages.StorePath),"Store released while worker active"); }
            else { Click(cancel); Require(pages.Disposals == 0,"Cancellation released live owned store"); }
        }
        finally { pages.Release.Set(); }
        if (dispose) await Until(() => events == 1,"Deferred release event not observed");
        else { await Until(() => save.IsEnabled && viewer.Status.Contains("cancelled"),"Cancel did not complete: " + viewer.Status); Require(events == 0 && pages.Disposals == 0,"Cancel disposed live store"); viewer.Dispose(); viewer.Dispose(); window.Content = null; }
        Require(events == 1 && eventOnUi && pages.Disposals == 1 && !pages.InRead && !File.Exists(pages.StorePath),"Exactly-once UI release/cleanup failed");
        Require(Hash(path) == hash && Directory.GetFiles(dir).Length == 1,"Original changed or temporary sibling leaked");
        Console.WriteLine("PASS active worker " + (dispose?"host removal + disposal":"cancel button") + ", concurrent request refused, navigation responsive, original PDF preserved, temp cleanup, exactly-once owned store release");
    }
}
sealed class TrackedPages : IReadOnlyList<ComposedPage>, IDisposable
{
    readonly HybridPageStore _store = new(memoryBudgetBytes:8192,maxInMemoryPages:2,maxCachedPages:4);
    readonly IReadOnlyList<ComposedPage> _pages;
    readonly int _uiThread = Environment.CurrentManagedThreadId;
    int _armed, _entered, _inRead, _disposals, _reads;
    public TrackedPages()
    {
        for (int i=0;i<64;i++) _store.WritePage(new ComposedPage(612,792,[new DrawText("Page "+i,20,40,12)]));
        _pages = _store.AsComposedReport().Pages;
        StorePath = _store.TemporaryFilePath ?? throw new InvalidOperationException("Expected disk-backed store");
    }
    public string StorePath {get;}
    public int Disposals => Volatile.Read(ref _disposals);
    public int WorkerReads => Volatile.Read(ref _reads);
    public bool InRead => Volatile.Read(ref _inRead)!=0;
    public TaskCompletionSource Entered {get;} = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public ManualResetEventSlim Release {get;} = new(false);
    public void Arm()=>Volatile.Write(ref _armed,1);
    public int Count => _pages.Count;
    public ComposedPage this[int i]
    {
        get
        {
            if (Environment.CurrentManagedThreadId != _uiThread)
            {
                Interlocked.Increment(ref _reads);
                if (Volatile.Read(ref _armed)!=0 && Interlocked.Exchange(ref _entered,1)==0)
                {
                    Volatile.Write(ref _inRead,1); Entered.TrySetResult();
                    try { if(!Release.Wait(TimeSpan.FromSeconds(12))) throw new TimeoutException("Worker barrier"); return _pages[i]; }
                    finally { Volatile.Write(ref _inRead,0); }
                }
            }
            return _pages[i];
        }
    }
    public IEnumerator<ComposedPage> GetEnumerator(){for(int i=0;i<Count;i++)yield return this[i];}
    IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    public void Dispose(){ if(Interlocked.Increment(ref _disposals)!=1)throw new InvalidOperationException("Store disposed twice"); if(InRead)throw new InvalidOperationException("Store disposed during read"); _store.Dispose(); Release.Dispose(); }
}

using System.Collections;
using VisualReports.Engine;

// Test-only page source. The UI thread always reads normally; a selected worker read
// waits at a bounded barrier. No production hooks or reflection.
internal sealed class TrackedPages : IReadOnlyList<ComposedPage>, IDisposable
{
    readonly HybridPageStore _store = new(memoryBudgetBytes:8192,maxInMemoryPages:2,maxCachedPages:4);
    readonly IReadOnlyList<ComposedPage> _pages;
    readonly int _uiThread = Environment.CurrentManagedThreadId;
    int _armed, _entered, _inRead, _disposals, _reads;
    public TrackedPages()
    {
        for (int i=0;i<8;i++) _store.WritePage(new ComposedPage(612,792,[new DrawText("Lifecycle page "+i,20,40,12)]));
        _pages = _store.AsComposedReport().Pages;
        StorePath = _store.TemporaryFilePath ?? throw new InvalidOperationException("Expected disk-backed store");
    }
    public string StorePath {get;}
    public int Disposals => Volatile.Read(ref _disposals);
    public int WorkerReads => Volatile.Read(ref _reads);
    public bool InRead => Volatile.Read(ref _inRead)!=0;
    public TaskCompletionSource Entered {get;} = new(TaskCreationOptions.RunContinuationsAsynchronously);
    // Task-based release: no disposable synchronization handle to race with worker exit.
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public void Arm()=>Volatile.Write(ref _armed,1);
    public void Unblock()=>_release.TrySetResult();
    public int Count => _pages.Count;
    public ComposedPage this[int i]
    {
        get
        {
            if (Environment.CurrentManagedThreadId != _uiThread)
            {
                Interlocked.Increment(ref _reads);
                if (Volatile.Read(ref _armed)!=0)
                {
                    if (Interlocked.Exchange(ref _entered,1)!=0) throw new InvalidOperationException("Fail-closed: unexpected second worker read; no print qualification.");
                    Volatile.Write(ref _inRead,1); Entered.TrySetResult();
                    try { if(!_release.Task.Wait(TimeSpan.FromSeconds(20))) throw new TimeoutException("Worker barrier"); return _pages[i]; }
                    finally { Volatile.Write(ref _inRead,0); }
                }
            }
            return _pages[i];
        }
    }
    public IEnumerator<ComposedPage> GetEnumerator(){for(int i=0;i<Count;i++)yield return this[i];}
    IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    public void Dispose(){ if(Interlocked.Increment(ref _disposals)!=1)throw new InvalidOperationException("Store disposed twice"); if(InRead)throw new InvalidOperationException("Store disposed during read"); _store.Dispose(); }
}

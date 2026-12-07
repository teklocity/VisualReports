using VisualReports.Engine;
using VisualReports.Pdf;
// Console main must keep the creating thread distinct from the worker.
var pages = new TrackedPages(); var path=pages.StorePath; pages.Arm();
using var cts=new CancellationTokenSource();
var task=Task.Run(()=>{using var s=new MemoryStream();PdfWriter.Write(new ComposedReport(pages),s,cts.Token);});
if(!pages.Entered.Task.Wait(TimeSpan.FromSeconds(5))||!pages.InRead||pages.Disposals!=0||!File.Exists(path))throw new Exception("Barrier not active");
if(pages[0].Width!=612)throw new Exception("UI read failed");
cts.Cancel();pages.Unblock();try{task.GetAwaiter().GetResult();throw new Exception("Cancellation missing");}catch(OperationCanceledException){}
if(pages.InRead||pages.WorkerReads<1)throw new Exception("Worker still active");
pages.Dispose();if(File.Exists(path)||pages.Disposals!=1)throw new Exception("Release failed");
Console.WriteLine("PASS test-only TrackedPages: worker barrier, creating-thread read, cancellation, disk store release");

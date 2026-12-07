using System.Drawing;
using System.Security.Cryptography;
using System.Windows.Forms;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Preview.WinForms;

internal static class Program
{
    [STAThread]
    static int Main()
    {
        var output = Environment.GetEnvironmentVariable("VR_WINFORMS_LIFECYCLE_RESULTS");
        if (string.IsNullOrWhiteSpace(output) || !Directory.Exists(output)) return 2;
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using var host = new Form { Text="Private WinForms lifecycle qualification — no printing", Width=1050, Height=780, StartPosition=FormStartPosition.CenterScreen };
        var suite = new Suite(host, output);
        host.Shown += (_,_) => host.BeginInvoke(new Action(async () =>
        {
            try { await suite.Run(); suite.Record("RESULT 5/5 PASS — native PDF lifecycle; NO PRINT JOB SUBMITTED"); suite.ExitCode=0; }
            catch (Exception ex) { suite.Record("FAIL "+ex); }
            finally { host.Close(); }
        }));
        host.FormClosing += (_,e) => { if(suite.Running) e.Cancel=true; };
        Application.Run(host);
        return suite.ExitCode;
    }
}
internal sealed class Suite(Form host,string root)
{
    public int ExitCode=1;
    public bool Running;
    readonly Panel _panel=new() { Dock=DockStyle.Fill };
    readonly Label _instructions=new() { Dock=DockStyle.Top, Height=66, AutoEllipsis=false };
    static void Require(bool condition,string message) { if(!condition) throw new InvalidOperationException(message); }
    static string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    public void Record(string text)=>File.AppendAllText(Path.Combine(root,"WinForms-Lifecycle.txt"),DateTimeOffset.Now.ToString("O")+" "+text+Environment.NewLine);
    ReportPreviewControl Attach(TrackedPages pages,bool own,bool viewOnly=false)
    {
        var viewer=new ReportPreviewControl(new ComposedReport(pages),"Private PDF lifecycle",own?pages:null,usesInstalledFonts:false,viewOnly:viewOnly);
        _panel.Controls.Add(viewer); return viewer;
    }
    void Remove(ReportPreviewControl viewer){_panel.Controls.Remove(viewer);viewer.Dispose();}
    void Prompt(Form owner,string message)
    {
        _instructions.Text=message; Record("OPERATOR PROMPT: "+message);
        MessageBox.Show(owner,message,"Lifecycle qualification — next action",MessageBoxButtons.OK,MessageBoxIcon.Information);
    }
    static void CopyTestPath(string path) { try { Clipboard.SetText(path); } catch (System.Runtime.InteropServices.ExternalException) { } }
    string CaseFolder(string name)=>Directory.CreateDirectory(Path.Combine(root,name)).FullName;
    static void Seed(string path){using var s=File.Create(path);PdfWriter.Write(new ComposedReport([new ComposedPage(612,792,[new DrawText("Original",20,40,12)])]),s);}
    static async Task<bool> MustCancel(Task<bool> work)
    {
        try { await work.WaitAsync(TimeSpan.FromSeconds(30)); }
        catch(OperationCanceledException){return true;}
        throw new InvalidOperationException("Active worker did not report cancellation.");
    }
    static async Task RejectBusy(Func<Task<bool>> operation)
    {
        try { await operation(); }
        catch(InvalidOperationException ex) when(ex.Message.Contains("already running",StringComparison.Ordinal)){return;}
        throw new InvalidOperationException("Concurrent output request was not rejected.");
    }
    public async Task Run()
    {
        Running=true;
        host.Controls.Add(_panel);host.Controls.Add(_instructions);
        try { Borrowed(); await NativeDialog(); await Active("cancel",false,false); await Active("dispose",true,false); await Active("standalone",true,true); }
        finally { Running=false; }
    }
    void Borrowed()
    {
        using var pages=new TrackedPages();var viewer=Attach(pages,false,true);
        Require(viewer.ViewOnly,"View-only missing");
        try { viewer.ShowPage(-1); throw new Exception("Invalid page accepted"); } catch(ArgumentOutOfRangeException){}
        _panel.Controls.Remove(viewer); Require(pages.Disposals==0,"Borrowed store disposed on detach");
        _panel.Controls.Add(viewer);viewer.ShowPage(2);Require(viewer.DisplayedPageNumber==3,"Reattachment navigation failed");
        Remove(viewer);viewer.Dispose();Require(pages.Disposals==0&&File.Exists(pages.StorePath),"Borrowed resource disposed");
        Record("PASS borrowed store, invalid page, detach/reattach and repeated disposal");
    }
    async Task NativeDialog()
    {
        using var pages=new TrackedPages();var viewer=Attach(pages,false);
        try
        {
            Prompt(host,"Step 1 of 5 dialogs: click Cancel in the actual Save PDF dialog. Do not save a file.");
            Require(!await viewer.SavePdfAsync(),"Canceled dialog returned success");Require(pages.WorkerReads==0,"Canceled dialog started worker");
            var folder=CaseFolder("success");var path=Path.Combine(folder,"test.pdf");
            Prompt(host,"Step 2 of 5 dialogs: save to this NEW test file only. Paste this full path into File name:\n"+path);
            CopyTestPath(path);
            Require(await viewer.SavePdfAsync(),"Expected successful export");Require(File.Exists(path)&&pages.WorkerReads>0,"Actual viewer PDF missing");
            var direct=Path.Combine(folder,"direct.pdf");using(var s=File.Create(direct))PdfWriter.Write(new ComposedReport(pages),s);
            Require(Hash(path)==Hash(direct),"Viewer and direct PDF differ");Require(!Directory.GetFiles(folder,"*.tmp").Any(),"Temporary PDF leaked");
            Record("PASS real dialog cancellation and success, worker execution, direct PDF equivalence");
        }
        finally{Remove(viewer);}
    }
    async Task Active(string name,bool dispose,bool standalone)
    {
        var folder=CaseFolder(name);var path=Path.Combine(folder,"original.pdf");Seed(path);var prior=Hash(path);
        var pages=new TrackedPages();ReportPreviewForm? wrapper=null;ReportPreviewControl viewer;
        if(standalone){wrapper=new ReportPreviewForm(new ComposedReport(pages),"Standalone lifecycle",pages,usesInstalledFonts:false);wrapper.Show(host);viewer=wrapper.Preview;}
        else viewer=Attach(pages,true);
        int events=0;var released=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        viewer.OwnedPageStoreReleased+=(_,_)=>{Interlocked.Increment(ref events);released.TrySetResult();};
        Task<bool>? work=null;
        try
        {
            Prompt(wrapper??host,$"Step {(standalone?5:dispose?4:3)} of 5 dialogs: paste the following TEST file into File name and confirm replacement. The harness will cancel an active worker automatically. If any printer dialog unexpectedly appears, click Cancel; never select a printer.\n"+path);
            CopyTestPath(path);pages.Arm();work=viewer.SavePdfAsync();
            if(work.IsCompleted) throw new InvalidOperationException("Dialog canceled or worker ended before active barrier; not exercised.");
            await pages.Entered.Task.WaitAsync(TimeSpan.FromSeconds(12));
            Require(pages.InRead&&pages.Disposals==0&&File.Exists(pages.StorePath),"Worker not active or early release");
            Require(Directory.GetFiles(folder,"*.tmp").Length==1,"Expected atomic sibling in test folder; check chosen destination");
            await RejectBusy(viewer.SavePdfAsync);await RejectBusy(viewer.PrintAsync); // rejected before dialogs; no job submitted
            try{viewer.ShowPage(1);throw new Exception("Navigation unexpectedly allowed during active WinForms output");}catch(InvalidOperationException ex) when(ex.Message.Contains("active PDF or print",StringComparison.Ordinal)){}
            if(dispose){if(wrapper is not null)wrapper.Close();else Remove(viewer);viewer.Dispose();Require(events==0&&pages.Disposals==0&&File.Exists(pages.StorePath),"Premature store release");}
            else {viewer.CancelCurrentOperation();Require(events==0&&pages.Disposals==0,"Cancel disposed live store");}
            Record("ACTIVE BARRIER CONFIRMED "+name+"; cancellation requested; store retained");
            pages.Unblock();await MustCancel(work);
            if(!dispose){Require(events==0&&pages.Disposals==0,"Cancellation released attached store");viewer.ShowPage(1);Remove(viewer);viewer.Dispose();}
            await released.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Require(events==1&&pages.Disposals==1&&!pages.InRead&&!File.Exists(pages.StorePath),"Exactly-once resource release failed");
            Require(Hash(path)==prior&&Directory.GetFiles(folder).Length==1,"Original PDF changed or temporary file leaked");
            Record("PASS "+name+": active worker, concurrent PDF/print refused, busy navigation contract, atomic rollback and exactly-once disposal");
        }
        finally
        {
            if(!viewer.IsDisposed){viewer.CancelCurrentOperation();if(wrapper is not null)wrapper.Close();else Remove(viewer);}
            pages.Unblock();
            if(work is not null)try{await work.WaitAsync(TimeSpan.FromSeconds(30));}catch(OperationCanceledException){}catch(Exception ex){Record("Cleanup worker: "+ex.Message);}
            wrapper?.Dispose();
        }
    }
}

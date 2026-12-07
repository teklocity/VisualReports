using System.Windows.Forms;
using VisualReports.Engine;
using VisualReports.Preview.WinForms;
using VisualReports.Printing.Windows;

internal static class Program
{
    [STAThread] static int Main()
    {
        var root=Environment.GetEnvironmentVariable("VR_PRINT_RESULTS");
        if(string.IsNullOrWhiteSpace(root)||!Directory.Exists(root))return 2;
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2); Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using var host=new Form { Text="Private WinForms print preflight — virtual printer ONLY", Width=1050, Height=780 };
        var suite=new Suite(host,root);
        host.Shown+=(_,_)=>host.BeginInvoke(new Action(async()=>{
            try{await suite.Run();suite.Record("RESULT WINFORMS 4/4 PASS — PRE-STARTDOC ONLY");suite.Exit=0;}
            catch(Exception ex){suite.Record("FAIL "+ex);}
            finally{host.Close();}
        }));
        host.FormClosing+=(_,e)=>{if(suite.Running)e.Cancel=true;};
        Application.Run(host);return suite.Exit;
    }
}
internal sealed class Suite(Form host,string root)
{
    public int Exit=1; public bool Running;
    readonly Panel panel=new(){Dock=DockStyle.Fill};
    static void Require(bool ok,string m){if(!ok)throw new InvalidOperationException(m);}
    public void Record(string text)=>File.AppendAllText(Path.Combine(root,"WinForms-Print.txt"),DateTimeOffset.Now.ToString("O")+" "+text+Environment.NewLine);
    void Prompt(Form owner,string m){Record("OPERATOR "+m);MessageBox.Show(owner,m,"Private print preflight",MessageBoxButtons.OK,MessageBoxIcon.Information);}
    ReportPreviewControl Attach(TrackedPages p,bool own){var v=new ReportPreviewControl(new ComposedReport(p),"VR7 synthetic preflight",own?p:null,usesInstalledFonts:false);panel.Controls.Add(v);return v;}
    void Remove(ReportPreviewControl v){panel.Controls.Remove(v);v.Dispose();}
    static async Task RejectBusy(Func<Task<bool>> call){try{await call();}catch(InvalidOperationException ex)when(ex.Message.Contains("already running",StringComparison.Ordinal)){return;}throw new InvalidOperationException("Concurrent output not refused");}
    public async Task Run(){Running=true;host.Controls.Add(panel);try{
        Require(InstalledPrinterCatalog.GetInstalledPrinters().Any(p=>p.Name=="Microsoft Print to PDF"),"Required virtual queue unavailable. STOP; no alternate queue.");
        using(var pages=new TrackedPages()) {var v=Attach(pages,false);try{Prompt(host,"1 of 4: CLICK CANCEL in the printer dialog. Do not select Print.");Require(!await v.PrintAsync()&&pages.WorkerReads==0,"Dialog cancellation did not prevent work");Record("PASS native print dialog cancel, no worker");}finally{Remove(v);}}
        await Active("cancel",false,false);await Active("dispose",true,false);await Active("standalone",true,true);
    }finally{Running=false;}}
    async Task Active(string name,bool dispose,bool standalone){
        var p=new TrackedPages();ReportPreviewForm? wrapper=null;ReportPreviewControl v;
        if(standalone){wrapper=new ReportPreviewForm(new ComposedReport(p),"VR7 synthetic preflight",p,usesInstalledFonts:false);wrapper.Show(host);v=wrapper.Preview;}else v=Attach(p,true);
        int events=0;var released=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        v.OwnedPageStoreReleased+=(_,_)=>{Interlocked.Increment(ref events);released.TrySetResult();};Task<bool>? work=null;
        try{
            Prompt(wrapper??host,$"{(standalone?4:dispose?3:2)} of 4: select EXACTLY Microsoft Print to PDF, All pages, ONE copy, then Print. Never select a physical printer. If unavailable click Cancel. If a file-save dialog unexpectedly appears, click Cancel. The harness cancels before spool submission.");
            p.Arm();work=v.PrintAsync();if(work.IsCompleted)throw new InvalidOperationException("Worker not started; check selection");
            await p.Entered.Task.WaitAsync(TimeSpan.FromSeconds(12));Require(p.InRead&&p.Disposals==0&&File.Exists(p.StorePath),"Worker/store barrier invalid");
            await RejectBusy(v.SavePdfAsync);await RejectBusy(v.PrintAsync);
            try{v.ShowPage(1);throw new Exception("Navigation allowed during busy output");}catch(InvalidOperationException ex)when(ex.Message.Contains("active PDF or print",StringComparison.Ordinal)){}
            if(dispose){if(wrapper is not null)wrapper.Close();else Remove(v);v.Dispose();}else v.CancelCurrentOperation();
            Require(events==0&&p.Disposals==0&&File.Exists(p.StorePath),"Store released before worker exits");Record("ACTIVE PREFLIGHT BARRIER "+name+"; cancel requested");
            p.Unblock();bool cancelled=false;try{await work.WaitAsync(TimeSpan.FromSeconds(30));}catch(OperationCanceledException){cancelled=true;}
            Require(cancelled&&p.WorkerReads==1,"Worker not cancelled at first preflight read");
            if(!dispose){Require(events==0&&p.Disposals==0,"Attached cancellation released store");v.ShowPage(1);Remove(v);v.Dispose();}
            await released.Task.WaitAsync(TimeSpan.FromSeconds(10));Require(events==1&&p.Disposals==1&&!p.InRead&&!File.Exists(p.StorePath),"Deferred exactly-once release failed");Record("PASS "+name+": preflight cancellation, busy guard, store release");
        }finally{if(!v.IsDisposed){v.CancelCurrentOperation();if(wrapper is not null)wrapper.Close();else Remove(v);}p.Unblock();if(work is not null)try{await work.WaitAsync(TimeSpan.FromSeconds(30));}catch(OperationCanceledException){}catch(Exception ex){Record("Cleanup: "+ex.Message);}wrapper?.Dispose();}
    }
}

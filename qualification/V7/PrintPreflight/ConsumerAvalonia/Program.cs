using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using VisualReports.Engine;
using VisualReports.Preview.Avalonia;
using VisualReports.Printing.Windows;

// Non-Windows run validates the platform guard only; no fake printer or spooler.
if(!OperatingSystem.IsWindows()){
    try{WindowsPrinterService.CreateForPrinter("Microsoft Print to PDF",PrintPagePlan.Create(8,false,1,8),"Guard");throw new Exception("Expected platform guard");}
    catch(PlatformNotSupportedException){Console.WriteLine("PASS non-Windows print service platform guard; native worker NOT exercised");return;}
}
AppBuilder.Configure(()=>new TestApp()).UsePlatformDetect().StartWithClassicDesktopLifetime(args,ShutdownMode.OnExplicitShutdown);
sealed class TestApp:Application{
    public override void Initialize()=>Styles.Add(new FluentTheme());
    public override void OnFrameworkInitializationCompleted(){if(ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d){var w=new Window{Width=1050,Height=780,Title="Private Avalonia print preflight — virtual printer ONLY"};d.MainWindow=w;w.Opened+=(_,_)=>Dispatcher.UIThread.Post(async()=>{int exit=1;try{await new Suite(w).Run();exit=0;}catch(Exception ex){Console.Error.WriteLine("FAIL "+ex);}finally{d.Shutdown(exit);}});}base.OnFrameworkInitializationCompleted();}
}
sealed class Suite(Window host){
    readonly string root=Environment.GetEnvironmentVariable("VR_PRINT_RESULTS")??throw new InvalidOperationException("Results folder missing");
    static void Require(bool ok,string m){if(!ok)throw new InvalidOperationException(m);}
    void Record(string text){Console.WriteLine(text);File.AppendAllText(Path.Combine(root,"Avalonia-Print.txt"),DateTimeOffset.Now.ToString("O")+" "+text+Environment.NewLine);}
    static Button ButtonFor(ReportPreviewControl v,string text)=>v.GetVisualDescendants().OfType<Button>().Single(b=>Equals(b.Content,text));
    static void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    static async Task Until(Func<bool> test,string msg,int seconds=30){var end=DateTime.UtcNow.AddSeconds(seconds);while(!test()){if(DateTime.UtcNow>end)throw new TimeoutException(msg);await Task.Delay(25);}}
    async Task Prompt(Window owner,string text){Record("OPERATOR "+text);var ok=new Button{Content="Continue"};var w=new Window{Title="Private print preflight",Width=600,Height=240,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=new StackPanel{Margin=new Thickness(20),Spacing=16,Children={new TextBlock{Text=text,TextWrapping=Avalonia.Media.TextWrapping.Wrap},ok}}};ok.Click+=(_,_)=>w.Close();await w.ShowDialog(owner);}
    ReportPreviewControl Attach(TrackedPages p,bool own){var v=new ReportPreviewControl(new ComposedReport(p),"VR7 synthetic preflight",own?p:null,usesInstalledFonts:false);host.Content=v;host.UpdateLayout();return v;}
    async Task Ready(ReportPreviewControl v){await Until(()=>v.GetVisualDescendants().OfType<ComboBox>().Any(b=>b.Items.OfType<InstalledPrinter>().Any(p=>p.Name=="Microsoft Print to PDF")),"Required virtual queue missing in UI");}
    public async Task Run(){Require(Directory.Exists(root),"Missing output folder");Require(InstalledPrinterCatalog.GetInstalledPrinters().Any(p=>p.Name=="Microsoft Print to PDF"),"Required virtual queue unavailable. STOP; no alternate queue.");
        using(var p=new TrackedPages()){var v=Attach(p,false);try{await Ready(v);await Prompt(host,"1 of 4: CLICK CANCEL in Print Setup. Do not click Print.");Click(ButtonFor(v,"Print…"));await Until(()=>v.Status.Contains("cancelled before submission",StringComparison.OrdinalIgnoreCase),"Dialog cancellation not confirmed",120);Require(p.WorkerReads==0,"Canceled dialog started worker");Record("PASS Print Setup cancellation, no worker");}finally{v.Dispose();host.Content=null;}}
        await Active("cancel",false,false);await Active("dispose",true,false);await Active("standalone",true,true);Record("RESULT AVALONIA 4/4 PASS — PRE-STARTDOC ONLY");}
    async Task Active(string name,bool dispose,bool standalone){var p=new TrackedPages();ReportPreviewWindow? wrapper=null;ReportPreviewControl v;
        if(standalone){wrapper=new ReportPreviewWindow(new ComposedReport(p),"VR7 synthetic preflight",p,usesInstalledFonts:false);wrapper.Show(host);wrapper.UpdateLayout();v=(ReportPreviewControl)wrapper.Content!;}else v=Attach(p,true);
        int events=0;bool eventUi=false;v.OwnedPageStoreReleased+=(_,_)=>{events++;eventUi=Dispatcher.UIThread.CheckAccess();};
        var print=ButtonFor(v,"Print…");var save=ButtonFor(v,"Save PDF…");
        try{await Ready(v);await Prompt(wrapper??host,$"{(standalone?4:dispose?3:2)} of 4: select EXACTLY Microsoft Print to PDF, All pages, ONE copy, then Print. Never select a physical printer. If unavailable click Cancel. If a file-save dialog unexpectedly appears, click Cancel. The harness cancels before spool submission.");p.Arm();Click(print);
            await p.Entered.Task.WaitAsync(TimeSpan.FromSeconds(120));Require(p.InRead&&p.Disposals==0&&File.Exists(p.StorePath),"Worker/store barrier invalid");Require(!print.IsEnabled&&!save.IsEnabled,"Busy output controls enabled");v.ShowPage(2);Require(v.DisplayedPageNumber==3,"Busy navigation failed");
            if(dispose){if(wrapper is not null)wrapper.Close();else{host.Content=null;v.Dispose();}v.Dispose();}else v.CancelCurrentOperation();
            Require(events==0&&p.Disposals==0&&File.Exists(p.StorePath),"Early store release");Record("ACTIVE PREFLIGHT BARRIER "+name+"; cancel requested");p.Unblock();
            if(!dispose){await Until(()=>print.IsEnabled&&v.Status.Contains("cancelled",StringComparison.OrdinalIgnoreCase),"Cancel not reported: "+v.Status);Require(p.Disposals==0&&events==0,"Attached cancellation released store");v.Dispose();host.Content=null;}
            await Until(()=>events==1,"Deferred release missing");Require(eventUi&&p.Disposals==1&&!p.InRead&&!File.Exists(p.StorePath)&&p.WorkerReads==1,"Deferred release or preflight read count failed");Record("PASS "+name+": preflight cancellation, busy guard, store release");
        }finally{v.CancelCurrentOperation();if(wrapper is not null)wrapper.Close();else host.Content=null;v.Dispose();p.Unblock();}
    }
}

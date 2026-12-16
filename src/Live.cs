using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Path=System.IO.Path;
using Run=KModeMonitor.Snapshot;
using System.Web.Script.Serialization;
namespace Coast {
 public partial class Hub {


  int liveTab;
  List<Action<Run>> meters=new List<Action<Run>>();
  KModeMonitor.Sensors desktop;
  const string requestFile="benchmark.request";
  static Run ReadRun(string name){
   try{
    using(var stream=new FileStream(assets+name+".json",FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
     if(stream.Length>65536)return null;
     using(var reader=new StreamReader(stream))return new JavaScriptSerializer().Deserialize<Run>(reader.ReadToEnd());
    }
   }catch{return null;}
  }
  static bool Fresh(Run r){
   DateTime date;
   if(r==null||!r.active||!DateTime.TryParse(r.utc,null,System.Globalization.DateTimeStyles.RoundtripKind,out date))return false;
   double age=(DateTime.UtcNow-date.ToUniversalTime()).TotalSeconds;return age>=-2&&age<15;
  }
  internal static bool ActiveRun(){return Fresh(ReadRun("live"));}
  void EndMeters(){if(desktop!=null){desktop.Dispose();desktop=null;}}
  void RefreshMeters(){
   if(page!=10||meters.Count==0||WindowState==WindowState.Minimized)return;
   var run=ReadRun("live");
   if(!Fresh(run)){
    if(liveTab==0||liveTab==2){
     if(desktop==null)desktop=new KModeMonitor.Sensors(0);
     run=desktop.Read();run.Evaluate();
     if(run.issue=="No frame sample"){run.issue="Ready for a game";run.tip="Play a supported session to see real frame times and missed frames here.";}
    }else run=new Run();
   }else EndMeters();
   foreach(var update in meters)update(run);
  }
  static string Num(double v,string unit="",string fmt="0.0"){return v<0?"—":v.ToString(fmt)+unit;}
  static string GB(double v){return Num(v/1024," GB");}
  static string Ratio(double v,double t){return v<0||t<=0?"—":(v/1024).ToString("0.0")+" / "+(t/1024).ToString("0.0")+" GB";}
  static string TimeLabel(Run r){
   DateTime time;return r!=null&&DateTime.TryParse(r.utc,out time)?time.ToLocalTime().ToString("dd MMM  HH:mm"):"";
  }
  static string Runner(Run r){
   return r.runner=="vodka"?"VODKA":r.runner=="larp"?"LarpCity":"Project Americas";
  }
  void Gauge(int x,int y,int w,string label,Func<Run,string> text,Func<Run,double> level,string color){
   Box(x,y,w,100,panel,2,edge);Cap(label,x+17,y+13);
   var val=Label("—",x+17,y+32,21,fg,true,w-28);
   int count=(w-32)/9;var bars=new Border[count];
   for(int n=0;n<count;n++)bars[n]=Box(x+17+n*9,y+74,6,10,edge);
   var good=B(color);var empty=B(edge);
   meters.Add(r=>{val.Text=text(r);double f=level(r);for(int n=0;n<count;n++)bars[n].Background=n<Math.Round(f*count)?good:empty;});
  }
  void LivePage(){
   Start("LIVE","Monitor this PC, time a drive or investigate a problem after playing.");
   var status=Label("",654,90,14,mint,true,374);status.TextAlignment=TextAlignment.Right;
   meters.Add(r=>status.Text=r.active?Runner(r)+"    /    "+r.screen+"    /    "+TimeSpan.FromSeconds(r.seconds).ToString(@"hh\:mm\:ss"):"Desktop    /    "+(Sync.Watching()?"Watching for gameplay":"Watcher offline"));
   Tabs(230,160,803,new[]{"Overview","Benchmark","Memory","Recovery"},liveTab,i=>{liveTab=i;Draw();});
   if(liveTab==0)Overview();else if(liveTab==1)BenchPage();else if(liveTab==2)MemoryPage();else RecoveryPage();
   RefreshMeters();
  }
  void Overview(){
   Gauge(230,218,257,"Real FPS",r=>Num(r.fps),r=>r.fps/30,mint);
   Gauge(500,218,257,"CPU LOAD",r=>Num(r.cpu,"%","0"),r=>r.cpu/100,gold);
   Gauge(770,218,258,"GPU LOAD",r=>Num(r.gpu,"%","0"),r=>r.gpu/100,pink);
   Gauge(230,330,257,"RAM FREE",r=>Ratio(r.ramFree,r.ramTotal),r=>r.ramTotal>0?r.ramFree/r.ramTotal:0,mint);
   Gauge(500,330,257,"VRAM USED",r=>Ratio(r.vram,r.vramTotal),r=>r.vramTotal>0?r.vram/r.vramTotal:0,gold);
   Gauge(770,330,258,"GPU TEMP",r=>Num(r.temp," °C","0"),r=>r.temp/100,pink);
   var timing=Label("",230,446,14,muted,true,798);
   var plot=new Border[36];
   for(int i=0;i<36;i++)plot[i]=Box(231+i*10,480,7,0,edge);
   var target=Box(230,450,360,1,edge);var scale=Label("30",596,441,12,muted,true);
   var chartText=Label("",640,438,14,muted,true,386);
   var chartText2=Label("",640,461,14,muted,false,386);
   var title=Label("",230,495,18,mint,true,798);
   var msg=Wrap("",230,529,790);
   meters.Add(r=>{
    bool chart=r.active&&r.history!=null&&r.history.Length>0;
    target.Visibility=scale.Visibility=chart?Visibility.Visible:Visibility.Hidden;
    for(int i=0;i<36;i++){
     int n=chart?r.history.Length-36+i:-1;
     double v=n<0?0:Math.Max(0,Math.Min(45,r.history[n]));
     var column=plot[i];column.Height=Math.Round(v);Canvas.SetTop(column,480-column.Height);
     column.Background=B(v<25?pink:v<29.5?gold:mint);
    }
    chartText.Text=chart?"p95  "+Num(r.p95," ms")+"      /      Longest  "+Num(r.maxMs," ms"):"";
    chartText2.Text=chart?r.slow+" of "+r.samples+" samples below 25 FPS":"";
    timing.Text=chart?"":r.active?"95th percentile   "+Num(r.p95," ms")+"      /      Longest frame   "+Num(r.maxMs," ms")+"      /      Samples below 25 FPS   "+r.slow+" of "+r.samples:
     "Real FPS excludes generated frames. A dash means the reading is unavailable.";
    title.Text=r.error!=""?r.error:r.issue;title.Foreground=B(r.error!=""||r.thermal?pink:mint);msg.Text=r.error!=""?r.fix:r.tip;
   });
   Btn("Review memory",230,596,235,43,()=>{liveTab=2;Draw();},dim,mint);
   Btn("Latest session",478,596,220,43,()=>Go(4));
   Btn("Diagnostics & recovery",710,596,318,43,()=>{liveTab=3;Draw();});
  }
  static Run PreviousBench(Run last){
   if(last==null)return null;
   try{
    foreach(var file in Directory.GetFiles(assets+"Benchmarks","*.json").OrderByDescending(p=>p).Take(50)){
     var r=ReadRun(@"Benchmarks\"+Path.GetFileNameWithoutExtension(file));
     if(r!=null&&r.complete&&r.utc!=last.utc&&r.screen==last.screen&&r.runner==last.runner&&r.samples>0)return r;
    }
   }catch{}return null;
  }
  void BenchPage(){
   Box(230,220,798,140,panel,2,edge);
   Pixel("60 SECOND DRIVE",251,242,2,gold);
   var state=Label("",251,275,16,fg,true,500);
   var bar=Box(251,322,753,9,edge);
   var fill=Box(251,322,0,9,mint);
   var queue=Btn("",760,250,245,49,()=>{
    if(File.Exists(assets+requestFile))File.Delete(assets+requestFile);
    else {Sync.EnsureWatcher();File.WriteAllText(assets+requestFile,DateTime.UtcNow.ToString("o"));}
    RefreshMeters();
   },mint,ink);
   Cap("LAST TEST",230,387);
   var title=Label("",230,413,18,fg,true,798);
   var result=Label("",230,452,15,muted,true,798);
   var change=Wrap("",230,487,792,15,mint);
   string shown=null;
   meters.Add(r=>{
    bool waiting=File.Exists(assets+requestFile);
    queue.Content=waiting?"Cancel queued test":r.bench>=0?"Recording…":r.active?"Start test":"Test next drive";
    queue.IsEnabled=r.bench<0;
    state.Text=r.bench==60?"Waiting for gameplay or the first sample":r.bench>=0?r.bench+" seconds remaining":waiting?"Queued for the next supported session":"Compare the same route at the same resolution";
    fill.Width=r.bench>=0?(60-Math.Min(60,r.bench))*bar.Width/60:0;
    var last=ReadRun("benchmark");string key=last==null?"none":last.utc;
    if(key==shown)return;shown=key;
    if(last==null){title.Text="No timed drive yet";result.Text="Start a test, then drive for one minute without pausing.";return;}
    title.Text=Runner(last)+"   /   "+last.screen+"   /   "+TimeLabel(last)+(last.complete?"":"   /   Incomplete");
    result.Text=Num(last.fps," real FPS")+"    •    "+Num(last.p95," ms typical p95")+"    •    "+Num(last.gpu,"% GPU")+"    •    "+GB(last.ramFree)+" RAM low";
    var old=PreviousBench(last);
    change.Text=!last.complete?"Finish the full minute to compare.":last.samples==0?"No supported frame data. Hardware readings are still saved.":old==null?"Run another drive for a comparison.":"Since "+TimeLabel(old)+"     "+(last.fps-old.fps).ToString("+0.0;-0.0;0.0")+" real FPS    /    "+last.hitches+" samples with long frames, previously "+old.hitches;
   });
   Rule(230,543,798);Wrap("VODKA and LarpCity need usable timing logs. The timer can wait up to two minutes for gameplay. Other runners record hardware readings where available.",230,569,543);
   Btn("Test history",806,565,222,43,()=>{Directory.CreateDirectory(assets+"Benchmarks");ShowFolder(assets+"Benchmarks");});
  }
  string SavedSelection(){
   if(!File.Exists(Sync.Conf))return "";
   var o=Sync.Load();return String.Join(", ",appKeys.Where(k=>o.Selected.ContainsKey(k)&&o.Selected[k]));
  }
  Process cleanupProcess;
  double beforeRam=-1,beforeVideo=-1;
  Run lastMemory;
  DateTime memoryLimit;
  void MemoryTask(string task){
   if(cleanupProcess!=null&&!cleanupProcess.HasExited){Note("Please wait for the current cleanup");return;}
   if(task!="Restore"){
    string targets=SavedSelection();
    if(targets==""){Warn("Select apps on the K Mode page and save your choices first.");return;}
    if(!Ask("Save your work first. Closing apps can interrupt calls or downloads.\n\n"+(task=="Vram"?"Request a normal close for visible apps using dedicated GPU memory in this saved list?":"Request a normal close for visible apps in this saved list?")+"\n\n"+targets+"\n\nRestore can reopen apps. Unsaved documents and tabs depend on each app."))return;
   }
   beforeRam=task!="Restore"&&lastMemory!=null?lastMemory.ramFree:-1;
   beforeVideo=task!="Restore"&&lastMemory!=null?lastMemory.vram:-1;
   memoryLimit=DateTime.Now.AddSeconds(45);
   if(cleanupProcess!=null)cleanupProcess.Dispose();
   File.WriteAllText(assets+"cleanup-status.txt","Checking saved apps…");
   cleanupProcess=Process.Start(new ProcessStartInfo(Sync.Shell,"-NoProfile -NonInteractive -WindowStyle Hidden -File \""+Sync.Root+"Cleanup.ps1\" -Task "+task){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=Sync.Root});
   Note(task=="Restore"?"Restoring apps":"Reviewing open apps");
  }
  void MemoryPage(){
   Gauge(230,218,393,"RAM FREE",r=>Ratio(r.ramFree,r.ramTotal),r=>r.ramTotal>0?r.ramFree/r.ramTotal:0,mint);
   Gauge(635,218,393,"VRAM USED",r=>Ratio(r.vram,r.vramTotal),r=>r.vramTotal>0?r.vram/r.vramTotal:0,gold);
   Cap("SAVED APP LIST",230,345);
   Btn("Change apps",833,334,195,36,()=>Go(3));
   var list=SavedSelection();
   Wrap(list==""?"Save your K Mode app list to enable cleanup.":list,230,377,791,15,fg);
   var a=Btn("Free RAM",230,428,250,45,()=>MemoryTask("Ram"),dim,mint);
   var v=Btn("Free VRAM",493,428,250,45,()=>MemoryTask("Vram"),dim,gold);
   var restore=Btn("Reopen apps",756,428,272,45,Restore);
   Wrap("Free RAM asks selected apps to close normally. Free VRAM limits the request to apps using dedicated GPU memory. Windows manages the actual release. Audio, controllers and game memory stay untouched.",230,491,790);
   Rule(230,564,798);
   var msg=Wrap("",230,585,796,14,mint);
   meters.Add(r=>{
    lastMemory=r;
    bool busy=cleanupProcess!=null&&!cleanupProcess.HasExited;
    a.IsEnabled=v.IsEnabled=!busy&&list!="";
    restore.IsEnabled=!busy&&(File.Exists(assets+"cleanup.json")||File.Exists(Sync.Root+"restore.json"));
    string info="Save your work before cleanup. Apps can ask you to confirm.";
    try{if(File.Exists(assets+"cleanup-status.txt"))info=File.ReadAllText(assets+"cleanup-status.txt");}catch{}
    if(!busy&&cleanupProcess!=null&&info.StartsWith("Checking saved"))info="The cleanup script did not finish. Check Windows PowerShell permissions.";
    if(!busy&&DateTime.Now<memoryLimit&&beforeRam>=0&&r.ramFree>=0){
     info+="\nChange since request    "+(r.ramFree-beforeRam).ToString("+0;-0;0")+" MiB free RAM";
     if(beforeVideo>=0&&r.vram>=0)info+="    /    "+(beforeVideo-r.vram).ToString("+0;-0;0")+" MiB free VRAM";
    }
    msg.Text=info;msg.MaxHeight=64;
   });
  }
  static Run DiagnosticRun(){var now=ReadRun("live");return Fresh(now)?now:ReadRun("last-run");}
  void Recover(){
   if(Sync.InGame())throw new IOException("Finish the current session first.");
   if(!File.Exists(assets+"last-good.json")){Warn("Play for two minutes with at least twelve valid frame samples and exit normally to save a recovery profile.");return;}
   var o=new JavaScriptSerializer().Deserialize<Options>(File.ReadAllText(assets+"last-good.json"));o.Check();
   if(!Ask("Load graphics from the last clean session for both screens? Your current app list and Wi-Fi choices stay in place. Review before saving."))return;
   opt.Laptop=o.Laptop;opt.Monitor=o.Monitor;var r=ReadRun("last-run");if(r!=null)opt.Observed=r.utc;
   pictureTab=0;page=1;dirty=true;Note("Recovery ready   /   Review before saving");
  }
  static string Report(Run r){
   if(r==null)throw new IOException("No recorded game session yet.");
   string resolution=Regex.IsMatch(r.screen??"",@"^\d{3,5}x\d{3,5}$")?r.screen:"Unknown";
   string error=Regex.IsMatch(r.error??"",@"^[A-Za-z ]{1,36}$")?r.error:"None recorded";
   string issue=Regex.IsMatch(r.issue??"",@"^[A-Za-z ]{1,40}$")?r.issue:"No diagnosis";
   return String.Join(Environment.NewLine,new[]{
    "GTA K Mode 3.1   /   GTA 6   /   "+Runner(r)+"   /   "+resolution,
    r.seconds+" seconds   /   "+(r.active?"Playing":r.crash?"Unexpected exit":"Ended"),
    Num(r.fps," real FPS")+"   /   "+Num(r.p95," ms p95")+"   /   "+Num(r.maxMs," ms longest frame"),
    r.samples+" samples   /   "+r.slow+" below 25 FPS   /   "+r.hitches+" with a 100 ms frame",
    Num(r.cpu,"% CPU")+"   /   "+Num(r.gpu,"% GPU")+"   /   "+Num(r.temp," C GPU"),
    GB(r.ramFree)+" RAM free   /   "+Ratio(r.vram,r.vramTotal)+" VRAM used",
    issue,"Error   /   "+error,"Dashes mean unavailable. Real FPS excludes generated frames."
   });
  }
  void ExportRun(){
   string report=Report(DiagnosticRun());
   if(!Ask(report+"\n\nSave this report locally? Nothing is sent."))return;
   string folder=assets+"Diagnostics";Directory.CreateDirectory(folder);
   File.WriteAllText(Path.Combine(folder,"GTA-6-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt"),report);
   ShowFolder(folder);
  }
  void RecoveryPage(){
   var headline=Label("",230,231,18,fg,true,796);
   var note=Wrap("",230,274,786);
   Box(230,337,798,106,panel,2,edge);Glyph(14,250,359,2,gold);
   var err=Label("",288,350,16,gold,true,715);
   var fix=Wrap("",288,380,715);
   var rec=Btn("Load good graphics",230,466,253,43,Recover,dim,mint);
   Btn("Try a lighter city",496,466,248,43,TryLighter);
   var report=Btn("Save shareable report",757,466,271,43,ExportRun,dim,fg);
   Wrap("Recovery uses a clean exit after at least two minutes and twelve timing samples. You can review the graphics before saving. Reports include readings and error categories. Raw logs and personal paths stay private.",230,546,796);
   meters.Add(r=>{
    var run=r.active?r:ReadRun("last-run");
    report.IsEnabled=run!=null;rec.IsEnabled=!r.active&&File.Exists(assets+"last-good.json");
    headline.Text=run==null?"No recorded drive yet":(r.active?"Playing":TimeLabel(run))+"   /   "+Runner(run)+"   /   "+run.issue;
    note.Text=run==null?"This page checks the latest session for performance problems and errors.":run.tip;
    err.Text=run==null?"Waiting for a session":run.error==""?"No recognized game error":run.error;
    fix.Text=run!=null&&run.fix!=""?run.fix:"Shader, memory, storage and graphics errors will appear here when the runner logs them.";
   });
  }
 }
}

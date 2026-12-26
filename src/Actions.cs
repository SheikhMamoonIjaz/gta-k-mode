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
namespace Coast {
 public partial class Hub {

  static Options LoadOptions(){
   var o=Sync.Load();if(o.Automatic)o.Screen=Sync.Detect(o);return o;
  }
  public Hub(bool preview){
   demo=preview;opt=LoadOptions();installSaved=opt.AutoInstall;if(opt.PreferVodka)opt.Launcher=0;stamp=Sync.Fingerprint();
   if(!demo){appVersions=InstalledList();if(ActiveRun())page=10;else Adaptive();}
   simple=ButtonStyle(2);
   Title="GTA K Mode";Icon=new BitmapImage(new Uri(assets+"K.png"));
   WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.CanMinimize;Background=B(bg);UseLayoutRounding=true;
   WindowStartupLocation=WindowStartupLocation.CenterScreen;FontFamily=new FontFamily("Segoe UI");
   double scale=demo?1:Math.Min(1,Math.Min((SystemParameters.WorkArea.Width-18)/1056,(SystemParameters.WorkArea.Height-14)/752));
   Width=1056*scale;Height=752*scale;
   ui=new Canvas{Width=1056,Height=752,Background=B(bg),ClipToBounds=true};
   Content=new Viewbox{Child=ui,Stretch=Stretch.Uniform};
   RenderOptions.SetClearTypeHint(ui,ClearTypeHint.Enabled);
   ui.PreviewMouseLeftButtonDown+=(s,e)=>{if(e.GetPosition(ui).Y<55&&e.GetPosition(ui).X<logicalWidth-203&&e.ButtonState==MouseButtonState.Pressed&&!demo){if(e.ClickCount==2){ResizeHub(!full);e.Handled=true;}else if(!full)DragMove();}};
   Draw();if(demo)return;
   SourceInitialized+=(s,e)=>{if(opt.FullScreen)ResizeHub(true);};
   Loaded+=(s,e)=>{if(full)ResizeHub(true,true);StartArcade();if(page==0)ShowIntro();CheckOfficial(false);};
   Activated+=(s,e)=>{if(!dialog&&IsLoaded){RefreshAppVersions();if(page==10)RefreshMeters();}};
   StateChanged+=(s,e)=>{if(full&&!positioning&&WindowState==WindowState.Normal)Dispatcher.BeginInvoke(new Action(()=>ResizeHub(true,true)));};
   PreviewKeyDown+=(s,e)=>{
    if(SkipSplashKey(e)||e.IsRepeat)return;
    var key=e.Key==Key.System?e.SystemKey:e.Key;
    try{
     if(popup){if(key==Key.Escape){Later();e.Handled=true;}else if(Keyboard.Modifiers==ModifierKeys.Control||key==Key.F1||Keyboard.Modifiers==ModifierKeys.Alt&&key!=Key.F4)e.Handled=true;return;}
     if(key==Key.F11)ResizeHub(!full);
     else if(key==Key.Escape&&full)ResizeHub(false);
     else if(key==Key.F1)Go(6);
     else if(Keyboard.Modifiers==ModifierKeys.Alt&&key>=Key.D1&&key<=Key.D9){if(key==Key.D6)ViewUpdates();else Go(navOrder[key-Key.D1]);}
     else if(Keyboard.Modifiers==ModifierKeys.Control){
      if(key==Key.S)Apply(false);else if(key==Key.Enter)Apply(true);else if(key==Key.R)Restore();else return;
     }else return;
     e.Handled=true;
    }catch(Exception ex){Warn(ex.Message);}
   };
   Deactivated+=(s,e)=>{if(checkingPlay)editSerial++;};
   Closing+=(s,e)=>{if(Integrations.Installing){e.Cancel=true;Note("Finishing launcher update…");return;}if(dirty&&!Ask("Leave without saving the changes in this window?"))e.Cancel=true;};
   var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
   int step=0;bool wasPlaying=ActiveRun();
   Action refresh=()=>{if(IsLoaded&&WindowState!=WindowState.Minimized&&!positioning&&!dialog)try{
    if(page==10)RefreshMeters();if(page==8)UpdateProgress();
    if(++step%2==0){
     Rescan(false);var now=ActiveRun();
     if(now!=wasPlaying){wasPlaying=now;if(!now&&!dirty)Adaptive();Draw();}
     if(step%3==0&&!now)RefreshAppVersions();
    }else Tick();
   }catch{Tick();}else if(WindowState==WindowState.Minimized)EndMeters();};
   timer.Tick+=(s,e)=>{UpdateClock();refresh();};
   EventHandler signal=(s,e)=>{if(!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(refresh);};
   Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=signal;
   Closed+=(s,e)=>{timer.Stop();ClearNotification();EndMeters();Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=signal;};timer.Start();
  }
  void Draw(){
   int focus=-1;
   var old=Keyboard.FocusedElement as Button;
   if(old!=null&&Keyboard.IsKeyDown(Key.Space)&&ui.Children.Contains(old))focus=ui.Children.IndexOf(old);
   ResetArcade();meters.Clear();if(page!=10||liveTab==1||liveTab==3)EndMeters();ui.Children.Clear();DrawTop();int first=ui.Children.Count;
   switch(page){case 0:Home();break;case 1:Picture();break;case 2:Launchers();break;case 3:BackgroundPage();break;case 4:Sessions();break;case 5:Tools();break;case 6:Guide();break;case 7:AutoPage();break;case 8:VPage();break;case 9:ControllerPage();break;case 10:LivePage();break;}
   int shift=Wide?(logicalWidth-1337)/2:(logicalWidth-1056)/2;
   if(shift!=0)for(int n=first;n<ui.Children.Count;n++){var child=ui.Children[n];Canvas.SetLeft(child,Canvas.GetLeft(child)+shift);}
   if(Wide)Dashboard();
   Bottom();DrawNotice();if(popup)return;
   if(!demo&&focus>=0&&focus<ui.Children.Count&&ui.Children[focus] is Button&&((Button)ui.Children[focus]).IsEnabled)((Button)ui.Children[focus]).Focus();
  }
  void ReadNative(){
   if(!Ask("Read the saved choices from "+names[opt.Launcher]+"? Matching choices in this editor will be replaced. Other settings stay as they are."))return;
   var copy=Sync.Clone(opt);
   Sync.ReadProfile(copy,opt.Launcher);copy.Check();if(opt.Launcher!=1)copy.Current.Preset="Custom";
   if(opt.Launcher!=1){
    var other=copy.Screen==0?copy.Monitor:copy.Laptop;
    var original=copy.Screen==0?opt.Laptop:opt.Monitor;
    var a=opt.Launcher==0?copy.Current.VDetail:copy.Current.Detail;
    var b=opt.Launcher==0?other.VDetail:other.Detail;
    var c=opt.Launcher==0?original.VDetail:original.Detail;
    foreach(string key in a.Keys)if(!b.ContainsKey(key))b[key]=c.ContainsKey(key)?c[key]:"default";
   }opt=copy;stamp=Sync.Fingerprint();
   Changed();Note("Read "+names[opt.Launcher]+"   /   Review before saving");
  }
  void ShowFolder(string path){
   if(!Directory.Exists(path))throw new IOException("This folder was not found.");
   Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
  }
  void Restore(){
   if(!Sync.InGame()&&File.Exists(assets+"cleanup.json")){MemoryTask("Restore");return;}
   Sync.Helper("--memory Restore").Dispose();Note("Restore requested   /   Your game stays open");
  }
  void Undo(){
   if(!Ask("Undo the last save? This also replaces any unsaved edits in this window."))return;
   Sync.Undo();opt=LoadOptions();installSaved=opt.AutoInstall;stamp=Sync.Fingerprint();dirty=false;sub=0;
   Note("Restored the previous save");
  }
  int Target(){return opt.AllSync?-1:opt.Launcher;}
  string Summary(List<Sync.Change> changes){
   var p=opt.Current;
   string lead=small[opt.Screen]+"   /   "+opt.Size.Replace("x"," × ")+"   /   "+p.Cap+" real FPS limit"+(opt.Launcher==0&&p.Neural?(p.NeuralPair?" + DLSS 5 & 2× FG":" + DLSS 5"):p.Factor(opt.Launcher)>0?" + "+p.FrameText(opt.Launcher)+" generation":"");
   string files=changes.Count==0?"Everything is up to date.":"Files to update\n"+String.Join("\n",changes.Select(c=>"  •   "+Sync.Desc[c.Id]));
   return lead+"\n\n"+files+"\n\n"+(opt.Focus?("K Mode   /   "+(opt.Offline?"Disconnect Wi-Fi":"Stay online")+"\n"+(opt.Selected.Any(e=>e.Value)?"Close normally after "+opt.Delay+" seconds\n"+String.Join(", ",appKeys.Where(k=>opt.Selected[k])):"Keep apps open")):"Normal   /   Stay online and keep apps open")+"\n\nProject Americas uses its runner’s own picture settings.";
  }
  void Preview(){Warn(Summary(Sync.Plan(opt,Target())));}
  void Apply(bool launch){if(launch)StartWhenReady();else Save(Target(),false);}
  void Save(int target,bool launch){
   if(demo)throw new InvalidOperationException("Preview mode");
   if(Integrations.Installing||launch&&Sync.Armed())throw new IOException("Please wait for the current session or update.");
   if(launch){
    if(Sync.InGame())throw new IOException("A game or a restore is already active.");
    if(Integrations.Read(opt.Launcher).RequiresUpdate){ShowRequired(opt.Launcher);return;}
    if(!Sync.Ready(opt.Launcher)){updateTab=opt.Launcher;Go(8);throw new IOException("Choose the launcher folder and open its settings once before playing.");}
    if(opt.Launcher==0)Official.CheckGame();
    if(opt.Launcher==1&&Sync.Running(Sync.Targets[opt.Launcher]))throw new IOException("The selected launcher is already open. Close it to apply new settings.");
   }
   displays=Output.Scan();if(opt.Automatic)opt.Screen=DisplayChoice;
   var list=Sync.Plan(opt,target);
   if(list.Count>0&&(stamp!=Sync.Fingerprint()||Sync.HasNewerEdits(list))&&!Ask("Settings changed outside GTA K Mode. Continue and replace matching settings with the choices here?\n\nChoose No to use Read settings first."))return;
   if(opt.Confirm&&(list.Count>0||(launch&&opt.Launcher!=0))&&!Ask(Summary(list)+"\n\n"+(launch?(opt.Launcher==0?"Save changes and start GTA 6?":"Save and open "+names[opt.Launcher]+"?"):"Save these changes?")))return;
   if(opt.Automatic&&Sync.Detect(opt)!=opt.Screen){Rescan(true);Warn("The connected display changed. Review the new profile and try again.");return;}
   if(launch&&Integrations.Read(opt.Launcher).RequiresUpdate){ShowRequired(opt.Launcher);return;}
   Sync.Commit(list);installSaved=opt.AutoInstall;dirty=false;stamp=Sync.Fingerprint();
   Note(target==3?"Saved in GTA K Mode":list.Count==0?"Already up to date":target==-1?"Saved   /   "+Enumerable.Range(0,3).Count(Sync.Ready)+" launchers synced":"Saved   /   "+names[target]+" synced");
   if(!launch&&opt.AutoInstall)CheckOfficial(false);
   if(launch){
    ClearNotification();BackupBeforePlay();Sync.Launch(opt);if(opt.KeepLive){WindowState=WindowState.Minimized;page=10;liveTab=0;Draw();}else Close();
   }
  }
  void Capture(string filename){
   ui.Width=logicalWidth;Draw();if(filename=="Intro")CaptureSplash();ui.Measure(new Size(logicalWidth,752));ui.Arrange(new Rect(0,0,logicalWidth,752));ui.UpdateLayout();
   var rt=new RenderTargetBitmap(logicalWidth,752,96,96,PixelFormats.Pbgra32);rt.Render(ui);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(rt));
   using(var stream=File.Create(Path.Combine(assets,filename+".png")))png.Save(stream);
  }
  void CaptureAll(){
   page=0;Capture("Windowed");noticeText="VODKA 0.7.7    /    Project Americas 3.4.7";Capture("UpdateNotice");ClearNotification();full=true;logicalWidth=1337;for(page=0;page<nav.Length;page++)Capture(nav[page]);
   page=8;updateTab=1;opt.Launcher=1;Capture("UpdateFirst");
   page=2;opt.Launcher=0;sub=3;Capture("VodkaExtras");sub=1;Capture("Style");sub=2;Capture("PadSettings");
   sub=0;opt.Launcher=1;Capture("Americas");var oldRunner=opt.Runner;opt.Runner="vodka";Capture("AmericasRunner");opt.Runner=oldRunner;opt.Launcher=2;Capture("LarpCity");sub=1;Capture("Extra");search="shadow";detailPage=0;Capture("Search");search="";
   page=0;opt.Screen=1;opt.Automatic=false;opt.Night=true;opt.Focus=false;Capture("Night");Capture("Intro");page=1;pictureTab=1;Capture("Tune");page=10;for(liveTab=1;liveTab<4;liveTab++)Capture(new[]{"Live","Benchmark","Memory","Recovery"}[liveTab]);
  }
  [STAThread] public static int Main(string[] args){
   bool qa=args.Length>0&&args[0]!="--desk"&&args[0]!="--desk-memory";
   try{
    SetProcessDPIAware();Directory.CreateDirectory(assets);Integrations.Init();if(qa)Directory.CreateDirectory(assets+"QA");
    if(args.Length==1&&(args[0]=="--desk"||args[0]=="--desk-memory"||args[0]=="--desk-preview"||args[0]=="--desk-gallery"||args[0]=="--desk-test"))return GameDesk.Run(args[0]);
    if(args.Length==1&&(args[0]=="--prepare-shaders"||args[0]=="--inspect-shaders")){
     bool prepare=args[0]=="--prepare-shaders";
     var result=(prepare?DeskShaders.PrepareAsync():DeskShaders.ReadAsync()).GetAwaiter().GetResult();
     File.WriteAllLines(assets+@"QA\Shaders.txt",new[]{result.Headline,result.Detail,result.Cache,result.LastRun,result.BlockReason});
     if(prepare&&result.Success)Sync.Put(assets+"shader-prepared.txt",Sync.Bytes(DateTime.UtcNow.ToString("o"),false));
     return prepare&&!result.Success?4:0;
    }
    if(args.Length==1&&args[0]=="--offline-test")return GameDesk.OfflineDrive();
    if(args.Length==1&&args[0]=="--desk-audit"){
     string report=DeskPlan.Load(DeskPlan.Settings).Review(Output.Scan());
     File.WriteAllText(assets+@"QA\DisplayCheck.txt",report);
     return 0;
    }
    if(args.Length==1&&args[0]=="--apply-desk-graphics"){
     var profile=DeskPlan.Load(DeskPlan.Settings);
     if(!profile.KeepDlss||Sync.Armed()||Sync.InGame()||Integrations.Installing)return 3;
     profile.ApplyPicture(profile.Pick(Output.Scan()));return 0;
    }
    if(args.Length==1&&args[0]=="--verify"){Output.Verify();VerifyPad();Machine.Test();Official.Verify();Sync.Test();return 0;}
    if(args.Length==1&&args[0]=="--apply-updates")return Integrations.ApplyUpdates();
    if(args.Length==1&&args[0]=="--stage"){Integrations.StageVerified();return 0;}
    if(args.Length==1&&args[0]=="--recommend"){var op=LoadOptions();Machine.Preset(op.Laptop,0,false);Machine.Preset(op.Monitor,0,true);
     op.AutoStage=op.CheckOfficial=op.AutoUpdate=true;op.Adaptive=op.AutoBackup=true;Sync.Commit(Sync.Plan(op,-1));return 0;}
    if(args.Length==1&&args[0]=="--sync"){var op=LoadOptions();Sync.Commit(Sync.Plan(op,-1));return 0;}
    if(args.Length==1&&args[0]=="--release-check"){using(var ev=new ManualResetEvent(false)){Integrations.CheckAll(true,()=>ev.Set());if(!ev.WaitOne(60000))return 4;
     File.WriteAllLines(assets+@"QA\Channels.txt",Enumerable.Range(0,3).Select(i=>{var e=Integrations.Read(i);return e.Name+"  "+e.Installed+" -> "+e.Latest+"  "+e.Status;}));}return 0;}
    if(args.Length==1&&args[0]=="--changes"){File.WriteAllLines(assets+@"QA\Plan.txt",Sync.Plan(LoadOptions(),-1).Select(c=>Sync.Desc[c.Id]));return 0;}
    if(args.Length==1&&args[0]=="--check"){return Sync.Plan(LoadOptions(),-1).Count==0?0:3;}
    if(args.Length==1&&args[0]=="--empty-preview"){
     Sync.Testing=true;Sync.V=Sync.A=Sync.L=assets+@"QA\Missing";Sync.America=Sync.A+@"\Config.json";Sync.Conf=Sync.A+@"\profiles.json";
     new Application();var w=new Hub(true);w.page=2;w.Capture("NoSetup");return 0;
    }
    if(args.Length==1&&args[0]=="--preview"){new Application();var w=new Hub(true);w.CaptureAll();return 0;}
    if(qa)return 2;
    bool owner;using(var gate=new Mutex(true,@"Local\GTA.K.Mode.Interface",out owner)){
     if(!owner){foreach(var p in Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName))if(p.MainWindowHandle!=IntPtr.Zero){ShowWindowAsync(p.MainWindowHandle,9);SetForegroundWindow(p.MainWindowHandle);}return 0;}
     var app=new Application();app.Run(new Hub(false));
    }
    return 0;
   }catch(Exception ex){File.WriteAllText(assets+"ui-error.log",ex.ToString());if(!qa)MessageBox.Show(ex.Message,"GTA K Mode");return 1;}
  }
  [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr w,int cmd);
 }
}

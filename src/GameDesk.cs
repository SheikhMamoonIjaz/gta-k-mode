using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Coast {
 internal sealed partial class GameDesk:Window {
  const string Caption="GTA 6 Game Mode",Bg="#0D1220",Panel="#171F31",Line="#2B374E",White="#F5F7FF",
    Mint="#62F5CE",Soft="#AFBED5",Dim="#8C9EBB",Gold="#FFCB78",Deep="#0E302C",Pink="#FFA4B9";
  const int W=1140,H=738;
  static string Data(string name){return Path.Combine(Sync.Root,"KMode",name);}
  static string Read(string name){try{return File.ReadAllText(Data(name)).Trim();}catch{return "";}}
  static readonly Dictionary<string,SolidColorBrush> brushes=new Dictionary<string,SolidColorBrush>();
  static SolidColorBrush Ink(string hex){
   SolidColorBrush brush;
   if(!brushes.TryGetValue(hex,out brush)){
    brush=(SolidColorBrush)new BrushConverter().ConvertFromString(hex);
    brush.Freeze();brushes.Add(hex,brush);
   }
   return brush;
  }
  static readonly ControlTemplate DeskTemplate=(ControlTemplate)XamlReader.Parse(
   @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
     <Border x:Name='box' CornerRadius='12' Padding='0' SnapsToDevicePixels='True' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1'>
      <Grid><Border CornerRadius='11' x:Name='veil'/><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Grid>
     </Border><ControlTemplate.Triggers>
       <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='veil' Property='Background' Value='#1EFFFFFF'/></Trigger>
       <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='box' Property='BorderBrush' Value='#FFCB78'/></Trigger>
       <Trigger Property='IsPressed' Value='True'><Setter TargetName='veil' Property='Background' Value='#33000000'/></Trigger>
       <Trigger Property='IsEnabled' Value='False'><Setter TargetName='box' Property='Opacity' Value='.55'/></Trigger>
     </ControlTemplate.Triggers></ControlTemplate>");
  readonly Canvas board=new Canvas{Width=W,Height=H,Background=Ink(Bg),ClipToBounds=true};
  readonly DeskDevices audio=new DeskDevices();
  readonly DispatcherTimer poll=new DispatcherTimer(),levelTimer=new DispatcherTimer();
  readonly Dictionary<string,TextBlock> labels=new Dictionary<string,TextBlock>();
  readonly Dictionary<string,Button> buttons=new Dictionary<string,Button>();
  readonly Dictionary<string,Border> bars=new Dictionary<string,Border>();
  DeskPlan plan;
  DeskMemory.Snapshot ram=new DeskMemory.Snapshot();
  DeskDevices.State io=new DeskDevices.State();
  List<Output> screens=new List<Output>();
  int page,groupOffset;
  string mode="",status="",issue="",version="",signature="";
  bool sampling,busy,closed,active,restore,playing,full,readonlyPreview;
  WindowState prior;
  DateTime noticeUntil,lastMeasure;
  double? baseline;
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string cls,string name);
  [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr w,int cmd);
  [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr w);
  [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int val,int length);
  internal static int Run(string action){
   if(action=="--desk-test"){DeskPlan.Verify();return 0;}
   bool qa=action=="--desk-preview"||action=="--desk-gallery";
   bool first;using(var mutex=new Mutex(true,qa?null:@"Local\GTA.K.Mode.Desk",out first)){
    if(!first){
     IntPtr hwnd=FindWindow(null,Caption);
     if(hwnd!=IntPtr.Zero){ShowWindowAsync(hwnd,9);SetForegroundWindow(hwnd);}
     return 0;
    }
    var app=new Application();
    var window=new GameDesk(qa){gallery=action=="--desk-gallery"};
    if(qa){try{window.Preview();}finally{window.audio.Dispose();}return 0;}
    if(action=="--desk-memory")window.Navigate(5);
    app.Run(window);
   }
   return 0;
  }
  GameDesk(bool qa){
   readonlyPreview=qa;
   Title=Caption;Width=Math.Min(W+16,SystemParameters.WorkArea.Width*.95);
   Height=Math.Min(H+39,SystemParameters.WorkArea.Height*.96);
   MinWidth=Math.Min(850,Width);MinHeight=Math.Min(560,Height);
   WindowStartupLocation=WindowStartupLocation.CenterScreen;
   FontFamily=new FontFamily("Segoe UI");Background=Ink(Bg);
   Icon=BitmapFrame.Create(new Uri(Data("K.ico")),BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
   Content=new Viewbox{Child=board,Stretch=Stretch.Uniform};
   TextOptions.SetTextFormattingMode(board,TextFormattingMode.Ideal);
   SourceInitialized+=delegate{try{int dark=1;DwmSetWindowAttribute(new WindowInteropHelper(this).Handle,20,ref dark,4);}catch{}};
   plan=DeskPlan.Load(DeskPlan.Settings);
   Scan();ram=DeskMemory.Read(Sync.V,Integrations.GameDir);SyncState();
   Draw();
   if(qa)return;
   poll.Interval=TimeSpan.FromSeconds(2.5);
   poll.Tick+=delegate{Sample();};
   levelTimer.Interval=TimeSpan.FromMilliseconds(110);
   levelTimer.Tick+=delegate{RefreshMeter();};
   Loaded+=delegate{Sample();poll.Start();};
   Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs args){
    if(preparing){args.Cancel=true;Notice("Let VODKA finish preparing shaders before closing.");}
   };
   Closed+=delegate{closed=true;poll.Stop();levelTimer.Stop();audio.Dispose();};
   StateChanged+=delegate{
    if(WindowState==WindowState.Minimized){poll.Stop();levelTimer.Stop();audio.StopMicTest();}
    else{poll.Start();if(page==2)levelTimer.Start();Sample();}
   };
   PreviewKeyDown+=delegate(object o,KeyEventArgs e){
    if(e.Key==Key.Escape&&IsDetail(page)){Navigate(9);e.Handled=true;return;}
    if(e.Key==Key.F11||e.Key==Key.Escape&&full){e.Handled=true;Fullscreen();}
    if(e.Key==Key.R&&Keyboard.Modifiers==ModifierKeys.Control&&restore&&!busy){e.Handled=true;Command("Restore");}
   };
  }
  void Fullscreen(){
   if(!full){prior=WindowState;WindowState=WindowState.Normal;WindowStyle=WindowStyle.None;WindowState=WindowState.Maximized;}
   else{WindowState=WindowState.Normal;WindowStyle=WindowStyle.SingleBorderWindow;WindowState=prior;}
   full=!full;Draw();
  }
  void Scan(){
   screens=Output.Scan();
   issue=DeskPlan.Check();
   try{version=Official.VersionOfLauncher();}catch{version="";}
  }
  void SyncState(){
   bool shaderJob=DeskShaders.Busy;
   bool armed=!shaderJob&&Sync.Armed(),journal=File.Exists(Path.Combine(Sync.Root,"restore.json"));
   playing=!shaderJob&&Sync.Running(DeskPlan.Runtime)||Sync.Running(DeskPlan.Title);
   mode=armed?Read("desk-active.txt"):"";
   if(!armed&&journal)mode="pending";
   active=armed&&(journal||mode=="waiting"||mode=="active"||mode=="restoring");
   restore=active||journal||File.Exists(Data("cleanup.json"));
   if(!active&&mode!="pending")mode=restore?"cleanup":"normal";
  }
  string LayoutKey(){
   return mode+"|"+active+restore+playing+busy+"|"+String.Join("/",screens.Select(s=>s.Code))+"|"+(page==1?String.Join("/",ram.Optional.Concat(ram.Hidden).Select(g=>g.Key).OrderBy(x=>x)):"");
  }
  async void Sample(){
   if(sampling||closed||WindowState==WindowState.Minimized)return;
   sampling=true;
   try{
    string v=Sync.V,g=Integrations.GameDir;
    var sample=await Task.Run(()=>DeskMemory.Read(v,g));
    if(closed)return;
    ram=sample;
    if(page==2)io=await DeskDevices.ReadAsync();
    if(closed)return;
    screens=Output.Scan();SyncState();
    if(baseline.HasValue&&DateTime.UtcNow>=lastMeasure){
     double delta=ram.AvailableGiB-baseline.Value;baseline=null;
     Notice(ram.Valid?"Available RAM changed by "+delta.ToString("+0.00;-0.00;0.00")+" GiB.   "+Read("cleanup-status.txt"):"RAM sample unavailable.");
    }
    if(signature!=LayoutKey())Draw();else Refresh();
   }catch(Exception e){Notice(e.Message);}
   finally{sampling=false;}
  }
  void Notice(string text){
   status=text;noticeUntil=DateTime.UtcNow.AddSeconds(14);UpdateStatus();
  }
  void Navigate(int n){
   if(page==2&&n!=2){audio.StopMicTest();levelTimer.Stop();}
   if(DisplayPage(n)&&!DisplayPage(page))editScreen=plan.Pick(screens);
   if(n!=page&&!busy)noticeUntil=DateTime.MinValue;
   page=n;
   if(!gallery&&(n==5||n==6))LoadSession();
   if((n==6||n==7)&&!readonlyPreview&&!preparing){ScanShaders();return;}
   if(n==1)groupOffset=0;
   if(n==2&&!readonlyPreview)levelTimer.Start();
   if(!gallery&&(n==0||n==3))Scan();
   Draw();if(!readonlyPreview)Sample();
  }
  void Save(){
   if(readonlyPreview){Draw();return;}
   try{plan.Save(DeskPlan.Settings);}
   catch{plan=DeskPlan.Load(DeskPlan.Settings);Draw();throw;}
   Draw();
  }
  void Go(Action action){
   try{action();}catch(Exception e){Notice(e.Message);}
  }
  void Help(string arg){
   if(!Sync.Watching())throw new IOException("KMonitor.exe is missing. Run setup again.");
   using(var p=Sync.Helper(arg))if(p==null)throw new IOException("Could not start Game Mode.");
  }
  async void Command(string task){
   if(busy||readonlyPreview)return;
   busy=true;audio.StopMicTest();
   try{
    if(task!="Restore"&&DeskShaders.Busy)throw new IOException("Wait for shader preparation to finish.");
    if(task!="Restore")plan.Save(DeskPlan.Settings);
    if(task=="Activate"&&!plan.Focus)throw new IOException("Turn on app cleanup or Wi-Fi control in Overview first.");
    if(task=="Activate"&&!File.Exists(DeskPlan.Title))throw new IOException("Choose your game folder in VODKA before using Game Mode.");
    if(task=="DeskRam"&&ram.Valid){baseline=ram.AvailableGiB;lastMeasure=DateTime.UtcNow.AddSeconds(4);}
    Notice(task=="Restore"?"Restoring apps and Wi-Fi…":task=="Activate"?"Switching to Game Mode…":"Asking selected apps to close…");
    Draw();
    using(var p=Sync.Helper("--memory "+task)){
     if(p==null)throw new IOException("Could not start Game Mode.");
     await Task.Delay(1250);
     if(p.HasExited&&p.ExitCode!=0)throw new IOException("Could not switch modes. "+Read("cleanup-status.txt"));
     if(!closed){SyncState();Notice(Read("cleanup-status.txt"));}
    }
   }catch(Exception e){baseline=null;Notice(e.Message);}
   finally{busy=false;if(!closed){Draw();Sample();}}
  }
  // Manual, bounded offline test. Do not close apps or replace saved cleanup choices.
  internal static int OfflineDrive(){
   if(Sync.Armed()||Sync.InGame()||Integrations.Installing||DeskShaders.Busy||Sync.Running(Sync.Targets[0])||
      Sync.Running(DeskPlan.Title)||Integrations.Read(0).RequiresUpdate||!Sync.Watching())return 3;
   var plan=DeskPlan.Load(DeskPlan.Settings);
   var screens=Output.Scan();int profile=plan.Pick(screens);
   var request=plan.Prepare(screens);
   plan.ApplyPicture(profile);
   using(var monitor=Sync.Helper("--session offline-test")){
    if(monitor==null)return 4;
    bool sent=false;
    try{
     for(int i=0;i<100&&!monitor.HasExited;i++){
      if(Read("desk-active.txt")=="offline-test"&&File.Exists(Path.Combine(Sync.Root,"restore.json"))){
       if(Sync.Running(DeskPlan.Runtime)||Sync.Running(DeskPlan.Title)||Sync.Running(Sync.Targets[0])||monitor.HasExited)return 3;
       if(plan.Pick(Output.Scan())!=profile)return 3;
       using(var game=DeskLaunch.Start(request,Data(""),plan.Capture)){
        if(game==null||game.HasExited)return 4;
        // Only hand off to the same monitor. Never fall back to a normal cleanup session.
        if(monitor.HasExited)return 4;
        Sync.Put(Data("activate.request"),Sync.Bytes("desk-"+game.Id,false));
        for(int j=0;j<60&&!monitor.HasExited&&!game.HasExited;j++){
         if(Read("desk-active.txt")=="active"){sent=true;return 0;}
         Thread.Sleep(125);
        }
       }
       return 4;
      }
      Thread.Sleep(100);
     }
     return 4;
    }finally{
     if(!sent&&!monitor.HasExited&&Read("desk-active.txt")=="offline-test"){
      Sync.Put(Path.Combine(Sync.Root,"restore.request"),Sync.Bytes("end-test",false));
     }
    }
   }
  }
  async void Play(){
   if(busy||readonlyPreview)return;
   busy=true;audio.StopMicTest();
   try{
    SyncState();
    if(DeskShaders.Busy)throw new IOException("Wait for shader preparation to finish.");
    if(playing||Sync.Running(Path.Combine(Sync.L,@"bin\larp.exe")))throw new IOException("A game is already running. Choose Turn on to apply cleanup.");
    if(mode=="pending"||mode=="restoring"||Sync.Armed()&&mode!="waiting")throw new IOException("Use Restore first or finish the current session.");
    if(Integrations.Installing)throw new IOException("Wait for the launcher update to finish.");
    Integrations.Scan();Scan();
    if(Integrations.Read(0).RequiresUpdate)throw new IOException("Update VODKA in GTA K Mode before starting.");
    var request=plan.Prepare(screens);
    plan.ApplyPicture(plan.Pick(screens));
    plan.Save(DeskPlan.Settings);
    Notice("Starting GTA 6 through VODKA…");Draw();
    using(var game=DeskLaunch.Start(request,Data(""),plan.Capture)){
     if(game==null)throw new IOException("VODKA did not start.");
     Help("--session desk-"+game.Id);
     for(int i=0;i<20&&!closed;i++){
      await Task.Delay(300);
      if(game.HasExited)throw new IOException("VODKA exited during startup. Check the game files and VODKA settings.");
      SyncState();
      if(i>=3&&Sync.Armed()&&(!plan.Focus||mode=="active")){
       // Release the WPF window and its graphics resources during gameplay.
       Close();return;
      }
     }
     if(!closed)Notice("VODKA started. Check the mode here before playing. "+Read("cleanup-status.txt"));
    }
   }catch(Exception e){Notice(e.Message);}
   finally{busy=false;if(!closed){Draw();Sample();}}
  }
  void Preview(){
   if(gallery)DemoData();
   else{io=DeskDevices.Read();shaders=DeskShaders.ReadAsync().GetAwaiter().GetResult();}
   for(int n=0;n<pages.Length;n++){
    if(gallery&&n>=1&&n<=3)continue;
    Navigate(n);
    board.Measure(new Size(W,H));board.Arrange(new Rect(0,0,W,H));board.UpdateLayout();
    var image=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);image.Render(board);
    var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
    using(var stream=File.Create(Data(@"QA\"+(gallery?"Gallery":"Desk")+new[]{"Play","Apps","Input","Files","Graphics","Memory","Shaders","Neural","Picture","Advanced"}[n]+".png")))encoder.Save(stream);
    foreach(var pair in buttons)if(String.IsNullOrWhiteSpace(AutomationProperties.GetName(pair.Value)))
     throw new Exception("Control needs a label. "+pair.Key);
   }
   if(gallery)return;
   // Click local controls against an in-memory plan, with no
   // settings writes, device streams, cleanup actions or launches.
   if(!active&&!playing){
    plan=new DeskPlan();
    foreach(var item in KModeMonitor.App.Apps)plan.Selected[item.key]=true;
    Action<string> click=id=>{var b=buttons[id];if(!b.IsEnabled)throw new InvalidOperationException(id);
      b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));};
    Navigate(0);click("screen0");if(plan.Auto||plan.Screen!=0)throw new Exception("Pin laptop");
    click("screen1");if(plan.Auto||plan.Screen!=1)throw new Exception("Pin monitor");
    click("auto");if(!plan.Auto)throw new Exception("Auto detect");
    click("wifi");click("focus");if(plan.Focus)throw new Exception("Normal mode");
    click("focus");if(!plan.AutoClose||plan.Offline)throw new Exception("App cleanup only");
    click("p1");click("clear");if(plan.Selected.Values.Any(b=>b))throw new Exception("Clear list");
    click("next");click("back");click("select");
    if(!plan.Selected.Values.All(b=>b))throw new Exception("All apps");
    click("p2");click("response");if(page!=8)throw new Exception("Input shortcut");
    click("p9");click("p3");click("cap030");click("cap140");
    click("pipeline11");
    if(!plan.ExternalPicture.QuickStart||plan.InternalPicture.QuickStart)throw new Exception("Monitor pipeline setting");
    click("pipeline10");if(plan.ExternalPicture.QuickStart)throw new Exception("Smooth play");
    if(plan.LaptopCap!=30||plan.MonitorCap!=40)throw new Exception("Separate caps");
    click("up");click("p4");if(Machine.Gen){click("protect");click("edit1");click("world02");click("quality2");
     if(!plan.ExternalPicture.Balanced||plan.InternalPicture.Balanced)throw new Exception("Independent Balanced setting");
     click("quality1");if(plan.ExternalPicture.Balanced)throw new Exception("Quality mode must replace Balanced");
     click("factor3");if(plan.ExternalPicture.Frames!=3)throw new Exception("3x selection");
     click("factor4");if(plan.ExternalPicture.Frames!=4)throw new Exception("4x selection");
     if(VodkaFrames.HasNeuralModel()){
      click("neural");if(!plan.ExternalPicture.Neural)throw new Exception("Neural switch");
      click("neural");if(plan.ExternalPicture.Neural||plan.ExternalPicture.Frames!=4)throw new Exception("FG restore");
      click("neural");click("factor3");if(plan.ExternalPicture.Neural)throw new Exception("Mutually exclusive modes");
      click("neuralSettings");click("neuralMode1");
      click("style2");click("strength3");click("detail1");click("skin2");click("mask");click("model2");
      var look=plan.ExternalPicture.Look;
      if(!plan.ExternalPicture.Neural||look.Style!="cinematic"||look.Strength!="80%"||look.Detail!="25%"||
         look.Skin!="25%"||look.Mask!="off"||look.Preset!="b")throw new Exception("Neural tuning UI");
      click("resetLook");if(plan.ExternalPicture.Look.Style!="natural")throw new Exception("Restore Natural");
      if(VodkaFrames.PairIssue()==""){
       click("neuralMode2");if(!plan.ExternalPicture.Paired||plan.ExternalPicture.Effective!=2)throw new Exception("Paired control");
      }
      click("neuralMode0");if(plan.ExternalPicture.Effective!=3)throw new Exception("Restore FG");
      click("up");click("p4");
     }
     if(plan.InternalPicture.Frames!=2)throw new Exception("Independent frame settings");
     if(plan.ExternalPicture.Draw!=80||!plan.ExternalPicture.Ultra||plan.InternalPicture.Ultra)throw new Exception("Per-screen graphics");}
    click("up");click("p5");click("edit1");click("budget2");click("soft");
    if(plan.ExternalPicture.Budget!=2||!plan.ExternalPicture.Soft||plan.InternalPicture.Budget!=0)throw new Exception("Independent memory settings");
    click("pictureLink");if(editScreen!=1||buttons["full"].IsEnabled)throw new Exception("Reduced textures");
    click("up");click("p5");click("budget1");if(!plan.ExternalPicture.Full)throw new Exception("Texture preference lost");
    click("up");click("p6");click("capture");if(plan.Capture)throw new Exception("Log setting");
    click("p0");click("pictureHome");click("edit1");
    click("fastInput");
    if(!plan.ExternalPicture.FastInput||plan.InternalPicture.FastInput)throw new Exception("Per-screen input response");
    click("fastInput");if(plan.ExternalPicture.FastInput)throw new Exception("Restore input pacing");
    if(buttons["look0"].IsEnabled){
     click("look0");if(!plan.ExternalPicture.Paired)throw new Exception("Natural preset");
     if(buttons["look1"].IsEnabled){click("look1");if(plan.ExternalPicture.Effective!=3||plan.ExternalPicture.Neural)throw new Exception("Smooth preset");}
     click("look2");if(plan.ExternalPicture.Effective!=2||plan.ExternalPicture.Neural||plan.InternalPicture.Neural)throw new Exception("Everyday preset");
    }
    if(buttons["look3"].IsEnabled){
     click("look3");var chosen=plan.ExternalPicture;
     if(chosen.Effective!=0||chosen.Neural||!chosen.FastInput||plan.InternalPicture.FastInput||!plan.KeepDlss)throw new Exception("Responsive preset");
     click("fastInput");if(chosen.Effective!=0||chosen.FastInput)throw new Exception("Independent pacing");
    }
    click("p0");if(page!=0)throw new Exception("Return to overview");
   }
  }
  T Place<T>(T item,double x,double y,double w,double h,Canvas parent=null) where T:FrameworkElement{
   item.Width=w;item.Height=h;Canvas.SetLeft(item,x);Canvas.SetTop(item,y);(parent??board).Children.Add(item);return item;
  }
  Border Box(double x,double y,double w,double h,string color=Panel,string edge=Line,double radius=14,Canvas parent=null){
   return Place(new Border{Background=Ink(color),BorderBrush=Ink(edge),BorderThickness=new Thickness(edge==color?0:1),CornerRadius=new CornerRadius(radius)},x,y,w,h,parent);
  }
  TextBlock Text(string s,double x,double y,double w,double size=14,string color=White,bool strong=false,string id="",Canvas parent=null){
   var t=new TextBlock{Text=s,FontSize=size,FontFamily=FontFamily,Foreground=Ink(color),FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,
    TextTrimming=TextTrimming.CharacterEllipsis,IsHitTestVisible=false};
   if(id!="")labels[id]=t;
   return Place(t,x,y,w,Math.Ceiling(size*1.6)+1,parent);
  }
  void IconAt(string glyph,double x,double y,double size,string color,Canvas parent=null){
   var t=Text(glyph,x,y,size+6,size,color,false,"",parent);t.FontFamily=new FontFamily("Segoe MDL2 Assets");
  }
  Button Btn(string id,string name,double x,double y,double w,double h,Action act,string fill="#233049",string fg=White,string edge=Line,string tip=""){
   var b=new Button{Template=DeskTemplate,Content=name,Cursor=Cursors.Hand,FontFamily=FontFamily,FontSize=15,
    FontWeight=FontWeights.SemiBold,Background=Ink(fill),Foreground=Ink(fg),BorderBrush=Ink(edge)};
   AutomationProperties.SetName(b,name);if(tip!="")b.ToolTip=tip;
   b.Click+=delegate{Go(act);};buttons[id]=b;
   return Place(b,x,y,w,h);
  }
  Canvas Inside(Button b){
   var c=new Canvas{Width=b.Width-2,Height=b.Height-2,IsHitTestVisible=false};b.Content=c;return c;
  }
  void Label(string id,string value,string color=null){
   TextBlock t;if(!labels.TryGetValue(id,out t))return;
   if(t.Text!=value)t.Text=value;if(color!=null)t.Foreground=Ink(color);
  }
  void Meter(string key,double x,double y,double w,double h,string color){
   Box(x,y,w,h,"#303E55","#303E55",h/2);
   bars[key]=Box(x,y,0,h,color,color,h/2);bars[key].Tag=w;
  }
  void Level(string key,double ratio){
   Border b;if(bars.TryGetValue(key,out b))b.Width=Math.Max(0,Math.Min(1,ratio))*(double)b.Tag;
  }
  void Switch(string id,string name,double x,double y,bool on,Action toggle,bool enable=true){
   var b=Btn(id,name,x,y,54,30,toggle,on?Mint:"#374862",White,on?Mint:"#52637A",name);
   var c=Inside(b);b.IsEnabled=enable;
   string dot=on?Deep:Soft;
   Box(on?27:5,3,21,21,dot,dot,11,c);
   AutomationProperties.SetName(b,name+(on?" on":" off"));
  }
 }
}

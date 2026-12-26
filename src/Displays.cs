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

 // Query physical desktop modes. DPI scaling must not turn a QHD screen into an HD screen.
 internal sealed class Output {
  public string Name;
  public bool Main;
  public int W,H,Hz,X,Y;
  public int Match{get{return W==2560&&H==1440?1:W==1920&&H==1080?0:-1;}}
  public string Size{get{return W+" × "+H;}}
  public string Info{get{return Size+(Hz>1?"    /    "+Hz+" Hz":"");}}
  public string Code{get{return Name+Main+Info+"@"+X+","+Y;}}
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
  struct Adapter{
   public int cb;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Description;
   public int Flags;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Id;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Key;
  }
  [StructLayout(LayoutKind.Explicit,Size=220)]
  struct DisplayMode {
   [FieldOffset(68)] public ushort size;
   [FieldOffset(76)] public int x;
   [FieldOffset(80)] public int y;
   [FieldOffset(172)] public int width;
   [FieldOffset(176)] public int height;
   [FieldOffset(184)] public int refresh;
  }
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplayDevices(string device,int number,ref Adapter info,int flags);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplaySettings(string device,int mode,ref DisplayMode info);
  public static List<Output> Scan(){
   var result=new List<Output>();
   for(int i=0;i<64;i++){
    var adapter=new Adapter{cb=Marshal.SizeOf(typeof(Adapter))};
    if(!EnumDisplayDevices(null,i,ref adapter,0))break;
    if((adapter.Flags&1)==0||(adapter.Flags&8)!=0)continue;
    var m=new DisplayMode{size=(ushort)Marshal.SizeOf(typeof(DisplayMode))};
    if(!EnumDisplaySettings(adapter.Name,-1,ref m)||m.width<1||m.height<1)continue;
    result.Add(new Output{Name=adapter.Name,Main=(adapter.Flags&4)!=0,W=m.width,H=m.height,Hz=m.refresh,X=m.x,Y=m.y});
   }
   if(result.Count==0)foreach(var screen in System.Windows.Forms.Screen.AllScreens){
    var r=screen.Bounds;
    result.Add(new Output{Name=screen.DeviceName,Main=screen.Primary,W=r.Width,H=r.Height,X=r.Left,Y=r.Top});
   }
   return result.OrderByDescending(x=>x.Main).ThenBy(x=>x.Name).ToList();
  }
  public static Output Best(List<Output> screens,bool followMain){
   Output primary=screens.FirstOrDefault(s=>s.Main)??screens.FirstOrDefault();
   if(followMain)return primary;
   return screens.FirstOrDefault(s=>s.Match==1)??screens.FirstOrDefault(s=>s.Match==0)??primary;
  }
  public static int Decide(List<Output> screens,bool followMain,int fallback){
   var match=Best(screens,followMain);
   if(match==null)return fallback;
   if(match.Match>=0)return match.Match;
   return match.W>=2560&&match.H>=1440?1:0;
  }
  public static void Verify(){
   var laptop=new Output{Main=true,W=1920,H=1080,Hz=60};
   var home=new Output{W=2560,H=1440,Hz=120};
   var list=new List<Output>{laptop};
   if(Decide(list,false,1)!=0)throw new Exception("Laptop selection failed.");
   list.Add(home);
   if(Decide(list,false,0)!=1||Decide(list,true,1)!=0)throw new Exception("Dual-display selection failed.");
   home.Main=true;laptop.Main=false;
   if(Decide(list,true,0)!=1)throw new Exception("Main screen changed.");
   list.Remove(laptop);
   if(Decide(list,false,0)!=1)throw new Exception("Monitor only.");
   list.Clear();
   if(Decide(list,true,1)!=1)throw new Exception("Empty scan lost the profile.");
   list.Add(laptop);if(Decide(list,false,1)!=0)throw new Exception("Disconnect did not restore the laptop.");
   list[0].W=3840;list[0].H=2160;if(Decide(list,false,0)!=1)throw new Exception("Unexpected display fallback.");
   list[0].W=1440;list[0].H=2560;if(Decide(list,false,1)!=0)throw new Exception("Portrait fallback.");
   var actual=Scan();if(!actual.Any(x=>x.Main))throw new Exception("No primary desktop mode.");
   Directory.CreateDirectory(Sync.Root+@"KMode\QA");
   File.WriteAllLines(Sync.Root+@"KMode\QA\Displays.txt",new[]{"Passed laptop, dual, monitor, main, disconnected, empty, 4K and portrait checks."}.Concat(actual.Select(x=>x.Info+(x.Main?" primary":""))));
  }
 }
 public partial class Hub {
  bool full,positioning,dialog;
  int logicalWidth=1056,displayPage;
  bool Wide{get{return logicalWidth>=1280;}}
  List<Output> displays=Output.Scan();
  Output Suggested{get{return Output.Best(displays,opt.FollowMain);}}
  string DisplayCode{get{return String.Join("|",displays.Select(s=>s.Code));}}
  int DisplayChoice{get{return Output.Decide(displays,opt.FollowMain,opt.Screen);}}
  [DllImport("user32.dll",SetLastError=true)]static extern bool SetWindowPos(IntPtr hwnd,IntPtr order,int x,int y,int w,int h,uint flags);
  [StructLayout(LayoutKind.Sequential)] struct WinRect {public int L,T,R,B;}
  [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr hwnd,out WinRect bounds);
  WinRect savedRect;
  bool savedWindow;
  void ResizeHub(bool expand,bool adjust=false){
   if(demo||positioning||WindowState==WindowState.Minimized)return;
   positioning=true;
   try{
    var handle=new System.Windows.Interop.WindowInteropHelper(this).Handle;
    if(handle==IntPtr.Zero)return;
    WinRect rect;GetWindowRect(handle,out rect);
    var screen=System.Windows.Forms.Screen.FromHandle(handle);
    var bounds=screen.Bounds;
    if(expand){
     if(!full&&!adjust){savedRect=rect;savedWindow=true;}
     logicalWidth=Math.Max(1056,(int)Math.Round(bounds.Width*752.0/Math.Max(1,bounds.Height)));
    }else{
     var area=screen.WorkingArea;
     int w=savedWindow?savedRect.R-savedRect.L:Math.Min(area.Width-24,1056);
     int h=savedWindow?savedRect.B-savedRect.T:752;
     double scale=Math.Min(1,Math.Min((area.Width-18.0)/w,(area.Height-14.0)/h));
     w=(int)Math.Round(w*scale);h=(int)Math.Round(h*scale);
     int x=savedWindow?savedRect.L:area.X+(area.Width-w)/2,y=savedWindow?savedRect.T:area.Y+(area.Height-h)/2;
     bounds=new System.Drawing.Rectangle(Math.Max(area.Left,Math.Min(x,area.Right-w)),Math.Max(area.Top,Math.Min(y,area.Bottom-h)),w,h);
     logicalWidth=1056;
    }
    full=expand;ui.Width=logicalWidth;
    if(!SetWindowPos(handle,IntPtr.Zero,bounds.Left,bounds.Top,bounds.Width,bounds.Height,0x0014))throw new System.ComponentModel.Win32Exception();
    Draw();
   }finally{positioning=false;}
  }
  void Rescan(bool requested){
   string previous=DisplayCode;displays=Output.Scan();
   bool changed=previous!=DisplayCode;
   if(changed)displayPage=0;
   if(opt.Automatic&&opt.Screen!=DisplayChoice){
    opt.Screen=DisplayChoice;dirty=true;changed=true;
   }
   if(changed||requested){
    toast=opt.Automatic?"Auto detect   /   "+small[opt.Screen]+" selected":"Display list refreshed   /   Manual selection";
    if(changed&&full)ResizeHub(true,true);else Draw();
   }else Tick();
  }
  void AutoMode(bool auto){opt.Automatic=auto;displays=Output.Scan();if(auto)opt.Screen=DisplayChoice;Changed();}
  void AutoPage(){
   Start("AUTO DETECT","Choose which picture profile to send to your launcher before play.");
   Btn("Scan again",880,81,148,38,()=>Rescan(true),dim,accent);
   Tabs(230,166,803,new[]{"Automatic","Manual"},opt.Automatic?0:1,i=>AutoMode(i==0));
   if(opt.Automatic){
    Toggle("Follow the main screen","Off gives the 1440p monitor priority",230,217,382,opt.FollowMain,b=>{opt.FollowMain=b;opt.Screen=DisplayChoice;});
    Toggle("Start on VODKA","Select VODKA when this app opens",646,217,382,opt.PreferVodka,b=>opt.PreferVodka=b);
   }else{
    Tabs(230,225,392,new[]{"Laptop  ·  1080p","Monitor  ·  1440p"},opt.Screen,ScreenPick);
    Toggle("Start on VODKA","Select VODKA when this app opens",646,217,382,opt.PreferVodka,b=>opt.PreferVodka=b);
   }
   Rule(230,288,798);
   Cap("ACTIVE DISPLAYS   /   "+displays.Count,230,309);
   if(displays.Count>2)Btn("Next pair  ›",894,298,134,34,()=>{displayPage=(displayPage+1)%((displays.Count+1)/2);Draw();});
   var best=Suggested;
   if(displays.Count==0)Wrap("No active screens reported yet. Your profile is unchanged. Try Scan again.",230,363,795);
   int n=0;
   foreach(var d in displays.Skip(2*displayPage).Take(2)){
    int pos=232+n++*402;bool chosen=opt.Automatic?d==best:d.Match==opt.Screen;
    Box(pos,346,392,107,chosen?"#222F40":panel,3,chosen?accent:edge);
    Glyph(d.Match==0?10:11,pos+18,366,2,chosen?accent:muted);
    Label(d.Main?"Main display":"Extended display",pos+61,358,17,fg,true);
    Label(d.Info,pos+61,385,16,chosen?accent:fg,true);
    Label(d.Match>=0?small[d.Match]+" profile matches":"Closest available profile",pos+61,412,14,muted);
    if(chosen)Glyph(16,pos+351,365,2,accent);
   }
   if(displays.Count==1){
    Box(634,346,392,107,panel,3,edge);
    Glyph(displays[0].Match==1?10:11,653,366,2,muted);
    Label("One active screen",696,358,16,fg,true);
    Wrap("Connect or extend another display in Windows to see its size here.",696,386,304,14);
   }
   bool mismatch=opt.Automatic?(best!=null&&best.Match<0):!displays.Any(d=>d.Match==opt.Screen);
   string detail=opt.Automatic?(opt.FollowMain?"Using the main Windows display.":"A 2560 × 1440 screen takes priority when active."):"Manual keeps this profile until you switch it.";
   if(mismatch)detail="No exact match. Check the active resolution in Windows before starting the game.";
   else if(opt.Automatic&&best!=null&&!best.Main)detail="The 1440p display is secondary. Choose it in the game if it opens on the laptop.";
   Tip(476,99,small[opt.Screen]+"   /   "+opt.Size.Replace("x"," × ")+(opt.Automatic?"   /   Automatic":"   /   Manual"),detail+" This changes launcher settings only. Your Windows display setup stays the same.",mismatch?gold:mint);
   Btn("Picture settings  →",230,601,198,41,()=>Go(1),dim,fg);
   Btn("VODKA settings  →",441,601,192,41,()=>{if(opt.Launcher!=0)Pick(0);Go(2);},dim,mint);
   Label("Checks on open, reconnect and launch",650,613,14,muted,false,378).TextAlignment=TextAlignment.Right;
  }
  void Dashboard(){
   int off=(logicalWidth-1337)/2;
   int x=1056+off;
   int width=logicalWidth-x;
   Box(x,56,width,611,rail);Box(x,56,1,611,edge);
   int a=x+(width-236)/2;
   Cap("CURRENT PROFILE",a,85,muted);
   Box(a,118,236,148,"#222541",3,edge);
   bool laptop=opt.Screen==0;
   int y=137;
   Box(a+35,y,166,97,"#6A7090");Box(a+38,y+3,160,91,bg);
   var image=Img(opt.Night?"Moon.png":"Sun.png",a+42,y+7,152,83);
   image.Stretch=Stretch.UniformToFill;image.Clip=new RectangleGeometry(new Rect(0,0,152,83));
   // Recenter the tiny monitor's image on the sun and car.
   var source=(BitmapSource)image.Source;
   int cw=(int)(source.PixelHeight*1.83);
   image.Source=new CroppedBitmap(source,new Int32Rect(Math.Max(0,source.PixelWidth-cw),0,cw,source.PixelHeight));
   if(laptop){
    Box(a+23,y+97,190,6,"#BBC1DD");Box(a+28,y+103,180,3,"#747995");Box(a+99,y+97,38,3,"#575970");
   }else{
    Box(a+109,y+97,18,11,"#777D9F");Box(a+80,y+108,76,4,"#BBC1DD");
   }
   Pixel(small[opt.Screen],a,292,3,fg);
   var selected=opt.Automatic?Suggested:displays.FirstOrDefault(d=>d.Match==opt.Screen);
   Label(opt.Size.Replace("x"," × ")+(selected!=null&&selected.Hz>1&&selected.Match==opt.Screen?"    /    "+selected.Hz+" Hz":""),a,330,16,accent,true);
   Btn(opt.Automatic?"Auto detect on    →":"Manual display    →",a,364,236,40,()=>Go(7),dim,fg);
   Rule(a,427,236);
   Cap(names[opt.Launcher]+"   /   SETUP",a,450);
   var p=opt.Current;
   string[] rows=opt.Launcher==1?new[]{"Runner","Picture","Review"}:new[]{"Picture","Real FPS limit","Generation"};
   string[] vals=opt.Launcher==1?new[]{Sync.RunnerChoices().FirstOrDefault(c=>c.Key!=""&&c.Key==opt.Runner).Value??"In Americas","In runner",opt.Review?"On":"Off"}:new[]{Machine.Picture(opt),p.Cap.ToString(),p.FrameText(opt.Launcher)};
   for(int i=0;i<3;i++){
    Label(rows[i],a,485+i*33,14,muted);
    var value=Label(vals[i],a+97,485+i*33,15,fg,true,139);value.TextAlignment=TextAlignment.Right;value.TextTrimming=TextTrimming.CharacterEllipsis;value.ToolTip=vals[i];
   }
   string status;bool ok=false;
   try{var list=Sync.Plan(opt,opt.Launcher);ok=!list.Any(c=>c.Id!=5);
    status=ok?"Settings in sync":"Sync before play";
    if(!File.Exists(Sync.Targets[opt.Launcher])){ok=false;status="Check launcher";}
   }catch{status="Check settings";}
   var b=Btn(status,a,597,236,41,Preview,panel,ok?mint:gold,14,edge);
   b.ToolTip="Preview sync for your selected launchers.";
  }
 }
}

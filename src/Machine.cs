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

 internal static class Machine {
  [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx([In,Out]byte[] bytes);
  public static double Total;
  public static string Device="Windows graphics";
  public static int Video;
  public static bool Dlss,CanRT,Gen;
  public static int NvidiaDriver;
  public static string[] Modes={"Recommended","Low","Balanced","High","Ultra","Ultra RT"};
  public static string Picture(Options o){
   if(o.Launcher==0&&o.Current.Quality)return Dlss?"DLSS Quality":"FSR Quality";
   return Dlss?"Native DLAA":"FSR native";
  }
  static Machine(){
   byte[] raw=new byte[64];raw[0]=64;Total=GlobalMemoryStatusEx(raw)?Math.Round(BitConverter.ToUInt64(raw,8)/1073741824.0):0;
   try{
    using(var root=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}")){
     int best=0;
     foreach(var key in root.GetSubKeyNames().Where(k=>Regex.IsMatch(k,@"^\d{4}$")))try{
      using(var d=root.OpenSubKey(key)){
       var name=Convert.ToString(d.GetValue("DriverDesc"));if(string.IsNullOrWhiteSpace(name))continue;
       bool rt=Regex.IsMatch(name,@"\bRTX\b|Radeon\s+RX\s+[6-9]\d{3}|Arc.*\b[AB]\d{3}",RegexOptions.IgnoreCase);
       bool nv=Regex.IsMatch(name,@"\bRTX\b",RegexOptions.IgnoreCase);
       int priority=nv?5:rt?4:Regex.IsMatch(name,"NVIDIA|Radeon|Arc")?3:name.Contains("Intel")?1:0;
       if(priority<=best)continue;
       var value=d.GetValue("HardwareInformation.qwMemorySize");
       long n=value is long?(long)value:value is byte[]&&((byte[])value).Length>=8?BitConverter.ToInt64((byte[])value,0):0;
       Video=(int)(n/1048576);Device=name;best=priority;Dlss=nv;CanRT=rt;
       Version driver;
       NvidiaDriver=nv&&Version.TryParse(Convert.ToString(d.GetValue("DriverVersion")),out driver)&&driver.Revision>=0?
        (driver.Build%10)*10000+driver.Revision:0;
       Gen=nv&&Regex.IsMatch(name,@"(?:RTX\s+(?:[45]\d{3}|PRO\s+)|Ada|Blackwell)",RegexOptions.IgnoreCase);
      }
     }catch{}
    }
   }catch{}
  }
  public static void Preset(Profile p,int i,bool q){
   if(i<0||i>5)throw new InvalidDataException("Select a supported preset.");
   if(i==5&&!CanRT)throw new InvalidOperationException("No compatible ray tracing GPU was detected. Choose Ultra or a lower preset.");
   int threads=Environment.ProcessorCount;
   bool limited=Total<15||threads<8||(Video>0&&Video<6144);
   int d=i==0?(limited?1:2):i;
   p.Distance=(q?new[]{0,30,40,60,80,90}:new[]{0,30,50,70,90,100})[d];
   p.Crowd=p.Traffic=(q?new[]{0,25,25,50,75,85}:new[]{0,25,40,50,75,100})[d];
   p.Cap=30;p.Workers=threads>=16?8:threads>=12?6:threads>=8?4:0;
   p.Generation=Gen;p.Reflex=Dlss;p.Full=d>1;p.Blur=false;p.Vertical=false;p.Windowed=false;
   p.Sharp="default";p.Budget="default";
   p.Ray="hardware";p.Preset=Modes[i];
  }
  public static void Test(){
   for(int n=0;n<2;n++)for(int i=0;i<6;i++){
    if(i==5&&!CanRT)continue;
    var p=Profile.New(n==1);Preset(p,i,n==1);p.Check();
    if(p.Preset!=Modes[i]||p.Cap!=30||i==5&&p.Ray!="hardware")throw new Exception("Preset mismatch.");
   }
   File.WriteAllText(Sync.Root+@"KMode\QA\Machine.txt",Device+" / "+Video+" MiB VRAM / "+Total+" GB RAM / DLAA "+Dlss+" / FG "+Gen+" / RT "+CanRT);
  }
 }
 public partial class Hub {
  int pictureTab;
  void ApplyMode(int id){
   var p=opt.Current;Machine.Preset(p,id,opt.Screen==1);
   opt.Async=true;opt.Prepare="full";
   if(opt.Launcher==1||id==5)opt.Launcher=0;
   dirty=true;Note(Machine.Modes[id]+"   /   Review and save");
  }
  void Picture(){
   Start("GRAPHICS","Pick the screen first. You can change any preset before saving.");
   Tabs(230,161,382,new[]{"Laptop  ·  1080p","Monitor  ·  1440p"},opt.Screen,ScreenPick);
   Tabs(632,161,401,new[]{"Presets","Fine tune"},pictureTab,i=>{pictureTab=i;Draw();});
   var p=opt.Current;
   if(pictureTab==1){FineTune();return;}
   int[] ids={13,12,5,4,14,8};
   string[] hints={"Match this PC","Fewer city details","Smooth driving","Busier streets","Longer views","Max city detail"};
   for(int j=0;j<6;j++){
    int i=j;bool supported=i!=5||Machine.CanRT;
    Choice(230+(i%3)*270,218+(i/3)*79,258,70,Machine.Modes[i],supported?hints[i]:"GPU not detected",ids[i],p.Preset==Machine.Modes[i],()=>ApplyMode(i),i==5?pink:i==0?mint:gold);
   }
   Cap("ACTIVE SETTINGS",230,393);Label(p.Preset+"    /    "+Machine.Picture(opt)+"    /    "+p.Cap+" real FPS limit",395,390,15,fg,true);
   int[] v={p.Distance,p.Crowd,p.Traffic};
   for(int i=0;i<3;i++){
    int x=230+i*270;
    Label(new[]{"Draw distance","Crowds","Traffic"}[i],x,430,15,fg,true);
    Label(v[i]+"%",x+180,430,15,accent,true,76).TextAlignment=TextAlignment.Right;
    for(int j=0;j<22;j++)Box(x+j*12,460,9,10,j<Math.Round(v[i]*0.22)?accent:edge);
   }
   var line=Label(Machine.Device+"   /   "+Machine.Total.ToString("0")+" GB RAM   /   "+Environment.ProcessorCount+" threads",230,490,14,muted,true,798);line.TextTrimming=TextTrimming.CharacterEllipsis;
   Toggle("Adaptive city settings","Ease city load next launch after slow runs",230,532,386,opt.Adaptive,x=>opt.Adaptive=x);
   Toggle("Quiet gameplay","Hide VODKA alerts and performance panels",646,532,382,opt.Quiet,b=>opt.Quiet=b);
   Wrap("City controls apply to VODKA. LarpCity shares native size, texture detail and frame settings. Project Americas uses its own runner. VODKA manages hardware ray tracing on every preset.",230,604,792,13);
  }
  void Adaptive(){
   if(!opt.Adaptive||opt.Launcher!=0||demo||Sync.InGame())return;
   var r=ReadRun("last-run");
   if(r==null||r.runner!="vodka"||String.IsNullOrEmpty(r.utc)||r.utc==opt.Observed||r.screen!=opt.Size)return;
   if(!r.tune||r.samples<12||r.crash||r.seconds<90)return;
   var p=opt.Current;int before=p.Distance+p.Crowd+p.Traffic;
   p.Distance=Lower(Sync.DistanceSteps,p.Distance,30);p.Crowd=Lower(Sync.DensitySteps,p.Crowd,25);p.Traffic=Lower(Sync.DensitySteps,p.Traffic,25);
   opt.Observed=r.utc;
   if(before==p.Distance+p.Crowd+p.Traffic)return;
   p.Preset="Adapted";dirty=true;toast="Slow run   /   Lighter city ready to review";
  }
  int Lower(int[] values,int v,int min){return v<=min?v:values[Math.Max(0,Array.IndexOf(values,v)-1)];}
 }
}

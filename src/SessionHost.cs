using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;
using System.Globalization;

namespace KModeMonitor {
 // Only the physical Wi-Fi adapter is eligible. The current profile name is
 // needed for reconnection. No passwords are queried, transmitted or logged.
 internal static class Wifi {
  [DllImport("wlanapi.dll")] static extern uint WlanOpenHandle(uint v,IntPtr reserved,out uint version,out IntPtr h);
  [DllImport("wlanapi.dll")] static extern uint WlanCloseHandle(IntPtr h,IntPtr reserved);
  [DllImport("wlanapi.dll")] static extern uint WlanQueryInterface(IntPtr h,ref Guid id,int op,IntPtr reserved,out int size,out IntPtr data,out int type);
  [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr p);
  [DllImport("wlanapi.dll")] static extern uint WlanDisconnect(IntPtr h,ref Guid id,IntPtr reserved);
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
  struct Connect {public int mode;public string profile;public IntPtr ssid,bss;public int kind;public uint flags;}
  [DllImport("wlanapi.dll")] static extern uint WlanConnect(IntPtr h,ref Guid id,ref Connect options,IntPtr reserved);
  internal static string Current(){
   try{
    var up=NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211&&n.OperationalStatus==OperationalStatus.Up).ToArray();
    if(up.Length!=1)return "";
    var id=new Guid(up[0].Id);string profile="";
    Call(id,(h,g)=>{
     IntPtr data;int size,type;
     if(WlanQueryInterface(h,ref g,7,IntPtr.Zero,out size,out data,out type)!=0)return false;
     try{if(size>=520&&Marshal.ReadInt32(data)==1)profile=Marshal.PtrToStringUni(IntPtr.Add(data,8),256).TrimEnd('\0');return true;}
     finally{WlanFreeMemory(data);}
    });
    return profile==""?"":id.ToString("D")+"|"+profile;
   }catch{return "";}
  }
  static bool Call(Guid id,Func<IntPtr,Guid,bool> f){
   uint version;IntPtr h;
   if(WlanOpenHandle(2,IntPtr.Zero,out version,out h)!=0)return false;
   try{return f(h,id);}finally{WlanCloseHandle(h,IntPtr.Zero);}
  }
  internal static bool Set(string record,bool reconnect){
   if(String.IsNullOrEmpty(record)||record.Length<38||record[36]!='|')return false;
   Guid id;if(!Guid.TryParse(record.Substring(0,36),out id))return false;
   var name=record.Substring(37);if(name.Length>255||name.Any(Char.IsControl))return false;
   if(!reconnect&&Current()!=record)return false;
   return Call(id,(h,g)=>{
    if(!reconnect)return WlanDisconnect(h,ref g,IntPtr.Zero)==0;
    var opt=new Connect{mode=0,profile=name,kind=3};return WlanConnect(h,ref g,ref opt,IntPtr.Zero)==0;
   });
  }
  internal static bool Restore(string record){
   if(String.IsNullOrEmpty(record))return true;
   for(int i=0;i<3;i++){
    if(Current()!="")return true;
    Set(record,true);Thread.Sleep(2200);
   }
   return Current()!="";
  }
 }
 internal sealed class SessionHost {
  const string SessionLock=@"Local\GTAKMode.NativeSession.v32",AppLock=@"Local\GTA_K_Mode_Memory_v1";
  static readonly string Root=AppDomain.CurrentDomain.BaseDirectory,Data=Path.Combine(Root,"KMode");
  static readonly string Request=Root+"restore.request",Journal=Root+"restore.json",Memory=Path.Combine(Data,"cleanup.json");
  static readonly int WindowsSession=Process.GetCurrentProcess().SessionId;
  static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
  static readonly string[] Runners={"vodka","larp","victory","xcl","gta6rt","leila","game_scarlett_master"};
  internal class Pref {
   public bool Quiet=true,Focus=false,Offline=false,SeriesS=false,LCIntro=false;
   public int Delay=5;
   public Dictionary<string,bool> Selected=new Dictionary<string,bool>();
  }
  internal class Record{
   public List<string> apps=new List<string>();
   public string wifi="";
   public int gameId=0;
  }
  class App{
   public string key,name,file,id;
   public App(string k,string n,string f,string a=""){key=k;name=n;file=Environment.ExpandEnvironmentVariables(f);id=a;}
   public bool Match(string path){
    if(String.IsNullOrEmpty(path))return false;
    return Regex.IsMatch(path,"^"+Regex.Escape(file).Replace(@"\*",@"[^\\]+")+"$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
   }
   public string Files(){
    if(!file.Contains("*"))return File.Exists(file)?file:"";
    var pattern=file.Split('*');
    string head=Path.GetDirectoryName(pattern[0]);
    return Directory.GetFiles(head,Path.GetFileName(pattern[0])+"*",SearchOption.TopDirectoryOnly).Where(Match).FirstOrDefault()??
     Directory.GetDirectories(head,Path.GetFileName(pattern[0])+"*").Select(dir=>dir+pattern[1]).Where(p=>File.Exists(p)&&Match(p)).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()??"";
   }
  }
  static readonly App[] Apps={
   new App("Chrome","chrome",@"%ProgramFiles%\Google\Chrome\Application\chrome.exe"),
   new App("ChatGPT","ChatGPT",@"%ProgramFiles%\WindowsApps\OpenAI.Codex_*__2p2nqsd0c76g0\app\ChatGPT.exe","OpenAI.Codex_2p2nqsd0c76g0!App"),
   new App("Teams","ms-teams",@"%ProgramFiles%\WindowsApps\MSTeams_*__8wekyb3d8bbwe\ms-teams.exe","MSTeams_8wekyb3d8bbwe!MSTeams"),
   new App("Spotify","Spotify",@"%ProgramFiles%\WindowsApps\SpotifyAB.SpotifyMusic_*__zpdnekdrzrea0\Spotify.exe","SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify"),
   new App("Discord","Discord",@"%LocalAppData%\Discord\app-*\Discord.exe"),
   new App("Edge","msedge",@"%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe"),
   new App("Firefox","firefox",@"%ProgramFiles%\Mozilla Firefox\firefox.exe"),
   new App("Brave","brave",@"%ProgramFiles%\BraveSoftware\Brave-Browser\Application\brave.exe"),
   new App("Telegram","Telegram",@"%AppData%\Telegram Desktop\Telegram.exe"),
   new App("Slack","slack",@"%LocalAppData%\slack\app-*\slack.exe")
  };
  readonly HashSet<string> asked=new HashSet<string>();
  static T Read<T>(string file) where T:class,new(){
   if(!File.Exists(file))return new T();
   return Program.Json.Deserialize<T>(File.ReadAllText(file))??new T();
  }
  static void Save(string file,Record r){Program.Write(Path.GetDirectoryName(file),Path.GetFileName(file),Program.Json.Serialize(r));}
  static void Note(string text){try{File.AppendAllText(Root+"game-mode.log",DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"  "+text+Environment.NewLine);}catch{}}
  static HashSet<int> GpuUsers(){
   var users=new HashSet<int>();int valid=0;
   using(var query=new ManagementObjectSearcher("SELECT Name,DedicatedUsage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUProcessMemory"))
   using(var result=query.Get()){
    foreach(ManagementObject o in result)using(o){
     var m=Regex.Match(Convert.ToString(o["Name"]),@"^pid_(\d+)_");int id;
     if(m.Success&&Int32.TryParse(m.Groups[1].Value,out id)&&o["DedicatedUsage"]!=null){valid++;if(Convert.ToUInt64(o["DedicatedUsage"])>0)users.Add(id);}
    }
   }
   if(valid==0)throw new InvalidOperationException();return users;
  }
  static bool Eligible(Process p,App app){
   try{return p.SessionId==WindowsSession&&app.Match(p.MainModule.FileName);}catch{return false;}
  }
  static bool Visible(App a){
   bool found=false;foreach(var p in Process.GetProcessesByName(a.name))using(p)try{if(p.MainWindowHandle!=IntPtr.Zero&&Eligible(p,a))found=true;}catch{}
   return found;
  }
  static bool Reopen(App a){
   try{
    if(Visible(a))return true;
    string exe=a.id==""?a.Files():Environment.GetFolderPath(Environment.SpecialFolder.Windows)+@"\explorer.exe";
    if(exe=="")return false;
    string arg=a.id!=""?@"shell:AppsFolder\"+a.id:a.key=="Chrome"?"--restore-last-session":"";
    using(var p=Process.Start(new ProcessStartInfo(exe,arg){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)}))return p!=null;
   }catch{return false;}
  }
  int Close(Pref options,Record state,string file,HashSet<int> gpu){
   int count=0;
   foreach(var a in Apps){
    bool enabled;
    if(options.Selected==null||!options.Selected.TryGetValue(a.key,out enabled)||!enabled)continue;
    var procs=Process.GetProcessesByName(a.name);
    try{
     var paths=new HashSet<string>(CI);
     if(gpu!=null)foreach(var p in procs)try{if(gpu.Contains(p.Id)&&Eligible(p,a))paths.Add(p.MainModule.FileName);}catch{}
     foreach(var p in procs){
      string tag;
      try{
       if(p.MainWindowHandle==IntPtr.Zero||!Eligible(p,a)||gpu!=null&&!paths.Contains(p.MainModule.FileName))continue;
       tag=p.Id+"/"+p.MainWindowHandle;
      }catch{continue;}
      if(!asked.Add(tag))continue;
      bool added=!state.apps.Contains(a.key);
      if(added){state.apps.Add(a.key);Save(file,state);}
      bool ok=false;try{ok=p.CloseMainWindow();}catch{}
      if(ok){count++;Note("Requested normal close for "+a.key+".");}
      else if(added){state.apps.Remove(a.key);Save(file,state);}
     }
    }finally{foreach(var p in procs)p.Dispose();}
   }
   return count;
  }
  static bool RestoreAll(){
   var state=Read<Record>(Journal);var earlier=Read<Record>(Memory);
   if(state.apps==null||earlier.apps==null)throw new InvalidDataException();
   state.apps=Apps.Where(a=>state.apps.Contains(a.key)||earlier.apps.Contains(a.key)).Select(a=>a.key).ToList();
   if(File.Exists(Memory)){Save(Journal,state);File.Delete(Memory);}
   if(state.wifi!=""&&Wifi.Restore(state.wifi)){state.wifi="";Save(Journal,state);}
   foreach(var key in state.apps.ToArray()){
    if(Reopen(Apps.Single(a=>a.key==key))){state.apps.Remove(key);Save(Journal,state);}
   }
   bool done=state.apps.Count==0&&String.IsNullOrEmpty(state.wifi);
   if(done&&File.Exists(Journal))File.Delete(Journal);
   Note(done?"Restore complete.":"Some apps or Wi-Fi could not be restored. Use Restore now to retry.");return done;
  }
  static void Exclusive(Action action){
   using(var gate=new Mutex(false,AppLock)){
    try{if(!gate.WaitOne(30000))throw new IOException("Busy");}catch(AbandonedMutexException){}
    try{action();}finally{gate.ReleaseMutex();}
   }
  }
  static bool HasOwner(){try{using(var m=Mutex.OpenExisting(SessionLock))return true;}catch{return false;}}
  static void Status(string message){Program.Write(Data,"cleanup-status.txt",message);}
  void MemoryTask(string task){
   Exclusive(()=>{
    if(task=="Restore"){
     if(HasOwner()){Program.Write(Root,"restore.request","early");Status("Restore requested. The game will stay open.");}
     else Status(RestoreAll()?"Reopen requests sent.":"Restore is incomplete. Retry when Wi-Fi is available.");
     return;
    }
    if(File.Exists(Journal)&&!HasOwner()){Status("Use Restore now before another cleanup.");return;}
    HashSet<int> gpu=null;
    if(task=="Vram")try{gpu=GpuUsers();}catch{Status("Dedicated memory counters unavailable. Apps were left open.");return;}
    int n=Close(Read<Pref>(Root+"profiles.json"),Read<Record>(Memory),Memory,gpu);
    Status(n==0?"No eligible windows were found.":"Asked "+n+" window(s) to close. Check for save prompts.");
   });
  }
  static bool Title(string file,string command,string folder,string v,string l){
   if(String.IsNullOrEmpty(folder)||String.IsNullOrEmpty(file))return false;
   string game=Path.Combine(folder,"game_scarlett_master.exe");
   if(CI.Equals(file,game))return true;
   string runner=Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
   if(!Runners.Contains(runner)||runner=="vodka"&&!CI.Equals(file,Path.Combine(v,"vodka.exe"))||runner=="larp"&&!CI.Equals(file,Path.Combine(l,@"bin\larp.exe")))return false;
   var args=(command??"").Replace('/','\\').Replace(@"\\?\","");
   if(args.IndexOf("prepare-shaders",StringComparison.OrdinalIgnoreCase)>=0)return false;
   var expr="(?:^|\\s)\"?run\"?\\s+\"?"+Regex.Escape(runner=="xcl"?folder:game)+(runner=="xcl"?"\\\\?":"")+"\"?(?=\\s|$)";
   return Regex.IsMatch(args,expr,RegexOptions.IgnoreCase)&&(runner=="xcl"||Regex.IsMatch(args,@"(?:^|\s)""?--execute""?(?:\s|$)"));
  }
  static Process Find(Dictionary<string,string> paths,DateTime after,int americas){
   foreach(var name in Runners){
    Process chosen=null;
    foreach(var p in Process.GetProcessesByName(name)){
     try{
      if(chosen!=null||p.SessionId!=WindowsSession||p.StartTime.ToUniversalTime()<after)continue;
      using(var s=new ManagementObjectSearcher("SELECT CommandLine,ParentProcessId FROM Win32_Process WHERE ProcessId="+p.Id))
      using(var rows=s.Get())foreach(ManagementObject row in rows)using(row){
       string file=p.MainModule.FileName,command=Convert.ToString(row["CommandLine"]);
       bool child=americas>0&&Convert.ToInt32(row["ParentProcessId"])==americas;
       if(Title(file,command,paths["Game"],paths["V"],paths["L"]))chosen=p;
       else if(child&&name=="vodka"&&Title(file,command,paths["Game"],Path.GetDirectoryName(file),paths["L"]))chosen=p;
       else if(child&&name=="larp"&&Title(file,command,paths["Game"],paths["V"],Path.GetDirectoryName(Path.GetDirectoryName(file))))chosen=p;
       else if(child&&name=="victory"&&Regex.IsMatch(command,"\\splay\\s+\"?"+Regex.Escape(Path.Combine(paths["Game"],"game_scarlett_master.exe"))+"\"?(?=\\s|$)",RegexOptions.IgnoreCase))chosen=p;
      }
     }catch{}finally{if(chosen!=p)p.Dispose();}
    }
    if(chosen!=null)return chosen;
   }
   return null;
  }
  void Follow(Process p){
   var pref=Read<Pref>(Root+"profiles.json");var state=new Record{gameId=p.Id};
   var start=p.StartTime.ToUniversalTime();bool released=false,started=false;int samples=0;
   if(File.Exists(Journal))throw new IOException("Prior restore pending");
   Save(Journal,state);Note("Game detected. Native session started.");
   try{
    Program.Observe(p,()=>{
     if(File.Exists(Request)){
      released=true;Exclusive(()=>{RestoreAll();File.Delete(Request);Status("Restore requested for this drive.");});return;
     }
     if(released||!pref.Focus||p.HasExited||(DateTime.UtcNow-start).TotalSeconds<Math.Max(0,Math.Min(20,pref.Delay))||samples++%3!=0)return;
     Exclusive(()=>{
      if(p.HasExited||File.Exists(Request))return;
      Close(pref,state,Journal,null);
      if(!started&&pref.Offline){state.wifi=Wifi.Current();Save(Journal,state);}
      started=true;
      if(state.wifi!=""&&Wifi.Current()==state.wifi&&!p.HasExited)Wifi.Set(state.wifi,false);
     });
    });
   }finally{
    Exclusive(()=>{
     if(File.Exists(Journal)||File.Exists(Memory))RestoreAll();
     if(File.Exists(Request))File.Delete(Request);
    });
   }
  }
  static Process RunLarp(Dictionary<string,string> paths,Pref o){
   var dir=paths["L"];string bin=Path.Combine(dir,"bin"),game=Path.Combine(paths["Game"],"game_scarlett_master.exe");
   if(!File.Exists(game)||!CI.Equals(File.ReadLines(Path.Combine(dir,"game-dir.txt")).First().Trim().TrimEnd('\\'),paths["Game"]))throw new InvalidDataException();
   string ini=File.ReadAllText(Path.Combine(dir,"options.ini"));
   string fps=Regex.Match(ini,@"(?im)^\s*frame_rate\s*=\s*(30|40|60)\s*(?:[;#]|$)").Groups[1].Value;
   string budget=Regex.Match(ini,@"(?im)^\s*stream_budget\s*=\s*(default|[1-9]\d{0,6})\s*(?:[;#]|$)").Groups[1].Value;
   if(fps==""||budget==""||game.Contains("\""))throw new InvalidDataException();
   string args="run \""+game+"\" --execute"+(o.SeriesS?" --console series-s":"")+(budget=="default"?"":" --stream-budget "+budget)+" --"+(o.LCIntro?"":" -skipToIIS");
   var info=new ProcessStartInfo(Path.Combine(bin,"larp.exe"),args){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
   var env=info.EnvironmentVariables;
   foreach(var key in env.Keys.Cast<string>().Where(s=>s.StartsWith("LARP_",StringComparison.OrdinalIgnoreCase)).ToArray())env.Remove(key);
   env["LARP_CACHE_DIR"]=Path.Combine(dir,"cache");env["LARP_DATA_DIR"]=Path.Combine(dir,"data");env["LARP_FRAME_RATE"]=fps;
   env["LARP_DLSS_PATH"]=Path.Combine(bin,"dlss");env["LARP_FSR_PATH"]=Path.Combine(bin,"fsr");
   env["LARP_DS_TRIGGERS"]="1";env["LARP_PROMPTS"]="auto";env["LARP_TRAINER"]="1";
   var custom=Path.Combine(dir,"user.env");
   if(File.Exists(custom))foreach(string raw in File.ReadLines(custom)){
    var match=Regex.Match(raw,@"^\s*(LARP_[a-zA-Z0-9_]+)\s*=\s*(.*)$");if(match.Success)env[match.Groups[1].Value]=match.Groups[2].Value.Trim().Trim('"','\'');
   }
   if(o.Quiet)env["LARP_PERF_OVERLAY"]="0";
   var logs=Directory.CreateDirectory(Path.Combine(dir,"logs")).FullName;
   var writer=TextWriter.Synchronized(new StreamWriter(Path.Combine(logs,"play.log"),false,new UTF8Encoding(false)){AutoFlush=true});
   var target=new Process{StartInfo=info};
   DataReceivedEventHandler log=(s,e)=>{if(e.Data!=null)try{writer.WriteLine(e.Data);}catch{}};
   target.OutputDataReceived+=log;target.ErrorDataReceived+=log;
   target.Start();target.BeginOutputReadLine();target.BeginErrorReadLine();return target;
  }
  static void Check(bool ok,string what){if(!ok)throw new Exception(what);}
  static void Tests(){
   string game=@"C:\Fixtures\Title",v=@"C:\Fixtures\v",l=@"C:\Fixtures\l",exe=v+@"\vodka.exe",cmd="run \""+game+"\\game_scarlett_master.exe\" --execute";
   Check(Title(exe,cmd,game,v,l),"title");Check(!Title(exe,"prepare-shaders "+cmd,game,v,l),"shader");
   Check(!Title(@"C:\other\vodka.exe",cmd,game,v,l),"path");
   Check(!Title(exe,cmd.Replace("Title","Else"),game,v,l),"other");
   Check(Title(@"C:\xcl.exe","run \""+game+"\"",game,v,l),"xcl");
   Check(!Title(@"C:\explorer.exe",cmd,game,v,l),"unrelated");
   Check(Apps.Length==10&&Apps.All(a=>!a.Match(@"C:\other\chrome.exe")),"app allowlist");
   Check(!Apps[0].Match(@"C:\Chrome.exe")&&Apps[0].Match(Apps[0].file),"visible path");
   Check(!Wifi.Set("invalid",false),"wifi");
   Check(new Pref().Focus==false,"defaults");
   Program.Write(Path.Combine(Data,"QA"),"session-test.txt","Passed 10 native session checks.");
  }
  public static int Main(string[] args){
   try{
    CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
    var host=new SessionHost();
    if(args.Length==1&&args[0]=="--session-test"){Tests();return 0;}
    if(args.Length==2&&args[0]=="--memory"&&new[]{"Ram","Vram","Restore"}.Contains(args[1])){host.MemoryTask(args[1]);return 0;}
    if(args.Length!=2||args[0]!="--session")return Program.Main(args);
    bool acquired;
    using(var gate=new Mutex(true,SessionLock,out acquired)){
     if(!acquired||File.Exists(Journal))return 3;
     if(File.Exists(Request))File.Delete(Request);
     var paths=Read<Dictionary<string,string>>(Root+"paths.json");
     if(!paths.ContainsKey("Game")||!File.Exists(Path.Combine(paths["Game"],"game_scarlett_master.exe")))return 4;
     if(args[1]=="larp"){using(var p=RunLarp(paths,Read<Pref>(Root+"profiles.json")))host.Follow(p);return 0;}
     bool americas=args[1].StartsWith("americas-",StringComparison.Ordinal);
     int id;if(!Int32.TryParse(americas?args[1].Substring(9):args[1],out id)||id<0)return 2;
     DateTime since=DateTime.UtcNow.AddSeconds(-15),until=DateTime.UtcNow.AddMinutes(15);
     while(DateTime.UtcNow<until){
      if(File.Exists(Request)){File.Delete(Request);return 0;}
      using(var p=Find(paths,since,americas?id:0)){if(p!=null){host.Follow(p);return 0;}}
      if(id==0)return 0;
      try{using(var launch=Process.GetProcessById(id))if(launch.HasExited)throw new ArgumentException();}
      catch(ArgumentException){if(until>DateTime.UtcNow.AddSeconds(25))until=DateTime.UtcNow.AddSeconds(25);}
      Thread.Sleep(1400);
     }
    }
    return 0;
   }catch(Exception ex){
    Note("Native session ended. "+ex.GetType().Name+" "+ex.Message);
    try{Status("Session could not finish. Check local settings and use Restore now.");}catch{}return 1;
   }
  }
 }
}

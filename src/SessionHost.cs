using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;
using System.Globalization;

namespace KModeMonitor {
 // Capture only native WLAN station interfaces. Never switch airplane mode,
 // touch a Bluetooth adapter, change profile flags or request credentials.
 internal static class Wifi {
  const int Radio=4,Connection=7,On=1,Off=2;
  [DllImport("wlanapi.dll")] static extern uint WlanOpenHandle(uint v,IntPtr reserved,out uint version,out IntPtr h);
  [DllImport("wlanapi.dll")] static extern uint WlanCloseHandle(IntPtr h,IntPtr reserved);
  [DllImport("wlanapi.dll")] static extern uint WlanEnumInterfaces(IntPtr h,IntPtr reserved,out IntPtr data);
  [DllImport("wlanapi.dll")] static extern uint WlanQueryInterface(IntPtr h,ref Guid id,int op,IntPtr reserved,out int size,out IntPtr data,out int type);
  [DllImport("wlanapi.dll")] static extern uint WlanSetInterface(IntPtr h,ref Guid id,int op,int size,ref Phy radio,IntPtr reserved);
  [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr p);
  [DllImport("wlanapi.dll")] static extern uint WlanDisconnect(IntPtr h,ref Guid id,IntPtr reserved);
  [StructLayout(LayoutKind.Sequential)] struct Phy {public int index,software,hardware;}
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
  struct Connect {public int mode;public string profile;public IntPtr ssid,bss;public int kind;public uint flags;}
  [DllImport("wlanapi.dll")] static extern uint WlanConnect(IntPtr h,ref Guid id,ref Connect options,IntPtr reserved);

  internal sealed class Saved {
   public string adapter="",profile="";
   public int[] enabled=new int[0];
   public bool connected;
   internal bool Valid(){
    Guid g;
    return Guid.TryParseExact(adapter,"D",out g)&&g!=Guid.Empty&&profile!=null&&profile.Length<=255&&!profile.Any(Char.IsControl)
     &&enabled!=null&&enabled.Length<=64&&enabled.All(x=>x>=0&&x<64)&&enabled.Distinct().Count()==enabled.Length;
   }
  }
  static bool Call(Func<IntPtr,bool> f){
   try{
    uint version;IntPtr h;
    if(WlanOpenHandle(2,IntPtr.Zero,out version,out h)!=0)return false;
    try{return f(h);}finally{WlanCloseHandle(h,IntPtr.Zero);}
   }catch{return false;}
  }
  static Dictionary<Guid,bool> Adapters(IntPtr h){
   IntPtr p;var list=new Dictionary<Guid,bool>();
   if(WlanEnumInterfaces(h,IntPtr.Zero,out p)!=0)return list;
   try{
    // WLAN_INTERFACE_INFO is GUID, WCHAR[256], WLAN_INTERFACE_STATE.
    int count=Marshal.ReadInt32(p);
    if(count<0||count>64)return list;
    for(int i=0;i<count;i++){
     var entry=IntPtr.Add(p,8+i*532);
     var id=(Guid)Marshal.PtrToStructure(entry,typeof(Guid));
     int state=Marshal.ReadInt32(entry,528);
     if(state!=0&&state!=2)list[id]=state==1; // Exclude unavailable and ad-hoc hosts.
    }
   }finally{WlanFreeMemory(p);}
   return list;
  }
  static string Profile(IntPtr h,Guid id){
   IntPtr data;int size,type;
   if(WlanQueryInterface(h,ref id,Connection,IntPtr.Zero,out size,out data,out type)!=0)return "";
   try{
    if(size<520||Marshal.ReadInt32(data)!=1)return "";
    var name=Marshal.PtrToStringUni(IntPtr.Add(data,8),256).TrimEnd('\0');
    return name.Length>255||name.Any(Char.IsControl)?"":name;
   }finally{WlanFreeMemory(data);}
  }
  static Phy[] Read(IntPtr h,Guid id){
   IntPtr data;int size,type;
   if(WlanQueryInterface(h,ref id,Radio,IntPtr.Zero,out size,out data,out type)!=0)return new Phy[0];
   try{
    int count=size>=4?Marshal.ReadInt32(data):0;
    if(count<1||count>64||size<4+12*count)return new Phy[0];
    var all=new Phy[count];
    for(int i=0;i<count;i++)all[i]=(Phy)Marshal.PtrToStructure(IntPtr.Add(data,4+i*12),typeof(Phy));
    return all.Where(x=>x.index>=0&&x.index<64).ToArray();
   }finally{WlanFreeMemory(data);}
  }
  internal static List<Saved> Capture(){
   var radios=new List<Saved>();
   Call(h=>{
    foreach(var item in Adapters(h)){
     var radio=new Saved{adapter=item.Key.ToString("D"),connected=item.Value};
     radio.enabled=Read(h,item.Key).Where(p=>p.software==On&&p.hardware!=Off).Select(p=>p.index).Distinct().ToArray();
     if(item.Value)radio.profile=Profile(h,item.Key);
     if(radio.enabled.Length!=0||item.Value)radios.Add(radio);
    }
    return true;
   });
   return radios;
  }
  static bool Switch(IntPtr h,Guid id,Saved old,bool on){
   if(old.enabled.Length==0)return false;
   int wanted=on?On:Off;
   var phys=Read(h,id);
   bool changed=false;
   foreach(var phy in phys.Where(p=>old.enabled.Contains(p.index)&&p.software==(on?Off:On))){
    var update=new Phy{index=phy.index,software=wanted};
    if(WlanSetInterface(h,ref id,Radio,12,ref update,IntPtr.Zero)==0)changed=true;
   }
   if(changed){Thread.Sleep(250);phys=Read(h,id);}
   return old.enabled.All(i=>phys.Any(p=>p.index==i&&p.software==wanted));
  }
  internal static string Pause(List<Saved> radios){
   if(radios.Count==0)return "Wi-Fi already off or unavailable";
   bool fallback=false;
   bool ok=Call(h=>{
    bool all=true;var adapters=Adapters(h);
    foreach(var old in radios){
     if(!old.Valid()){all=false;continue;}
     var id=new Guid(old.adapter);
     if(!adapters.ContainsKey(id)){all=false;continue;}
     if(Switch(h,id,old,false))continue;
     // Some drivers reject radio changes. Only disconnect a connection
     // for which we can reapply the same saved network profile.
     fallback=true;
     if(old.profile==""){all=false;continue;}
     if(adapters[id]&&(Profile(h,id)!=old.profile||WlanDisconnect(h,ref id,IntPtr.Zero)!=0))all=false;
    }
    return all;
   });
   return !ok?"Could not turn off all Wi-Fi":fallback?"Wi-Fi disconnect only":"Wi-Fi off";
  }
  internal static bool Resume(Saved old){
   if(old==null||!old.Valid())return false;
   return Call(h=>{
    var id=new Guid(old.adapter);
    if(!Adapters(h).ContainsKey(id))return false;
    if(old.enabled.Length>0&&!Switch(h,id,old,true)){
     Thread.Sleep(650);if(!Switch(h,id,old,true))return false;
    }
    if(!old.connected)return true;
    for(int attempt=0;attempt<4;attempt++){
     bool up;
     if(Adapters(h).TryGetValue(id,out up)&&up)return true;
     if(attempt==3)break;
     if(old.profile!=""&&(attempt>0||old.enabled.Length==0)){
      var opt=new Connect{mode=0,profile=old.profile,kind=3};
      WlanConnect(h,ref id,ref opt,IntPtr.Zero);
     }
     Thread.Sleep(1400);
    }
    // If Windows did not expose the old profile, the radio is restored
    // but the user needs to reconnect from Quick Settings.
    return false;
   });
  }
  internal static Saved Legacy(string record){
   if(String.IsNullOrEmpty(record)||record.Length<38||record[36]!='|')return null;
   var old=new Saved{adapter=record.Substring(0,36),profile=record.Substring(37),connected=true};
   return old.Valid()?old:null;
  }
 }
 internal sealed class SessionHost {
  const string SessionLock=@"Local\GTAKMode.NativeSession.v32",AppLock=@"Local\GTA_K_Mode_Memory_v1";
  static readonly string Root=AppDomain.CurrentDomain.BaseDirectory,Data=Path.Combine(Root,"KMode");
  static readonly string Request=Root+"restore.request",Journal=Root+"restore.json",Memory=Path.Combine(Data,"cleanup.json");
  static readonly string Desk=Path.Combine(Data,"desk.json"),Activate=Path.Combine(Data,"activate.request"),Owner=Path.Combine(Data,"desk-owner.txt");
  static readonly App[] Apps=App.Apps;
  static readonly int WindowsSession=Process.GetCurrentProcess().SessionId;
  static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
  static readonly string[] Runners={"vodka","larp","victory","xcl","gta6rt","leila","game_scarlett_master"};
  internal class Pref {
   public bool Quiet=true,Focus=false,AutoClose=true,Offline=false,SeriesS=false,LCIntro=false;
   public int Delay=5;
   public Dictionary<string,bool> Selected=new Dictionary<string,bool>();
  }
  internal class Record{
   public List<string> apps=new List<string>();
   public string wifi="";
   public int gameId=0;
   public List<Wifi.Saved> radios=new List<Wifi.Saved>();
   public List<string> instances=new List<string>();
  }
  readonly HashSet<string> asked=new HashSet<string>();
  readonly string token=Guid.NewGuid().ToString("N");
  Pref pref;
  Record state;
  bool guarded,released;
  int gameId,closed;
  DateTime nextScan;
  string network="";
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
  // Only restore an emulator instance name, never an arbitrary command
  // line, Android app ID, user-supplied executable or script.
  static bool ValidInstance(string name){
   return !String.IsNullOrEmpty(name)&&Regex.IsMatch(name,@"\A[A-Za-z0-9_][A-Za-z0-9_-]{0,63}\z");
  }
  static string PlayerInstance(Process p){
   try{
    using(var query=new ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE ProcessId="+p.Id))
    using(var rows=query.Get())foreach(ManagementObject row in rows)using(row){
     var name=Regex.Match(Convert.ToString(row["CommandLine"]),@"(?:^|\s)--instance\s+""?([\w-]+)""?(?=\s|$)",RegexOptions.IgnoreCase).Groups[1].Value;
     if(ValidInstance(name))return name;
    }
   }catch{}
   return "";
  }
  static bool Visible(App a,string instance){
   bool found=false;
   foreach(var p in Process.GetProcessesByName(a.name))using(p)try{
    if(p.MainWindowHandle!=IntPtr.Zero&&Eligible(p,a)&&(instance==""||CI.Equals(PlayerInstance(p),instance)))found=true;
   }catch{}
   return found;
  }
  static bool Reopen(App a,string instance=""){
   try{
    if(instance!=""&&(a.key!="BlueStacks"||!ValidInstance(instance)))return false;
    if(Visible(a,instance))return true;
    string exe=a.id==""?a.Files():Environment.GetFolderPath(Environment.SpecialFolder.Windows)+@"\explorer.exe";
    if(exe=="")return false;
    string arg=a.id!=""?@"shell:AppsFolder\"+a.id:a.key=="Chrome"?"--restore-last-session":instance!=""?"--instance "+instance:"";
    using(var p=Process.Start(new ProcessStartInfo(exe,arg){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)}))return p!=null;
   }catch{return false;}
  }
  int Close(Pref options,Record record,string file,HashSet<int> gpu){
   int count=0;
   if(options.Selected==null||options.Selected.Count==0)return count;
   var selected=Apps.Where(a=>options.Selected.ContainsKey(a.key)&&options.Selected[a.key]).ToArray();
   if(selected.Length==0)return count;
   // One snapshot per pass rather than one expensive system enumeration
   // per app. Do not enumerate command lines for unrelated processes.
   var windows=App.Windows();var present=new HashSet<string>();
   var procs=Process.GetProcesses();
   try{
    var byName=procs.ToLookup(p=>{try{return p.ProcessName;}catch{return "";}},CI);
    foreach(var a in selected){
     if(File.Exists(Request))break;
     var matches=byName[a.name].Where(p=>Eligible(p,a)).ToArray();
     if(gpu!=null&&!matches.Any(p=>gpu.Contains(p.Id)))continue;
     foreach(var p in matches){
      List<IntPtr> handles;
      if(!windows.TryGetValue((uint)p.Id,out handles))continue;
      foreach(var handle in handles){
      string tag;
      try{
       if(p.HasExited||!a.CanClose(handle,(uint)p.Id))continue;
       tag=p.Id+"/"+handle+"/"+p.StartTime.ToUniversalTime().Ticks;
      }catch{continue;}
      present.Add(tag);
      if(!asked.Add(tag))continue;
      string instance=a.key=="BlueStacks"?PlayerInstance(p):"";
      bool added=!record.apps.Contains(a.key),player=instance!=""&&!record.instances.Contains(instance);
      if(added)record.apps.Add(a.key);
      if(player)record.instances.Add(instance);
      if(added||player)Save(file,record);
      bool ok=false;try{ok=!p.HasExited&&Eligible(p,a)&&a.RequestClose(handle,(uint)p.Id);}catch{}
      if(ok){count++;Note("Requested normal close for "+a.key+".");}
      else if(added||player){
       if(added)record.apps.Remove(a.key);
       if(player)record.instances.Remove(instance);
       Save(file,record);
      }
      }
     }
    }
    asked.IntersectWith(present);
   }finally{foreach(var p in procs)p.Dispose();}
   return count;
  }
  static bool RestoreWifi(Record saved){
   if(!String.IsNullOrEmpty(saved.wifi)){
    var legacy=Wifi.Legacy(saved.wifi);
    if(legacy!=null){saved.radios.Add(legacy);saved.wifi="";Save(Journal,saved);}
   }
   foreach(var r in saved.radios.ToArray())if(Wifi.Resume(r)){saved.radios.Remove(r);Save(Journal,saved);}
   return saved.radios.Count==0&&String.IsNullOrEmpty(saved.wifi);
  }
  static bool RestoreAll(){
   var saved=Read<Record>(Journal);var earlier=Read<Record>(Memory);
   if(saved.apps==null||earlier.apps==null||saved.radios==null||saved.instances==null||earlier.instances==null)throw new InvalidDataException();
   saved.apps=Apps.Where(a=>saved.apps.Contains(a.key)||earlier.apps.Contains(a.key)).Select(a=>a.key).ToList();
   saved.instances=saved.instances.Concat(earlier.instances).Where(ValidInstance).Distinct(CI).ToList();
   if(File.Exists(Memory)){Save(Journal,saved);File.Delete(Memory);}
   bool connected=RestoreWifi(saved);
   foreach(var key in saved.apps.ToArray()){
    var app=Apps.Single(a=>a.key==key);
    if(app.key=="BlueStacks"&&saved.instances.Count>0){
     foreach(string instance in saved.instances.ToArray())if(Reopen(app,instance)){
      saved.instances.Remove(instance);Save(Journal,saved);
     }
     if(saved.instances.Count!=0)continue;
    }else if(!Reopen(app))continue;
    saved.apps.Remove(key);Save(Journal,saved);
   }
   bool done=saved.apps.Count==0&&connected;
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
  static void Mode(string mode){Program.Write(Data,"desk-active.txt",mode);}
  static Pref Options(bool desk){return Read<Pref>(desk&&File.Exists(Desk)?Desk:Root+"profiles.json");}
  static bool Here(string token){
   return File.Exists(Owner)&&File.ReadAllText(Owner)==token;
  }
  static void Release(){
   Mode("restoring");Status("Restoring apps and Wi-Fi…");
   bool done=RestoreAll();
   Mode(done?"normal":"pending");
   Status(done?"Normal mode. Restore complete.":"Restore unfinished. Reconnect Wi-Fi or reopen apps, then retry.");
  }
  // A sleeping, session-only helper holds a handle to the monitor. It has
  // no startup entry, installation service, polling loop or UI. A forced
  // monitor exit leaves a matching ownership token to claim for recovery.
  void Watch(){
   if(guarded)return;
   using(var self=Process.GetCurrentProcess()){
    var info=new ProcessStartInfo(Path.Combine(Root,"KMonitor.exe"),"--guard "+self.Id+" "+self.StartTime.ToUniversalTime().Ticks+" "+token);
    info.UseShellExecute=false;info.CreateNoWindow=true;info.WorkingDirectory=Root;
    using(var p=Process.Start(info))if(p==null)throw new IOException("Recovery helper could not start.");
   }
   guarded=true;
  }
  static int Guard(string[] args){
   int id;long start;Guid key;
   if(!int.TryParse(args[1],out id)||id<=0||!long.TryParse(args[2],out start)||!Guid.TryParseExact(args[3],"N",out key)||!Here(args[3]))return 2;
   try{
    using(var parent=Process.GetProcessById(id)){
     if(parent.Id==Process.GetCurrentProcess().Id||parent.SessionId!=WindowsSession||
        parent.StartTime.ToUniversalTime().Ticks!=start||!CI.Equals(parent.MainModule.FileName,Path.Combine(Root,"KMonitor.exe")))return 2;
     parent.WaitForExit();
    }
   }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
   Exclusive(()=>{
    if(!Here(args[3])||HasOwner())return;
    Note("Interrupted session. Restoring prior state.");
    Release();File.Delete(Owner);
   });
   return 0;
  }
  void MemoryTask(string task){
   Exclusive(()=>{
    if(task=="Restore"){
     if(HasOwner()){
      if(!File.Exists(Owner)){Status("A different installation or startup is busy. Retry shortly.");return;}
      if(File.Exists(Activate))File.Delete(Activate);
      Program.Write(Root,"restore.request","early");Mode("restoring");Status("Restore requested. The game will stay open.");
     }else Release();
     return;
    }
    if(File.Exists(Journal)&&!HasOwner()){Status("Use Restore now before another cleanup.");return;}
    HashSet<int> gpu=null;
    if(task=="Vram")try{gpu=GpuUsers();}catch{Status("Dedicated memory counters unavailable. Apps were left open.");return;}
    int n=Close(Options(task=="DeskRam"),Read<Record>(Memory),Memory,gpu);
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
  static Process Find(Dictionary<string,string> paths,DateTime after,int americas,int exact=0){
   foreach(var name in Runners){
    if(exact>0&&name!="vodka")continue;
    Process chosen=null;
    foreach(var p in Process.GetProcessesByName(name)){
     try{
      if((exact>0&&p.Id!=exact)||chosen!=null||p.SessionId!=WindowsSession||p.StartTime.ToUniversalTime()<after)continue;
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
  void Begin(bool immediate){
   // Persist the original state before asking any window to close or
   // switching a radio. The same journal covers the wait and the game.
   if(state==null){
    if(File.Exists(Journal))throw new IOException("Prior restoration still pending");
    Watch();
    state=new Record{gameId=gameId};
    Save(Journal,state);
    asked.Clear();closed=0;
   }
   if(pref.Offline&&state.radios.Count==0){
    state.radios=Wifi.Capture();Save(Journal,state);
   }else if(!pref.Offline&&state.radios.Count>0)RestoreWifi(state);
   nextScan=DateTime.MinValue;
   network="";
   if(immediate)Scan();
   Mode(gameId==0?"waiting":"active");
  }
  void Scan(){
   if(state==null||DateTime.UtcNow<nextScan||File.Exists(Request))return;
   nextScan=DateTime.UtcNow.AddSeconds(5);
   int n=pref.AutoClose?Close(pref,state,Journal,null):0;closed+=n;
   string result=pref.Offline?Wifi.Pause(state.radios):"Network unchanged";
   if(result!=network||n!=0)Status("Game mode. "+result+". "+(!pref.AutoClose?"Apps left open.":closed==0?"No matching windows.":"Close requests sent to "+closed+" window(s)."));
   network=result;
  }
  bool RestoreRequested(){
   if(!File.Exists(Request))return false;
   released=true;state=null;asked.Clear();
   if(File.Exists(Activate))File.Delete(Activate);
   Release();File.Delete(Request);
   return true;
  }
  void ApplyRequest(bool force){
   pref=Options(true);
   if(force)pref.Focus=true;
   released=false;
   if(pref.Focus)Begin(true);
   else{
    if(state!=null){state=null;Release();}
    else Mode("normal");
   }
  }
  // Keep a small, local record. There is no desktop notification or
  // overlay, and the sampler runs on the existing session tick.
  sealed class Budget {
   int count,under;
   double available=Double.MaxValue,peak,background;
   bool partial;
   DateTime next;
   readonly string vodka,game;
   public Budget(){
    var paths=Read<Dictionary<string,string>>(Root+"paths.json");
    vodka=paths["V"];game=paths["Game"];
   }
   public void Tick(){
    if(DateTime.UtcNow<next)return;
    next=DateTime.UtcNow.AddSeconds(9);
    try{
     var s=Coast.DeskMemory.Read(vodka,game);
     if(!s.Valid)return;
     count++;if(s.UnderTarget)under++;
     partial|=s.Partial;peak=Math.Max(peak,s.GameGiB);
     available=Math.Min(available,s.AvailableGiB);
     background=Math.Max(background,s.BackgroundGiB);
    }catch{}
   }
   public void Finish(){
    if(count==0)return;
    try{
     var report=new[]{"GTA 6 Game Mode    /    VODKA    /    "+DateTime.Now.ToString("g"),
      "", "Lowest available RAM    "+available.ToString("0.00")+" GiB",
      "Peak VODKA and game RAM    "+peak.ToString("0.00")+" GiB",
      "Peak RAM outside the game    "+background.ToString("0.00")+" GiB",
      "Outside game below 8 GiB    "+under+" of "+count+" samples",
      "", "Includes startup and load screens. Samples are about 10 seconds apart.",
      "Game RAM counts private physical memory in the verified game and VODKA processes.",
      "Windows, shared memory and unrelated apps are counted outside the game.",
      partial?"Some process readings were unavailable. Treat this as an estimate.":""};
     Program.Write(Data,"Last game memory.txt",String.Join(Environment.NewLine,report));
    }catch{}
   }
  }
  void Follow(Process p,bool desk){
   gameId=p.Id;
   DateTime start=p.StartTime.ToUniversalTime();
   Exclusive(()=>{
    if(RestoreRequested()||p.HasExited)return;
    if(state!=null){state.gameId=gameId;Save(Journal,state);Mode("active");}
    else if(desk)ApplyRequest(false);
    else {pref=Options(false);Mode("normal");}
   });
   Note("Game detected. Native session started.");
   Budget budget=p.ProcessName.Equals("vodka",StringComparison.OrdinalIgnoreCase)?new Budget():null;
   try{Program.Observe(p,()=>{
    if(p.HasExited)return;
    if(budget!=null)budget.Tick();
    if(!File.Exists(Request)&&!File.Exists(Activate)){
     if(released||pref==null||!pref.Focus||DateTime.UtcNow<nextScan)return;
     if(!desk&&state==null&&(DateTime.UtcNow-start).TotalSeconds<Math.Max(0,Math.Min(20,pref.Delay)))return;
    }
    Exclusive(()=>{
     if(RestoreRequested()||p.HasExited)return;
     if(File.Exists(Activate)){
      string command=File.ReadAllText(Activate);File.Delete(Activate);
      if(command=="activate"||command=="desk-"+gameId)ApplyRequest(command=="activate");
     }
     if(released||pref==null||!pref.Focus)return;
     if(state==null)Begin(true);else Scan();
    });
   },desk);}finally{if(budget!=null)budget.Finish();}
  }
  static bool PathsOk(Dictionary<string,string> paths){
   return paths.ContainsKey("Game")&&paths.ContainsKey("V")&&paths.ContainsKey("L")&&
    !String.IsNullOrEmpty(paths["Game"])&&File.Exists(Path.Combine(paths["Game"],"game_scarlett_master.exe"));
  }
  int Direct(Dictionary<string,string> paths,int id){
   // The dashboard owns the actual vodka.exe, not an arbitrary process
   // name. Refuse a stale/mismatched PID before changing the desktop.
   using(var p=Find(paths,DateTime.MinValue,0,id)){
    if(p==null||p.HasExited){Status("VODKA did not start this game. Desktop kept normal.");return 4;}
    if(state!=null)Exclusive(()=>{if(!RestoreRequested())ApplyRequest(false);});
    if(!released)Follow(p,true);
   }
   return 0;
  }
  // A diagnostic drive is separate from normal Game Mode. Never read the
  // saved close list for this session. Check the WLAN state before handoff.
  int OfflineDrive(Dictionary<string,string> paths){
   if(File.Exists(Memory)||File.Exists(Journal))return 3;
   var before=Wifi.Capture();
   if(before.Any(r=>r.connected&&String.IsNullOrWhiteSpace(r.profile))){
    Status("The current Wi-Fi profile cannot be restored automatically.");return 4;
   }
   pref=new Pref{Focus=true,AutoClose=false,Offline=true};
   Exclusive(()=>Begin(true));
   for(int i=0;i<12&&Wifi.Capture().Any(r=>r.connected);i++)Thread.Sleep(200);
   if(Wifi.Capture().Any(r=>r.connected)||network.StartsWith("Could not",StringComparison.Ordinal))return 4;
   using(var limit=new Timer(_=>{
    try{Exclusive(()=>{if(state!=null&&!released){released=true;state=null;Release();}});}catch{Note("Timed restoration needs another attempt.");}
   },null,180000,Timeout.Infinite)){
    Mode("offline-test");
    var started=Stopwatch.StartNew();
    while(started.Elapsed.TotalSeconds<20&&!released){
     int pid=0;
     Exclusive(()=>{
      if(RestoreRequested()||!File.Exists(Activate))return;
      var next=File.ReadAllText(Activate);File.Delete(Activate);
      if(next.StartsWith("desk-",StringComparison.Ordinal))int.TryParse(next.Substring(5),out pid);
     });
     if(pid>0){
      using(var p=Find(paths,DateTime.MinValue,0,pid)){
       if(p==null||p.HasExited)return 4;
       Follow(p,true);
      }
      return 0;
     }
     Thread.Sleep(120);
    }
   }
   return 4;
  }
  int Run(string command,int id){
   var paths=Read<Dictionary<string,string>>(Root+"paths.json");
   if(!PathsOk(paths)){Status("Choose the game folder first.");return 4;}
   if(command=="offline-test")return OfflineDrive(paths);
   if(command=="larp"){using(var p=RunLarp(paths,Options(false)))Follow(p,false);return 0;}
   if(command.StartsWith("desk-",StringComparison.Ordinal))return Direct(paths,id);
   bool waiting=command=="activate",americas=command.StartsWith("americas-",StringComparison.Ordinal);
   DateTime since=waiting?DateTime.MinValue:DateTime.UtcNow.AddSeconds(-15),until=DateTime.UtcNow.AddMinutes(15);
   if(waiting)Exclusive(()=>{if(!RestoreRequested())ApplyRequest(true);});
   while(DateTime.UtcNow<until&&!released){
    int handoff=0;
    if(File.Exists(Request)||File.Exists(Activate)||(state!=null&&DateTime.UtcNow>=nextScan)){
     Exclusive(()=>{
      if(RestoreRequested())return;
      if(File.Exists(Activate)){
       var signal=File.ReadAllText(Activate);File.Delete(Activate);
       if(signal.StartsWith("desk-",StringComparison.Ordinal))Int32.TryParse(signal.Substring(5),out handoff);
       else if(signal=="activate")ApplyRequest(true);
      }
      if(handoff==0)Scan();
     });
    }
    if(released)return 0;
    if(handoff>0)return Direct(paths,handoff);
    using(var p=Find(paths,since,americas?id:0)){
     if(p!=null){Follow(p,false);return 0;}
    }
    if(!waiting){
     if(id==0)return 0;
     try{using(var launch=Process.GetProcessById(id))if(launch.HasExited)throw new ArgumentException();}
     catch(ArgumentException){if(until>DateTime.UtcNow.AddSeconds(75))until=DateTime.UtcNow.AddSeconds(75);}
    }
    Thread.Sleep(1100);
   }
   if(!released)Note("No matching title after the launch wait. Restoring desktop.");
   return 0;
  }
  int Session(string command){
   bool request=command=="activate",direct=command.StartsWith("desk-",StringComparison.Ordinal);
   int id=0;
   if(!request&&command!="larp"&&command!="offline-test"){
    var number=direct?command.Substring(5):command.StartsWith("americas-",StringComparison.Ordinal)?command.Substring(9):command;
    if(!Int32.TryParse(number,NumberStyles.None,CultureInfo.InvariantCulture,out id)||id<0||(direct&&id==0))return 2;
   }
   bool acquired;
   using(var gate=new Mutex(true,SessionLock,out acquired)){
    if(!acquired){
     if(!request&&!direct)return 3;
     bool sent=false;
     Exclusive(()=>{
      if(!File.Exists(Owner)||File.Exists(Request))return;
      Program.Write(Data,"activate.request",command);sent=true;
     });
     return sent?0:3;
    }
    bool ready=false;
    Exclusive(()=>{
     if(command=="offline-test"&&(File.Exists(Memory)||File.Exists(Journal)))return;
     if(File.Exists(Journal)){Release();if(File.Exists(Journal))return;}
     if(File.Exists(Request))File.Delete(Request);
     if(File.Exists(Activate))File.Delete(Activate);
     Program.Write(Data,"desk-owner.txt",token);
     Mode("normal");ready=true;
    });
    if(!ready)return 3;
    try{return Run(command,id);}
    finally{
     Exclusive(()=>{
      if(File.Exists(Journal)||File.Exists(Memory))Release();
      else Mode("normal");
      if(File.Exists(Request))File.Delete(Request);
      if(File.Exists(Activate))File.Delete(Activate);
      if(Here(token))File.Delete(Owner);
     });
    }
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
   Check(Apps.Length>=20&&Apps.All(a=>!a.Match(@"C:\other\chrome.exe")),"app allowlist");
   Check(!Apps[0].Match(@"C:\Chrome.exe")&&Apps[0].Match(Apps[0].file),"visible path");
   Check(Apps.Select(a=>a.key).Distinct(CI).Count()==Apps.Length,"unique cleanup keys");
   foreach(string key in new[]{"Chrome","ChatGPT","BlueStacks","BlueStacks Sound","qBittorrent","Antigravity","VS Code","Grok Bot"})
    Check(Apps.Any(a=>a.key==key),"desk key "+key);
   Check(Apps.All(a=>!Runners.Contains(a.name.ToLowerInvariant())&&!a.Match(exe)),"protect game");
   var tray=Apps.Single(a=>a.key=="Grok Bot");
   Check(tray.KnownTray("Chrome_WidgetWin_1","Grok Bot")&&!tray.KnownTray("#32770","Grok Bot")&&
    !tray.KnownTray("Chrome_WidgetWin_1","Save as")&&!Apps[0].KnownTray("Chrome_WidgetWin_1","Grok Bot"),"tray limits");
   Check(ValidInstance("Pie64")&&!ValidInstance("Pie64 --extra")&&!ValidInstance(".."),"emulator launch arguments");
   var radio=new Wifi.Saved{adapter=Guid.NewGuid().ToString("D"),enabled=new[]{0,3}};
   Check(radio.Valid()&&Wifi.Legacy(radio.adapter+"|test")!=null&&Wifi.Legacy("invalid")==null,"Wi-Fi backup");
   radio.enabled=new[]{-1};Check(!radio.Valid(),"radio bounds");
   Check(new Pref().Focus==false&&!new Pref().Offline,"safe defaults");
   Program.Write(Path.Combine(Data,"QA"),"session-test.txt","Passed native session, desk catalog and radio backup checks.");
  }
  public static int Main(string[] args){
   try{
    CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
    var host=new SessionHost();
    if(args.Length==1&&args[0]=="--session-test"){Tests();return 0;}
    if(args.Length==4&&args[0]=="--guard")return Guard(args);
    if(args.Length==2&&args[0]=="--memory"){
     if(args[1]=="Activate")return host.Session("activate");
     if(new[]{"Ram","Vram","Restore","DeskRam"}.Contains(args[1])){host.MemoryTask(args[1]);return 0;}
     return 2;
    }
    if(args.Length==2&&args[0]=="--session")return host.Session(args[1]);
    return Program.Main(args);
   }catch(Exception ex){
    Note("Native session ended. "+ex.GetType().Name+" "+ex.Message);
    try{if(File.Exists(Journal))Mode("pending");Status("Session could not finish. Check local settings and use Restore now.");}catch{}return 1;
   }
  }
 }
}

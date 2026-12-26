using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using KModeMonitor;

namespace Coast {
 // A single read-only dashboard snapshot. GPU, logs and gameplay counters
 // remain in Telemetry. No WMI queries, working-set trimming or polling thread.
 internal static class DeskMemory {
  const double GiB=1073741824.0, MiB=1048576.0;
  internal sealed class Group {
   public string Key,Name;
   public int Count;
   public double MiB;
   internal bool visible;
  }
  internal sealed class Snapshot {
   public double TotalGiB,AvailableGiB,UsedGiB,GameGiB,BackgroundGiB,OptionalGiB,OtherGiB;
   public bool Valid,Partial;
   public bool UnderTarget { get {return Valid&&BackgroundGiB<8.0;} }
   public Group[] Optional=new Group[0],Hidden=new Group[0];
  }
  [StructLayout(LayoutKind.Sequential)]
  struct Physical {
   internal uint size,load;
   internal ulong total,available,commit,freeCommit,address,freeAddress,reserved;
  }
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
  struct ProcessEntry {
   internal uint size,usage,pid;
   internal UIntPtr heap;
   internal uint module,threads,parent;
   internal int priority;
   internal uint flags;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] internal string exe;
  }
  // PROCESS_MEMORY_COUNTERS_EX2. PrivateUsage is committed virtual memory,
  // not resident RAM. Only PrivateWorkingSetSize belongs in the estimate.
  [StructLayout(LayoutKind.Sequential)]
  struct Counters {
   internal uint size,faults;
   internal UIntPtr peakResident,resident,peakPaged,paged,peakPool,pool,pageFile,peakPageFile,commit,privateResident;
   internal ulong sharedCommit;
  }
  [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Physical memory);
  [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint pid);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool Process32FirstW(IntPtr list,ref ProcessEntry process);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool Process32NextW(IntPtr list,ref ProcessEntry process);
  [DllImport("kernel32.dll")] static extern bool ProcessIdToSessionId(uint pid,out uint session);
  [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
  [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
  [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr handle,uint flags,StringBuilder path,ref uint length);
  [DllImport("kernel32.dll")] static extern bool K32GetProcessMemoryInfo(IntPtr handle,ref Counters info,uint size);


  static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
  static readonly ILookup<string,App> Catalog=App.Apps.ToLookup(a=>a.name+".exe",CI);
  static readonly uint CounterSize=(uint)Marshal.SizeOf(typeof(Counters));
  static string Root(string folder){
   if(String.IsNullOrWhiteSpace(folder)||!Path.IsPathRooted(folder))return "";
   return Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar);
  }
  internal static bool GameFile(string path,string vodka,string game){
   if(String.IsNullOrEmpty(path))return false;
   return (!String.IsNullOrEmpty(vodka)&&(CI.Equals(path,vodka+@"\vodka.exe")||CI.Equals(path,vodka+@"\vodka-launcher.exe")))||
    (!String.IsNullOrEmpty(game)&&(CI.Equals(path,game+@"\game_scarlett_master.exe")||CI.Equals(path,game+@"\game\game_scarlett_master.exe")));
  }
  static void Visit(ProcessEntry process,uint session,string vodka,string game,Dictionary<uint,List<IntPtr>> windows,
                    Dictionary<string,Group> groups,Snapshot sample){
   string exe=process.exe;
   if(!Catalog.Contains(exe)&&!CI.Equals(exe,"vodka.exe")&&!CI.Equals(exe,"vodka-launcher.exe")&&
      !CI.Equals(exe,"game_scarlett_master.exe"))return;
   uint owner;
   if(!ProcessIdToSessionId(process.pid,out owner)){sample.Partial=true;return;}
   if(owner!=session)return;
   IntPtr h=OpenProcess(0x1000,false,process.pid); // PROCESS_QUERY_LIMITED_INFORMATION
   if(h==IntPtr.Zero){sample.Partial=true;return;}
   try{
    var path=new StringBuilder(1024);uint size=(uint)path.Capacity;
    if(!QueryFullProcessImageNameW(h,0,path,ref size)){sample.Partial=true;return;}
    string full=path.ToString();
    bool playing=GameFile(full,vodka,game);
    App match=playing?null:Catalog[exe].FirstOrDefault(a=>a.Match(full));
    if(!playing&&match==null)return;
    // Older Windows versions can return only the shorter EX structure.
    // An unknown private set stays in background RAM, never a fabricated credit.
    var usage=new Counters{size=CounterSize,privateResident=new UIntPtr(UInt32.MaxValue)};
    if(!K32GetProcessMemoryInfo(h,ref usage,CounterSize)||usage.size!=CounterSize||
       usage.privateResident.ToUInt64()==UInt32.MaxValue||usage.privateResident.ToUInt64()>usage.resident.ToUInt64()){
     sample.Partial=true;return;
    }
    ulong bytes=usage.privateResident.ToUInt64();
    if(playing){sample.GameGiB+=bytes/GiB;return;}
    Group group;
    if(!groups.TryGetValue(full,out group))groups[full]=group=new Group{Key=match.key,Name=match.label};
    group.Count++;group.MiB+=bytes/MiB;List<IntPtr> list;
    if(windows.TryGetValue(process.pid,out list))group.visible|=list.Any(w=>match.CanClose(w,process.pid));
   }finally{CloseHandle(h);}
  }
  static void Inspect(string vodka,string game,Snapshot sample){
   uint session;
   if(!ProcessIdToSessionId(GetCurrentProcessId(),out session)){sample.Partial=true;return;}
   var visible=App.Windows();
   var groups=new Dictionary<string,Group>(CI);
   IntPtr list=CreateToolhelp32Snapshot(2,0); // TH32CS_SNAPPROCESS
   if(list==new IntPtr(-1)){sample.Partial=true;return;}
   try{
    var item=new ProcessEntry{size=(uint)Marshal.SizeOf(typeof(ProcessEntry))};
    bool found=Process32FirstW(list,ref item);
    while(found){
     Visit(item,session,vodka,game,visible,groups,sample);
     found=Process32NextW(list,ref item);
    }
    if(Marshal.GetLastWin32Error()!=18)sample.Partial=true; // ERROR_NO_MORE_FILES
   }finally{CloseHandle(list);}
   // Count helpers only when their exact executable has a window
   // qualifying for a normal close. Closing it may leave helper processes alive.
   sample.Optional=groups.Values.Where(g=>g.visible).GroupBy(g=>g.Key,CI)
    .Select(g=>new Group{Key=g.Key,Name=g.First().Name,Count=g.Sum(x=>x.Count),MiB=g.Sum(x=>x.MiB)})
    .OrderByDescending(g=>g.MiB).ThenBy(g=>g.Name,CI).ToArray();
   sample.Hidden=groups.Values.Where(g=>!g.visible).OrderByDescending(g=>g.MiB).ToArray();
   sample.OptionalGiB=sample.Optional.Sum(g=>g.MiB)/1024.0;
  }
  internal static Snapshot Read(string vodkaFolder,string gameFolder){
   var sample=new Snapshot();
   var physical=new Physical{size=(uint)Marshal.SizeOf(typeof(Physical))};
   if(!GlobalMemoryStatusEx(ref physical)||physical.total==0||physical.available>physical.total)return sample;
   sample.Valid=true;
   sample.TotalGiB=physical.total/GiB;
   sample.AvailableGiB=physical.available/GiB;
   sample.UsedGiB=sample.TotalGiB-sample.AvailableGiB;
   try{Inspect(Root(vodkaFolder),Root(gameFolder),sample);}
   catch{sample.Partial=true;}
   // The OS and individual process counters are not collected atomically.
   if(sample.GameGiB>sample.UsedGiB){sample.GameGiB=0;sample.Partial=true;}
   sample.BackgroundGiB=sample.UsedGiB-sample.GameGiB;
   sample.OtherGiB=Math.Max(0,sample.BackgroundGiB-sample.OptionalGiB);
   return sample;
  }
 }
}

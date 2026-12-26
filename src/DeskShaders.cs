using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Coast {
 // Read an existing local VODKA log without starting the runtime. A cache miss
 // means VODKA had work to do, not that the cached shaders are corrupt.
 internal static class DeskShaders {
  internal sealed class Report {
   public string Headline="No shader checkpoint",Detail="Play once to record shader statistics.",
    Cache="No counters recorded",LastRun="No recent log",BlockReason="";
   public bool CanPrepare,Warning,Success,LowMemory;
   public long Hits,Misses,Failures,Damaged;
   public string NeuralState="Unconfirmed",GenerationState="Unconfirmed";
   internal bool measured,error;
  }
  const string PrepLock=@"Local\GTAKMode.ShaderPreparation",SessionLock=@"Local\GTAKMode.NativeSession.v32",
   UpdateLock=@"Local\GTAKMode.LauncherUpdates";
  static int working;
  static bool Present(string name){
   try{using(var gate=Mutex.OpenExisting(name))return true;}
   catch(WaitHandleCannotBeOpenedException){return false;}
   catch(UnauthorizedAccessException){return true;}
  }
  internal static bool Busy{get{return Volatile.Read(ref working)!=0||Present(PrepLock);}}
  static readonly Regex Counts=new Regex(@"\b(shader_hits|shader_misses|shader_store_failures|damaged|write_failed)=(\d{1,15})\b",
   RegexOptions.CultureInvariant);
  static void InspectLine(Report r,string line){
   // A detected DLL, a successful capability probe and a created feature are not proof of evaluation.
   if(line.Contains("frame generation by DLSS at the start")){
    var started=Regex.Match(line,@"\(([234])x\)");
    if(started.Success)r.GenerationState=started.Groups[1].Value+"× requested";
   }
   if(line.Contains("DLSS neural rendering:")){
    if(line.Contains("the first frame was evaluated"))r.NeuralState="Evaluated";
    else if(line.Contains("Previous NR session was interrupted"))r.NeuralState="Paused after interruption";
    else if(line.Contains("openNR paused"))r.NeuralState="Paused by MFG";
    else if(line.Contains("paused for GPU memory"))r.NeuralState="Paused for VRAM";
    else if(line.Contains("resuming with fresh guides"))r.NeuralState="Resuming";
    else if(line.Contains("direct load failed")||line.Contains("refused an evaluation")||line.Contains("off for the rest"))r.NeuralState="Unavailable";
    else if(line.Contains("off;"))r.NeuralState="Off";
   }
   if(line.Contains("DLSS frame generation:")){
    var m=Regex.Match(line,@"DLSS frame generation: on, .*?\(([234])x\)");
    if(m.Success)r.GenerationState=m.Groups[1].Value+"× enabled";
    else if(line.Contains("DLSS frame generation: off"))r.GenerationState="Off";
    else if(line.Contains("DLSS frame generation: running status=0x0")){
     var actual=Regex.Match(line,@"\bpresented_each=([234])\b");
     if(actual.Success)r.GenerationState=actual.Groups[1].Value+"× presented";
     else if(Regex.IsMatch(line,@"\bpresented_each=1\b"))r.GenerationState="1× presented";
     else if(r.GenerationState=="Unconfirmed")r.GenerationState="Running";
    }
   }
   if(line.IndexOf("throttling bulk compile",StringComparison.OrdinalIgnoreCase)>=0||
      line.IndexOf("low Windows memory headroom",StringComparison.OrdinalIgnoreCase)>=0)r.LowMemory=true;
   if(line.IndexOf("shader_hits=",StringComparison.Ordinal)>=0){
    long hits=-1,misses=-1,errors=0,damaged=0;
    foreach(Match m in Counts.Matches(line)){
     long n=long.Parse(m.Groups[2].Value,CultureInfo.InvariantCulture);
     switch(m.Groups[1].Value){
      case "shader_hits": hits=n;break;
      case "shader_misses": misses=n;break;
      case "damaged": damaged=n;break;
      default: errors+=n;break;
     }
    }
    // VODKA reports cumulative counters at several checkpoints in a run.
    if(hits>=0&&misses>=0){
     r.Hits=hits;r.Misses=misses;r.Failures=Math.Max(r.Failures,errors);r.Damaged=Math.Max(r.Damaged,damaged);r.measured=true;
    }
   }
   if((line.IndexOf("ERROR ",StringComparison.Ordinal)>=0||line.IndexOf("FATAL ",StringComparison.Ordinal)>=0)&&
      (line.IndexOf("shader",StringComparison.OrdinalIgnoreCase)>=0||line.IndexOf("pipeline",StringComparison.OrdinalIgnoreCase)>=0))
    r.error=true;
  }
  static string Units(long n,string word){
   return n.ToString("N0",CultureInfo.InvariantCulture)+" "+word+(n==1?"":word=="miss"?"es":"s");
  }
  static void Describe(Report r){
   if(r.measured)r.Cache=Units(r.Hits,"hit")+" · "+Units(r.Misses,"miss")+" · "+Units(r.Failures,"write error")+" · "+r.Damaged+" damaged";
   if(r.error||r.Failures>0||r.Damaged>0){
    r.Warning=true;r.Headline=r.error?"Shader or pipeline error":"Cache needs attention";
    r.Detail=r.Failures>0?"Check free space and write access to the cache folder. Try Balanced preparation after closing the game.":
      "Try Balanced preparation with the game closed. If the issue returns, review VODKA’s log.";
   }else if(r.LowMemory){
    r.Warning=true;r.Headline="Low RAM slowed compilation";
    r.Detail="VODKA reduced its compiler workload. Close unused apps before preparing shaders. Keep the existing cache.";
   }else if(r.measured){
    r.Headline=r.Hits>0?"Shader cache reused":"Shaders compiled on demand";
    r.Detail="No cache errors in this checkpoint. New scenes or settings may still trigger compilation.";
   }
  }
  static Report FromLog(string file,bool direct){
   var r=new Report();
   if(String.IsNullOrEmpty(file)||!File.Exists(file))return r;
   using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,65536,FileOptions.SequentialScan)){
    r.LastRun=File.GetLastWriteTime(file).ToString("dd MMM yyyy HH:mm",CultureInfo.InvariantCulture)+
     (direct?" · Game Mode log":" · VODKA log");
    long size=stream.Length;
    // Older launcher logs rotate. Keep at most 64 MiB of I/O and 16 KiB
    // per line. A direct log starts fresh each run, so prefer its beginning.
    const int limit=64*1024*1024;
    if(!direct&&size>limit)stream.Position=size-limit;
    long remaining=Math.Min(limit,size);
    var data=new byte[65536];string partial="";
    while(remaining>0){
     int read=stream.Read(data,0,(int)Math.Min(data.Length,remaining));if(read<=0)break;
     remaining-=read;
     string block=partial+Encoding.UTF8.GetString(data,0,read);int pos=0,end;
     while(pos<block.Length&&((end=block.IndexOf('\n',pos))>=0||remaining==0)){
      if(end<0)end=block.Length;
      if(end-pos<=16384){
       string line=block.Substring(pos,end-pos);pos=end+1;
       if(line.StartsWith("[launcher] Play ",StringComparison.Ordinal)&&!line.StartsWith("[launcher] Play finished",StringComparison.Ordinal))
        r=new Report{LastRun=r.LastRun};
       else if(line.Contains("frame generation by DLSS at the start")||line.Contains("DLSS neural rendering:")||line.Contains("DLSS frame generation:")||line.IndexOf("shader_hits=",StringComparison.Ordinal)>=0||line.Contains("WARN")||line.Contains("ERROR")||line.Contains("FATAL")||line.Contains("throttling bulk compile"))
        InspectLine(r,line);
      }else pos=end+1;
     }
     partial=pos<block.Length&&block.Length-pos<=16384?block.Substring(pos):"";
    }
   }
   Describe(r);return r;
  }
  internal static Report ReadLogs(string official,string direct){
   try{
    bool useDirect=File.Exists(direct)&&new FileInfo(direct).Length>0&&
      (!File.Exists(official)||File.GetLastWriteTimeUtc(direct)>=File.GetLastWriteTimeUtc(official));
    return FromLog(useDirect?direct:official,useDirect);
   }catch(IOException){return Error("Log is busy","Refresh after VODKA has finished writing its log.");}
   catch(UnauthorizedAccessException){return Error("Log unavailable","Check the VODKA folder in Game files.");}
  }
  static Report Error(string title,string detail){
   return new Report{Headline=title,Detail=detail,BlockReason=detail,Warning=true};
  }
  static Report Latest(){return ReadLogs(Integrations.VLog,Path.Combine(Sync.Root,@"KMode\DeskRuntime.log"));}
  static void AppendPipelineCount(Report r,ProcessStartInfo request){
   try{
    string path=Path.Combine(request.EnvironmentVariables["LARP_CACHE_DIR"],"pipelines","drawn-pipelines.txt");
    if(!File.Exists(path)||new FileInfo(path).Length>4*1024*1024)return;
    var entries=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var valid=new Regex("^[0-9a-fA-F]{32}$",RegexOptions.CultureInvariant);
    foreach(string row in File.ReadLines(path))if(valid.IsMatch(row))entries.Add(row);
    if(entries.Count>0)r.Cache+=" · "+entries.Count.ToString("N0",CultureInfo.InvariantCulture)+" pipeline records";
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  internal static Task<Report> ReadAsync(){
   return Task.Run(()=>{
    var r=Latest();r.BlockReason=Blocked(false,r);r.CanPrepare=r.BlockReason.Length==0;return r;
   });
  }

  static string Blocked(bool ownsGates,Report report=null){
   if(!ownsGates&&Busy)return "Shader preparation is already running.";
   if(Integrations.Installing||!ownsGates&&Present(UpdateLock))return "Wait for the launcher update to finish.";
   if(!ownsGates&&Sync.Armed()||Sync.InGame())return "Finish the current game or session before preparing shaders.";
   string problem=DeskPlan.Check();
   if(problem!="")return problem;
   if(Sync.Running(Sync.Targets[0]))return "Close VODKA’s launcher before preparing shaders.";
   if(Sync.Running(DeskPlan.Title))return "Close GTA 6 before preparing shaders.";
   try{var request=BuildRequest(false);if(report!=null)AppendPipelineCount(report,request);}
   catch(Exception){return "Check VODKA’s game, data and cache folders in Game files.";}
   return "";
  }
  static string LocalFolder(string value){
   if(String.IsNullOrWhiteSpace(value)||!Regex.IsMatch(value,@"^[A-Za-z]:[\\/]")||
      value.IndexOfAny(new[]{'"','\r','\n','\0'})>=0||value.IndexOf(':',2)>=0)
    throw new InvalidDataException("Choose an existing local folder.");
   string path=Path.GetFullPath(value).TrimEnd('\\','/');
   if(path.Length<=3||!Directory.Exists(path))throw new DirectoryNotFoundException();
   return path;
  }
  internal static ProcessStartInfo BuildRequest(bool full){
   Official.CheckGame();
   var config=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(Integrations.VConfig));
   var paths=(Dictionary<string,object>)config["paths"];
   string root=LocalFolder(Sync.V),game=LocalFolder(Integrations.GameDir),data=LocalFolder(Integrations.VData);
   object raw;paths.TryGetValue("cacheDir",out raw);
   if(raw!=null&&!(raw is string))throw new InvalidDataException("Check the cache folder in VODKA.");
   string cache=raw as string;
   if(String.IsNullOrWhiteSpace(cache)){
    cache=Path.Combine(root,"cache");
    if(!Directory.Exists(cache))cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"larp\cache");
   }
   cache=LocalFolder(cache);
   if(!File.Exists(Path.Combine(game,"game_scarlett_master.exe"))||!File.Exists(Path.Combine(root,"vodka.exe")))
    throw new FileNotFoundException("Check VODKA and GTA 6 in Game files.");
   // The preparation subcommand accepts the game folder, not the title
   // executable. Mode is an enum-like choice, never a user argument.
   var info=new ProcessStartInfo(Path.Combine(root,"vodka.exe"),
    "prepare-shaders \""+game+"\" --prepare-mode "+(full?"full":"balanced")){
     UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=root,
     RedirectStandardOutput=true,RedirectStandardError=true
   };
   var env=info.EnvironmentVariables;
   env["LARP_DATA_DIR"]=data;env["LARP_CACHE_DIR"]=cache;env["LARP_GAME_DIR"]=game;
   env.Remove("LARP_NR_DIRECT_LEGACY");env.Remove("LARP_MFG_UNLOCKER");env.Remove("LARP_DLSS_INT8_FG");
   foreach(var entry in new Dictionary<string,string>{{"DLSS_PATH","dlss"},{"STREAMLINE_DIR","streamline"},{"FSR_PATH","fsr"}}){
    string folder=Path.Combine(root,entry.Value);
    if(Directory.Exists(folder))env["LARP_"+entry.Key]=folder;
   }
   return info;
  }
  // Reserve the same named locks as the launcher updater and session monitor
  // on one worker thread. Never queue a second run after a conflicting task.
  static Report WithLock(string key,Func<Report> run){
   bool owner;
   using(var gate=new Mutex(true,key,out owner)){
    if(!owner)return Error("Preparation unavailable","Close the active game, session or updater and retry.");
    try{return run();}finally{gate.ReleaseMutex();}
   }
  }
  static Report Run(bool full){
   string reason=Blocked(true);if(reason!="")return Error("Preparation unavailable",reason);
   var request=BuildRequest(full);
   var result=new Report();
   var watch=Stopwatch.StartNew();
   using(var worker=new Process{StartInfo=request}){
    DataReceivedEventHandler parse=(sender,args)=>{
     if(args.Data==null||args.Data.Length>16384)return;
     lock(result)InspectLine(result,args.Data);
    };
    worker.OutputDataReceived+=parse;worker.ErrorDataReceived+=parse;
    if(!worker.Start())throw new IOException();
    worker.BeginOutputReadLine();worker.BeginErrorReadLine();
    worker.WaitForExit();
    Describe(result);
    bool complete=worker.ExitCode==0&&!result.error&&result.Failures==0;
    result.Success=complete;result.Warning=!complete||result.LowMemory||result.Damaged>0;
    result.Headline=complete?(full?"Full":"Balanced")+" preparation complete":"Shader preparation incomplete";
    result.LastRun=(full?"Full":"Balanced")+" · "+(int)watch.Elapsed.TotalMinutes+"m "+watch.Elapsed.Seconds+"s";
    if(!complete){
     result.Detail=worker.ExitCode!=0?"VODKA stopped (code "+worker.ExitCode+"). Check free RAM and disk space, then retry.":
      "VODKA reported a shader or cache write error. Check free space and the cache folder.";
    }else if(result.LowMemory)result.Detail="VODKA finished with reduced compiler activity due to low RAM.";
    else result.Detail="VODKA finished. Some new scenes may still need pipeline compilation.";
    if(!result.measured)result.Cache="Existing cache preserved";
    AppendPipelineCount(result,request);
    result.CanPrepare=true;
    return result;
   }
  }
  internal static Task<Report> PrepareAsync(bool full=false){
   if(Interlocked.CompareExchange(ref working,1,0)!=0)
    return Task.FromResult(Error("Preparation in progress","Wait for the current preparation to finish."));
   return Task.Run(()=>{
    try{
     return WithLock(PrepLock,()=>WithLock(UpdateLock,()=>WithLock(SessionLock,()=>Run(full))));
    }catch(Exception){
     return Error("Preparation unavailable","Check VODKA and the configured game, data and cache folders. Then try again.");
    }finally{Interlocked.Exchange(ref working,0);}
   });
  }
 }
}

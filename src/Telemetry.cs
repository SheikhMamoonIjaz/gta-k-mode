// KMonitor is a separate non-elevated process. It observes the game and writes
// numeric summaries and fixed diagnostic labels. It never opens a network socket,
// sends keystrokes, changes game memory or records lines from the user's log.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace KModeMonitor {
 internal sealed class Snapshot {
  public bool active,crash,tune,complete,thermal,compileThrottled;
  public double[] history;
  public string utc="",runner="",issue="",tip="",error="",fix="",screen="",source="";
  public int seconds,samples,near,slow,hitches,pipelineHitches,bench=-1;
  public double worstPipelineWaitMs=-1;
  public double cpu=-1,gpu=-1,temp=-1,vram=-1,vramTotal=-1,ramFree=-1,ramTotal=-1,fps=-1,p95=-1,maxMs=-1,prep=-1;
  public Snapshot Clone(){return (Snapshot)MemberwiseClone();}
  public void Evaluate(){
   issue="";tip="";
   if(crash){
    issue="Unexpected exit";tip="Review the last error. Restore a known good profile before trying again.";
   }else if(thermal){
    issue="GPU thermal limit";tip="A thermal limit was reported. Check the cooling vents.";
    if(ramFree>=0&&ramFree<1024){issue+=" and low RAM";tip+=" Free RAM also fell below 1 GB. Close unused apps before the next drive.";}
   }else if(temp>=85){
    issue="GPU running warm";tip="Keep the vents clear and check for performance drops as temperature rises.";
   }else if(ramFree>=0&&ramFree<1024){
    issue="Low free memory";tip="Save work and close unused apps. Check which apps K Mode can close before the next run.";
   }else if(vramTotal>0&&vram>=vramTotal*.94){
    issue="Video memory pressure";tip="Exit unused GPU apps. Test a lower texture setting before reducing resolution.";
   }else if(gpu>=95&&fps>0&&fps<29.5){
    issue="High GPU load";tip="Try one lower graphics preset. Compare the same route before and after.";
   }else if(fps>0&&fps<29.5&&(cpu>=85||prep>=24)){
    issue="Frame preparation is slow";tip="Try less draw distance or fewer cars and pedestrians on the next run.";
   }else if(fps>0&&fps<25){
    issue="Low base FPS";tip="Try lighter city settings. Measure the same drive before keeping the change.";
   }else if(pipelineHitches>0){
    issue="Pipeline waits during play";tip="Prepare shaders before the next drive. Keep the existing cache.";
   }else if(maxMs>=100){
    issue="Long frame observed";tip="Compare another pass after loading finishes to check for repeated stutters.";
   }else if(!String.IsNullOrEmpty(error)){
    issue=error;tip=fix;
   }else if(fps<0){
    issue=active?"Waiting for frame data":"No frame sample";tip="Frame readings depend on gameplay logs from a supported runner.";
   }else{
    issue="No clear bottleneck";tip="Compare frame times over the same route.";
   }
  }
 }

 // A performance sample is useful even if the driver exposes no temperature.
 // Values of -1 mean unavailable and are never folded into averages.
 internal sealed class Sensors : IDisposable {
  [StructLayout(LayoutKind.Sequential)] struct Ram {
   public uint length,load;public ulong total,available,page,freePage,virt,freeVirt,reserved;
  }
  [StructLayout(LayoutKind.Sequential)] struct Memory{public ulong total,free,used;}
  [StructLayout(LayoutKind.Sequential)] struct Usage{public uint gpu,memory;}
  [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out ulong idle,out ulong kernel,out ulong user);
  [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Ram stats);
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [DllImport("nvml.dll")] static extern int nvmlInit_v2();
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [DllImport("nvml.dll")] static extern int nvmlShutdown();
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [DllImport("nvml.dll")] static extern int nvmlDeviceGetCount_v2(out uint count);
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint index,out IntPtr device);
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [DllImport("nvml.dll")] static extern int nvmlDeviceGetMemoryInfo(IntPtr device,out Memory mem);
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [DllImport("nvml.dll")] static extern int nvmlDeviceGetUtilizationRates(IntPtr device,out Usage usage);
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr device,int sensor,out uint temp);
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  [DllImport("nvml.dll")] static extern int nvmlDeviceGetCurrentClocksThrottleReasons(IntPtr device,out ulong reasons);
  ulong oldIdle,oldTotal;
  bool initialized,throttleSupported=true;
  IntPtr card=IntPtr.Zero;
  readonly List<PerformanceCounter> wddm=new List<PerformanceCounter>();
  readonly int game;
  DateTime nextDiscovery;
  const double MiB=1048576.0;
  internal Sensors(int gamePid){
   game=gamePid;SystemCpu();
   try{
    if(nvmlInit_v2()!=0)return;
    initialized=true;uint count;
    if(nvmlDeviceGetCount_v2(out count)!=0)return;
    ulong largest=0;
    for(uint i=0;i<count;i++){
     IntPtr dev;Memory info;
     if(nvmlDeviceGetHandleByIndex_v2(i,out dev)!=0)continue;
     if(card==IntPtr.Zero)card=dev;
     if(nvmlDeviceGetMemoryInfo(dev,out info)==0&&info.total>largest){card=dev;largest=info.total;}
    }
   }catch{card=IntPtr.Zero;}
  }
  double SystemCpu(){
   ulong idle,kernel,user;
   if(!GetSystemTimes(out idle,out kernel,out user))return -1;
   ulong total=kernel+user;
   double value=oldTotal==0||total<=oldTotal||idle<oldIdle?-1:Math.Round(100*Math.Max(0,1-(idle-oldIdle)/(double)(total-oldTotal)),1);
   oldTotal=total;oldIdle=idle;return value;
  }
  // Fall back to Windows per-process engine counters on other GPUs. The busiest
  // engine is reported as a proxy, never the sum of parallel engine loads.
  void Wddm(Snapshot report){
   if(game<=0||report.gpu>=0)return;
   if(nextDiscovery<=DateTime.UtcNow){
    nextDiscovery=DateTime.UtcNow.AddSeconds(wddm.Count>0?45:12);
    try{
     var cat=new PerformanceCounterCategory("GPU Engine");
     var available=cat.GetInstanceNames().Where(n=>n.StartsWith("pid_"+game+"_",StringComparison.OrdinalIgnoreCase)).Take(32).ToArray();
     foreach(var name in available){
      if(wddm.Any(counter=>counter.InstanceName==name)||wddm.Count>=32)continue;
      var c=new PerformanceCounter("GPU Engine","Utilization Percentage",name,true);
      wddm.Add(c);c.NextValue();
     }
    }catch{}
   }
   for(int i=wddm.Count-1;i>=0;i--){
    try{double n=wddm[i].NextValue();if(n>=0&&n<=100.01)report.gpu=Math.Max(report.gpu,Math.Round(n,1));}
    catch{wddm[i].Dispose();wddm.RemoveAt(i);}
   }
   if(report.gpu>=0)report.source="Windows game engine";
  }
  internal Snapshot Read(){
   var report=new Snapshot();
   report.cpu=SystemCpu();
   var ram=new Ram{length=(uint)Marshal.SizeOf(typeof(Ram))};
   if(GlobalMemoryStatusEx(ref ram)){
    report.ramFree=Math.Round(ram.available/MiB);report.ramTotal=Math.Round(ram.total/MiB);
   }
   if(card!=IntPtr.Zero){
    report.source="NVIDIA device";
    try{
     Memory mem;Usage busy;uint t;
     if(nvmlDeviceGetMemoryInfo(card,out mem)==0&&mem.used<=mem.total){
      report.vram=Math.Round(mem.used/MiB);report.vramTotal=Math.Round(mem.total/MiB);
     }
     if(nvmlDeviceGetUtilizationRates(card,out busy)==0&&busy.gpu<=100)report.gpu=busy.gpu;
     if(nvmlDeviceGetTemperature(card,0,out t)==0&&t>0&&t<180)report.temp=t;
    }catch{}
    if(throttleSupported)try{
     ulong reasons;
     if(nvmlDeviceGetCurrentClocksThrottleReasons(card,out reasons)==0)report.thermal=(reasons&0x60UL)!=0;
     else throttleSupported=false;
    }catch{throttleSupported=false;}
   }
   Wddm(report);return report;
  }
  public void Dispose(){
   foreach(var c in wddm)c.Dispose();
   if(initialized)try{nvmlShutdown();}catch{}
  }
 }

 internal sealed class Interval {
  public DateTime stamp;
  public long frames,us;
  public double p95=-1,worst=-1,prep=-1;
  public double Fps{get{return frames*1000000.0/us;}}
 }
 internal sealed class Aggregate {
  public readonly DateTime started;
  public readonly Snapshot state=new Snapshot();
  double cpuSum,gpuSum,prepTotal;
  int cpuCount,gpuCount,prepCount;
  long frames,time;
  readonly List<double> p95s=new List<double>();
  public Aggregate(DateTime begin){started=begin;}
  public void Hardware(Snapshot s){
   if(s.cpu>=0){cpuSum+=s.cpu;cpuCount++;}
   if(s.gpu>=0){gpuSum+=s.gpu;gpuCount++;}
   if(s.ramFree>=0&&(state.ramFree<0||s.ramFree<state.ramFree))state.ramFree=s.ramFree;
   state.temp=Math.Max(state.temp,s.temp);state.thermal|=s.thermal;
   state.vram=Math.Max(state.vram,s.vram);
   if(s.vramTotal>0)state.vramTotal=s.vramTotal;
   if(s.ramTotal>0)state.ramTotal=s.ramTotal;
   if(s.source.Length>0)state.source=s.source;
  }
  public void Add(Interval i){
   state.samples++;frames+=i.frames;time+=i.us;
   if(i.Fps>=29.5)state.near++;
   if(i.Fps<25)state.slow++;
   if(i.worst>=100)state.hitches++;
   if(i.p95>=0)p95s.Add(i.p95);
   if(i.prep>=0){prepTotal+=i.prep;prepCount++;}
   state.maxMs=Math.Max(state.maxMs,i.worst);
  }
  public void PipelineEvent(DateTime time,double wait){
   if(time<started)return;
   if(wait<0){state.compileThrottled=true;return;}
   state.pipelineHitches++;
   state.worstPipelineWaitMs=Math.Max(state.worstPipelineWaitMs,wait);
  }
  public Snapshot Report(DateTime end,LogReader reader,bool finished,bool crash){
   var s=state.Clone();
   s.utc=end.ToString("o");s.seconds=Math.Max(0,(int)(end-started).TotalSeconds);
   if(cpuCount>0)s.cpu=Math.Round(cpuSum/cpuCount,1);
   if(gpuCount>0)s.gpu=Math.Round(gpuSum/gpuCount,1);
   if(prepCount>0)s.prep=Math.Round(prepTotal/prepCount,1);
   if(time>0)s.fps=Math.Round(1000000.0*frames/time,2);
   if(p95s.Count>0){p95s.Sort();s.p95=p95s[p95s.Count/2];}
   s.complete=finished;s.crash=crash;
   reader.Decorate(s,end,false);
   s.tune=finished&&!crash&&s.samples>=10&&s.slow*3>=s.samples&&s.error==""&&!s.thermal;
   s.Evaluate();return s;
  }
 }


 // Incrementally read an existing log with shared handles. Begin with a limited
 // tail, reject timestamps outside this process lifetime and follow truncation.
 internal sealed class LogReader {
  static readonly Regex Clock=new Regex(@"\b(\d{4}-\d\d-\d\dT[\d:.]+Z)",RegexOptions.CultureInvariant);
  static readonly Regex Span=new Regex(@"times between presents over (\d+) frames: .*?total interval (\d+) us");
  static readonly Regex Percentiles=new Regex(@"95th percentile ([\d.]+), 99th [\d.]+, longest ([\d.]+)");
  static readonly Regex Draws=new Regex(@"host: [\d.]+ fps,.*? (\d+) draws/frame");
  static readonly Regex Prep=new Regex(@"\(([\d.]+) ms preparing");
  static readonly Regex Mode=new Regex(@"output size this run: (\d{3,5}x\d{3,5})");
  static readonly Regex Card=new Regex(@"card_mb=(\d+) budget_mb=(\d+)");
  static readonly Regex HitchDuration=new Regex(@"\bdt_ms=([\d.]+)\b");
  static readonly Regex HitchDraws=new Regex(@"\bdraws=(\d+)\b");
  static readonly Regex PipelineWait=new Regex(@"\bpso_wait_ms=([\d.]+)\b");
  public Action<DateTime,double> PipelineEvent;
  public readonly string runner;
  readonly DateTime start;
  readonly string path;
  string error="",fix="",resolution="",pendingMode="";
  public bool fatal,closed;
  public Interval latest;
  Interval waiting;
  DateTime lastDraw=DateTime.MinValue,lastMemory=DateTime.MinValue;
  int prior,cardUsed=-1,cardBudget=-1;
  long position;
  string tail="";
  bool first=true;
  readonly bool direct;
  readonly byte[] block=new byte[32768];
  public LogReader(string runnerName,string file,DateTime begin,bool fromDesk=false){runner=runnerName;path=file;start=begin;direct=fromDesk;}
  static double Number(string value){
   double v;return double.TryParse(value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out v)&&v<=3600000?v:-1;
  }
  void Fault(string code,string guidance){error=code;fix=guidance;}
  void Events(string line){
   string lower=line.ToLowerInvariant();
   if(lower.Contains("window closed"))closed=true;
   if(lower.Contains("panicked at")||lower.Contains("unhandled exception")||lower.Contains("fatal error:")||lower.Contains("exception_access_violation")){
    fatal=true;
    if(error=="")Fault("Runtime error","Restore your last stable profile, check for official updates and retry without optional add-ons.");
   }
   if(lower.Contains("dxgi_error_device_removed")||lower.Contains("dxgi_error_device_hung")||lower.Contains("dxgi_error_device_reset")){
    Fault("Graphics device lost","Restart with lower graphics settings. Check the GPU driver and temperature before retrying.");
   }else if(lower.Contains("e_outofmemory")||lower.Contains("out of video memory")||lower.Contains("out of memory")||lower.Contains("allocation failed")){
    Fault("Memory allocation failed","Close unused apps, lower textures and check the memory graph.");
   }else if(lower.Contains("failed to compile shader")||lower.Contains("shader compilation failed")||lower.Contains("failed to create pipeline")){
    Fault("Shader preparation failed","Use the official launcher to check runtimes and prepare shaders again.");
   }else if(lower.Contains("failed to load")&&lower.Contains(".dll")){
    Fault("Missing runtime","Check installed runtimes in the official launcher.");
   }else if(lower.Contains("disk full")||lower.Contains("no space left on device")){
    Fault("Storage full","Make space on the game or cache drive. Keep your save files backed up.");
   }else if(lower.Contains("access denied")||lower.Contains("permission denied")){
    Fault("File access error","Check that your account can write to the configured save and cache folders.");
   }else if(lower.Contains("error ")&&error==""){
    Fault("Runtime reported an error","Review the launcher log near the time of the problem before changing settings.");
   }
  }
  public void Parse(string line,DateTime now,Action<Interval> sample){
   if(line.Length>32768)return;
   if(line.StartsWith("[launcher] Play ",StringComparison.Ordinal)&&line.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)){
    pendingMode="";waiting=null;prior=0;return;
   }
   if(line.Contains("output size this run: ")){
    var mode=Mode.Match(line);if(mode.Success)pendingMode=mode.Groups[1].Value;
   }
   bool timing=line.Contains("times between presents over "),draw=line.Contains(" draws/frame"),memory=line.Contains("card_mb=");
   bool hitch=line.Contains("hitch: frame interval exceeded threshold");
   bool throttled=line.Contains("host pipeline workers: low Windows memory headroom, throttling bulk compile");
   if(!timing&&!draw&&!memory&&!hitch&&!throttled&&!line.Contains("window closed")&&line.IndexOf("error",StringComparison.OrdinalIgnoreCase)<0&&
      line.IndexOf("failed",StringComparison.OrdinalIgnoreCase)<0&&line.IndexOf("exception",StringComparison.OrdinalIgnoreCase)<0&&
      line.IndexOf("denied",StringComparison.OrdinalIgnoreCase)<0&&line.IndexOf("panicked",StringComparison.OrdinalIgnoreCase)<0&&
      line.IndexOf("out of",StringComparison.OrdinalIgnoreCase)<0&&line.IndexOf("disk full",StringComparison.OrdinalIgnoreCase)<0&&
      line.IndexOf("space left",StringComparison.OrdinalIgnoreCase)<0)return;
   var clock=Clock.Match(line);DateTime utc;
   if(!clock.Success||!DateTime.TryParse(clock.Groups[1].Value,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out utc))return;
   if(utc<start||utc>now.AddSeconds(2))return;
   if(pendingMode!="")resolution=pendingMode;
   // These counters overlap with other waits. Only report the association,
   // never sum them or use warning lines to infer FPS or compilation failure.
   if(PipelineEvent!=null&&(hitch||throttled)){
    if(throttled)PipelineEvent(utc,-1);
    else{
     double wait=Number(PipelineWait.Match(line).Groups[1].Value);
     if(wait>=10&&Number(HitchDuration.Match(line).Groups[1].Value)>=65&&Number(HitchDraws.Match(line).Groups[1].Value)>=2000)
      PipelineEvent(utc,wait);
    }
   }
   if(memory){
    var card=Card.Match(line);int used,budget;
    if(card.Success&&int.TryParse(card.Groups[1].Value,out used)&&int.TryParse(card.Groups[2].Value,out budget)){
     lastMemory=utc;cardUsed=used;cardBudget=budget;
    }
   }
   if(timing){
    var span=Span.Match(line);long n,t;
    if(!span.Success||!long.TryParse(span.Groups[1].Value,out n)||!long.TryParse(span.Groups[2].Value,out t)||n<=0||n>1000000||t<=0||t>60000000)return;
    waiting=new Interval{stamp=utc,frames=n,us=t};
    var stats=Percentiles.Match(line);
    if(stats.Success){waiting.p95=Number(stats.Groups[1].Value);waiting.worst=Number(stats.Groups[2].Value);}
   }else if(draw){
    var draws=Draws.Match(line);int count;
    if(!draws.Success||!int.TryParse(draws.Groups[1].Value,out count))return;
    if(waiting!=null&&Math.Abs((utc-waiting.stamp).TotalSeconds)<1&&count>=2000&&prior>=2000&&
       (utc-lastDraw).TotalSeconds>0&&(utc-lastDraw).TotalSeconds<=8&&(latest==null||latest.stamp<waiting.stamp)){
     var prep=Prep.Match(line);if(prep.Success)waiting.prep=Number(prep.Groups[1].Value);
     latest=waiting;sample(latest);
    }
    prior=count;lastDraw=utc;waiting=null;
   }else Events(line);
  }
  public void Poll(DateTime now,Action<Interval> sample){
   if(String.IsNullOrEmpty(path))return;
   try{
    if(direct&&first){
     var info=new FileInfo(path);
     if(!info.Exists||info.Length==0||info.LastWriteTimeUtc<start.AddSeconds(-2)||(info.Attributes&FileAttributes.ReparsePoint)!=0)return;
    }
    using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
     if(first||file.Length<position){
      position=Math.Max(0,file.Length-524288L);tail="";first=false;
     }
     file.Position=position;
     int n,limit=16;
     while(limit-->0&&(n=file.Read(block,0,block.Length))>0){
      string chunk=tail+Encoding.UTF8.GetString(block,0,n);
      int startLine=0,at;
      while((at=chunk.IndexOf('\n',startLine))>=0){
       Parse(chunk.Substring(startLine,at-startLine).TrimEnd('\r'),now,sample);
       startLine=at+1;
      }
      tail=(chunk.Length-startLine>32768)?"":chunk.Substring(startLine);
      position=file.Position;
     }
    }
   }catch(IOException){}catch(UnauthorizedAccessException){Fault("Log unavailable","Review the log folder in the launcher’s settings.");}
  }
  public void Decorate(Snapshot s,DateTime now,bool live){
   s.runner=runner;s.screen=resolution;s.error=error;s.fix=fix;
   if(live&&latest!=null&&(now-latest.stamp).TotalSeconds<=12){
    s.fps=Math.Round(latest.Fps,2);s.p95=latest.p95;s.maxMs=latest.worst;s.prep=latest.prep;
   }
   if(live&&s.vram<0&&cardBudget>0&&(now-lastMemory).TotalSeconds<60){
    s.vram=cardUsed;s.vramTotal=cardBudget;s.source=s.source.Length>0?s.source+" / log budget":"Game log budget";
   }
  }
 }

 internal sealed class Session {
  readonly DateTime started;
  readonly string home,outdir;
  readonly LogReader reader;
  readonly Aggregate all;
  readonly Queue<double> history=new Queue<double>();
  Aggregate bench;
  DateTime firstMark=DateTime.MinValue;
  readonly string settings,storedSize;
  readonly bool direct;
  public Session(string root,string runner,string log,DateTime at,bool fromDesk=false,string deskSize=""){
   home=root;outdir=Path.Combine(home,"KMode");started=at;
   direct=fromDesk;
   reader=new LogReader(runner,log,started,fromDesk);all=new Aggregate(started);
   reader.PipelineEvent=OnPipeline;
   // The classic profile and its auto-tune history do not describe a desk launch.
   if(fromDesk){storedSize=deskSize;return;}
   try{
    string raw=File.ReadAllText(Path.Combine(home,"profiles.json"));
    var o=Program.Json.Deserialize<Dictionary<string,object>>(raw);
    if(o!=null&&o.ContainsKey("Laptop")&&o.ContainsKey("Monitor")&&o.ContainsKey("Screen")){
     settings=raw;storedSize=Convert.ToInt32(o["Screen"])==0?"1920x1080":"2560x1440";
    }
   }catch{}
  }
  readonly List<Interval> intervals=new List<Interval>();
  void OnPipeline(DateTime stamp,double wait){
   all.PipelineEvent(stamp,wait);
   if(bench!=null&&stamp<=bench.started.AddSeconds(60))bench.PipelineEvent(stamp,wait);
  }
  void Add(Interval i){
   intervals.Add(i);
   all.Add(i);history.Enqueue(Math.Round(i.Fps,1));if(history.Count>36)history.Dequeue();
   if(bench!=null&&i.stamp>=bench.started&&i.stamp<=bench.started.AddSeconds(60))bench.Add(i);
  }
  void StartBenchmark(DateTime now){
   if(bench!=null||firstMark!=DateTime.MinValue)return;
   string file=Path.Combine(outdir,"benchmark.request");
   if(!File.Exists(file))return;
   try{
    File.Delete(file);firstMark=now;
   }catch{}
  }
  void ScreenFallback(Snapshot s){if(s.screen=="")s.screen=storedSize??"";}
  void FinishBenchmark(DateTime now,bool completed){
   if(bench==null)return;
   var summary=bench.Report(completed?bench.started.AddSeconds(60):now,reader,completed,false);
   ScreenFallback(summary);
   summary.tune=false;
   Program.Save(outdir,"benchmark.json",summary);
   if(completed)Program.Save(Path.Combine(outdir,"Benchmarks"),bench.started.ToLocalTime().ToString("yyyyMMdd-HHmmss")+".json",summary);
   bench=null;firstMark=DateTime.MinValue;
  }
  // VODKA can omit frame intervals at its default log level. The title contains
  // rounded base FPS only. Never feed these readings into benchmarks or auto-tuning.
  static readonly Regex TitleStats=new Regex(@"\bVODKA\s+(\d{1,3}(?:\.\d+)?) fps\s+(\d{1,4}(?:\.\d+)?) ms/frame\s+(\d{1,8}) draws/frame\b",RegexOptions.CultureInvariant);
  double windowSum;
  int windowCount;
  static double WindowRate(string title){
   if(String.IsNullOrEmpty(title)||title.Length>512)return -1;
   Match m=TitleStats.Match(title);
   if(!m.Success||int.Parse(m.Groups[3].Value,CultureInfo.InvariantCulture)<2000)return -1;
   double rate=double.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture);
   double ms=double.Parse(m.Groups[2].Value,CultureInfo.InvariantCulture);
   return rate>=1&&rate<=500&&ms>0&&Math.Abs(rate-1000/ms)<=Math.Max(1.1,rate*.04)?rate:-1;
  }
  public Snapshot Poll(Snapshot live,DateTime now,string windowTitle=null){
   reader.Poll(now,Add);StartBenchmark(now);
   if(firstMark!=DateTime.MinValue&&bench==null){
    bool known=reader.runner=="vodka"||reader.runner=="larp";
    if(!known||(reader.latest!=null&&(now-reader.latest.stamp).TotalSeconds<10)||(now-firstMark).TotalSeconds>=120)
     bench=new Aggregate(now);
   }
   live.active=true;live.utc=now.ToString("o");live.seconds=(int)Math.Max(0,(now-started).TotalSeconds);
   live.history=history.ToArray();live.samples=all.state.samples;live.near=all.state.near;live.hitches=all.state.hitches;live.slow=all.state.slow;
   live.compileThrottled=all.state.compileThrottled;live.pipelineHitches=all.state.pipelineHitches;live.worstPipelineWaitMs=all.state.worstPipelineWaitMs;
   reader.Decorate(live,now,true);ScreenFallback(live);
   if(direct&&reader.runner=="vodka"&&live.fps<0){
    double rate=WindowRate(windowTitle);
    if(rate>0){
     live.fps=rate;windowSum+=rate;windowCount++;
     live.source+=(live.source.Length==0?"":" / ")+"window FPS";
    }
   }
   all.Hardware(live);
   if(bench!=null){
    bench.Hardware(live);live.bench=Math.Max(0,60-(int)(now-bench.started).TotalSeconds);
    if(live.bench==0)FinishBenchmark(now,true);
   }else if(firstMark!=DateTime.MinValue)live.bench=60;
   live.Evaluate();return live;
  }
  public Snapshot Stop(DateTime now,int? exit){
   reader.Poll(now,Add);
   if(firstMark!=DateTime.MinValue&&bench==null)bench=new Aggregate(firstMark);
   if(bench!=null)FinishBenchmark(now,(now-bench.started).TotalSeconds>=60);
   bool crash=reader.fatal||(exit.HasValue&&exit.Value!=0&&!reader.closed);
   var s=all.Report(now,reader,true,crash);ScreenFallback(s);
   if(direct)s.tune=false;
   if(s.samples==0&&windowCount>0){
    s.fps=Math.Round(windowSum/windowCount,1);
    s.source+=(s.source.Length==0?"":" / ")+"window FPS";
    s.Evaluate();
   }
   if(crash&&s.error==""){
    s.error="Abnormal process exit";
    s.fix="Review the log and try a known good profile. A forced close can also cause this result.";
   }
   if(s.seconds>=120&&s.samples>=12&&exit==0&&!crash&&!s.thermal&&(s.ramFree<0||s.ramFree>=512)&&s.error==""&&settings!=null){
    Program.Write(outdir,"last-good.json",settings);
   }
   Program.Save(outdir,"last-run.json",s);
   Program.Save(Path.Combine(outdir,"Sessions"),started.ToLocalTime().ToString("yyyyMMdd-HHmmss")+".json",s);
   var name=started.ToLocalTime().ToString("yyyyMMdd-HHmmss");
   var folder=Path.Combine(outdir,"Sessions");
   var summary=new StringBuilder();
   summary.AppendLine(started.ToLocalTime().ToString("yyyy-MM-dd HH:mm")+" gameplay starting "+reader.runner);
   if(intervals.Count>0){
    summary.AppendLine(s.fps.ToString("0.0")+" real FPS over "+(intervals.Sum(i=>(double)i.us)/1000000).ToString("0.0")+" seconds.");
    summary.AppendLine("Intervals ranged from "+intervals.Min(i=>i.Fps).ToString("0.0")+" to "+intervals.Max(i=>i.Fps).ToString("0.0")+" real FPS. "+s.near+" of "+s.samples+" averaged at least 29.5 FPS.");
    summary.AppendLine("Below 25 real FPS in "+s.slow+" samples. At least one 100 ms frame in "+s.hitches+" of "+s.samples+" samples.");
    Program.Write(folder,name+".csv","utc,real_fps,p95_ms,worst_ms\r\n"+String.Join("\r\n",intervals.Select(i=>String.Format(CultureInfo.InvariantCulture,"{0:o},{1:F2},{2:F2},{3:F2}",i.stamp,i.Fps,i.p95,i.worst))));
   }else if(windowCount>0){
    summary.AppendLine(s.fps.ToString("0.0")+" average base FPS estimated from "+windowCount+" game window readings. Generated frames are excluded.");
   }else summary.AppendLine("This runner did not report frame intervals.");
   if(s.compileThrottled)summary.AppendLine("VODKA slowed shader preparation when Windows was low on memory.");
   if(s.pipelineHitches>0)summary.AppendLine("Long frames with pipeline waits of at least 10 ms    "+s.pipelineHitches+
    ". Longest reported pipeline wait    "+s.worstPipelineWaitMs.ToString("0.0")+" ms.");
   if(s.ramFree>=0)summary.AppendLine("Lowest free system RAM was "+s.ramFree.ToString("0")+" MiB.");
   if(s.screen!="")summary.AppendLine("Output "+s.screen+".");
   summary.AppendLine(s.issue+"   "+s.tip);
   Program.Write(folder,name+".txt",summary.ToString());
   Program.Write(Path.GetDirectoryName(outdir),"Latest gameplay.txt",summary.ToString());
   return s;
  }
 }


 internal static class Program {
  static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
  static readonly string Output=Path.Combine(Root,"KMode");
  internal static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
  static readonly UTF8Encoding Utf=new UTF8Encoding(false);
  public static void Save(string directory,string name,Snapshot obj){Write(directory,name,Json.Serialize(obj));}
  public static void Write(string directory,string name,string content){
   string final=Path.Combine(directory,name),tmp=final+"."+ProcessId+".tmp";
   try{
    Directory.CreateDirectory(directory);
    File.WriteAllText(tmp,content,Utf);
    // An exclusive reader may have the old JSON open momentarily.
    for(int attempt=0;attempt<4;attempt++){
     try{
      if(File.Exists(final))File.Replace(tmp,final,null);else File.Move(tmp,final);
      return;
     }catch(IOException){if(attempt==3)throw;Thread.Sleep(25);}
    }
   }finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch{}}
  }
  static readonly int ProcessId=Process.GetCurrentProcess().Id;
  static string Resolve(string runner){
   try{
    var obj=Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(Root,"paths.json")));
    Func<string,string> local=key=>{
     object value;if(!obj.TryGetValue(key,out value))return "";
     string path=value as string;
     return !String.IsNullOrEmpty(path)&&Regex.IsMatch(path,@"^[A-Za-z]:[\\/]")?path:"";
    };
    if(runner=="vodka"){
     if(local("VLog")!="")return local("VLog");
     if(local("V")!="")return Path.Combine(local("V"),@"logs\launcher.log");
    }
    if(runner=="larp"&&local("L")!="")return Path.Combine(local("L"),@"logs\play.log");
   }catch{}
   return "";
  }
  static Snapshot Idle(){
   using(var monitor=new Sensors(0)){
    Thread.Sleep(320);
    var idle=monitor.Read();idle.utc=DateTime.UtcNow.ToString("o");idle.runner="desktop";idle.Evaluate();
    if(idle.issue=="No frame sample"){idle.issue="Desktop";idle.tip="Frame times appear during supported gameplay.";}
    return idle;
   }
  }
  // Retain a query-only handle while the runner exists. .NET Framework can
  // drop the exit code for processes attached via GetProcessById.
  [DllImport("kernel32.dll",SetLastError=true)]
  static extern Microsoft.Win32.SafeHandles.SafeProcessHandle OpenProcess(uint rights,bool inherit,int id);
  [DllImport("kernel32.dll",SetLastError=true)]
  static extern bool GetExitCodeProcess(Microsoft.Win32.SafeHandles.SafeProcessHandle handle,out uint code);
  // A waiting monitor can discover the game before the explicit handoff.
  // Bind its metadata to the current Windows process, never a log path in JSON.
  static Session OpenSession(string root,string runner,int pid,DateTime started,bool direct){
   if(runner=="vodka"){
    try{
     string data=Path.Combine(root,"KMode");
     var meta=new FileInfo(Path.Combine(data,"desk-run.json"));
     if(meta.Exists&&meta.Length<=4096&&(meta.Attributes&FileAttributes.ReparsePoint)==0){
      var doc=Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(meta.FullName));
      DateTime time;
      if(doc!=null&&doc.ContainsKey("pid")&&doc.ContainsKey("started")&&pid.Equals(doc["pid"])&&
         DateTime.TryParseExact(doc["started"] as string,"o",CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out time)&&
         time.Kind==DateTimeKind.Utc&&Math.Abs((time-started).TotalSeconds)<2){
       object size,enabled;
       string requested=doc.TryGetValue("size",out size)?size as string:"";
       if(requested!="1920x1080"&&requested!="2560x1440")requested="";
       string log=doc.TryGetValue("logging",out enabled)&&true.Equals(enabled)?Path.Combine(data,"DeskRuntime.log"):null;
       return new Session(root,runner,log,started,true,requested);
      }
     }
    }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(InvalidOperationException){}
   }
   return new Session(root,runner,direct?null:Resolve(runner),started,direct);
  }
  internal static void Observe(Process target,Action tick,bool direct=false){
   using(var exitHandle=OpenProcess(0x1000,false,target.Id)){
    var runner=target.ProcessName.ToLowerInvariant();
    var session=OpenSession(Root,runner,target.Id,target.StartTime.ToUniversalTime(),direct);
    using(var sensors=new Sensors(target.Id)){
     while(!target.HasExited){
      tick();
      string title=null;
      if(direct&&runner=="vodka"){
       try{target.Refresh();title=target.MainWindowTitle;}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
      }
      try{Save(Output,"live.json",session.Poll(sensors.Read(),DateTime.UtcNow,title));}catch(IOException){}
      if(target.WaitForExit(1900))break;
     }
     uint code;int? exit=null;
     if(!exitHandle.IsInvalid&&GetExitCodeProcess(exitHandle,out code))exit=unchecked((int)code);
     Thread.Sleep(500);Save(Output,"live.json",session.Stop(DateTime.UtcNow,exit));
    }
   }
  }
  internal static int Main(string[] args){
   CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
   try{
    if(args.Length==1&&args[0]=="--sample"){Save(Output,"idle.json",Idle());return 0;}
    if(args.Length==1&&args[0]=="--verify"){Verify();return 0;}
    return 2;
   }catch(Exception ex){
    try{
     Write(Output,"monitor-error.txt",DateTime.UtcNow.ToString("o")+"  "+ex.GetType().Name+
      (args.Length==1&&args[0]=="--verify"?"  "+ex.Message:""));
    }catch{}
    return 1;
   }
  }
  static void Assert(bool condition,string name){if(!condition)throw new InvalidOperationException(name);}
  static string Stamp(DateTime t){return "[stderr] "+t.ToString("o")+" INFO ";}
  static string Frame(DateTime time,int frames,double longest){
   return Stamp(time)+"larp_gpu::host: times between presents over "+frames+" frames: shortest 12 ms, median 34, 95th percentile 46.2, 99th 54.8, longest "+longest+"; total interval 5000000 us\n"+
    Stamp(time)+"larp_gpu::host: 24.0 fps, 41.6 ms/frame (19.6 ms preparing: copies), 5645 draws/frame\n";
  }
  static void VerifyDesktop(string folder,DateTime at){
   var data=Path.Combine(folder,"KMode");
   var meta=Path.Combine(data,"desk-run.json");
   var log=Path.Combine(data,"DeskRuntime.log");
   var good=Path.Combine(data,"last-good.json");
   var profile=File.ReadAllText(good);
   const int pid=415;
   Action<int,DateTime,bool> metadata=(id,time,capture)=>File.WriteAllText(meta,Json.Serialize(
     new{pid=id,size="2560x1440",started=time.ToString("o"),logging=capture}));
   Func<Snapshot> observe=()=>OpenSession(folder,"vodka",pid,at,true).Stop(at.AddSeconds(133),0);
   File.WriteAllText(log,Stamp(at.AddSeconds(1))+"ERROR DXGI_ERROR_DEVICE_HUNG obsolete-message\n");
   metadata(416,at,true);
   Assert(observe().screen==""&&observe().error=="","unrelated desktop pid");
   metadata(pid,at.AddMinutes(-1),true);
   Assert(observe().screen==""&&observe().error=="","reused desktop pid");
   metadata(pid,at,false);
   Assert(observe().screen=="2560x1440"&&observe().error=="","no desktop log");
   metadata(pid,at,true);
   File.SetLastWriteTimeUtc(log,at.AddMinutes(-5));
   Assert(observe().screen=="2560x1440"&&observe().error=="","stale desktop log");
   File.WriteAllText(meta,"{invalid");
   Assert(observe().screen=="","unreadable desktop metadata");
   metadata(pid,at,true);
   File.WriteAllText(good,"untouched");
   var rows=new StringBuilder();
   rows.AppendLine(at.AddMinutes(-3).ToString("o")+" ERROR DXGI_ERROR_DEVICE_HUNG deliberately-stale");
   string hitch=" WARN larp_gpu::host: hitch: frame interval exceeded threshold dt_ms=76.2 pso_wait_ms=21.7 draws=5020 making=1";
   rows.AppendLine(at.AddSeconds(2).ToString("o")+hitch.Replace("5020","13"));
   rows.AppendLine(at.AddSeconds(3).ToString("o")+hitch.Replace("21.7","1.8"));
   rows.AppendLine(at.AddSeconds(4).ToString("o")+hitch);
   rows.AppendLine(at.AddSeconds(5).ToString("o")+" WARN larp_gpu::pipeline::make: host pipeline workers: low Windows memory headroom, throttling bulk compile");
   for(int i=1;i<=26;i++)rows.Append(Frame(at.AddSeconds(i*5),110,75).Replace("[stderr] ",""));
   File.WriteAllText(log,rows.ToString());
   var session=OpenSession(folder,"vodka",pid,at,true);
   const string window="Americas | VODKA 20 fps 50.0 ms/frame 4710 draws/frame";
   var live=session.Poll(new Snapshot(),at.AddSeconds(131),window);
   var end=session.Stop(at.AddSeconds(133),0);
   Assert(live.screen=="2560x1440"&&live.fps==22&&end.samples==25&&end.error==""&&end.screen==live.screen,"raw desktop frames and size");
   Assert(live.compileThrottled&&end.pipelineHitches==1&&live.worstPipelineWaitMs==21.7&&end.hitches==0,"pipeline diagnostics");
   Assert(!end.tune&&File.ReadAllText(good)=="untouched","no classic tuning or backup during desktop sessions");
   Assert(OpenSession(folder,"vodka",pid,at,false).Stop(at.AddSeconds(134),0).samples==25,"desktop handoff before signal");
   var silent=new Session(Path.Combine(folder,"WindowSample"),"vodka",null,at,true);
   Assert(silent.Poll(new Snapshot(),at.AddSeconds(1),window.Replace("4710","904")).fps<0,"skip menus");
   Assert(silent.Poll(new Snapshot(),at.AddSeconds(2),window.Replace("50.0","10")).fps<0,"skip mismatched readings");
   Assert(silent.Poll(new Snapshot(),at.AddSeconds(3),window).fps==20,"window base FPS");
   var estimate=silent.Stop(at.AddSeconds(4),0);
   Assert(estimate.fps==20&&estimate.samples==0&&!estimate.tune&&estimate.p95<0,"window readings excluded from interval stats");
   File.WriteAllText(good,profile);
  }
  static void Verify(){
   var folder=Path.Combine(Output,"QA","Telemetry-"+Guid.NewGuid().ToString("N").Substring(0,8));
   var data=Path.Combine(folder,"KMode");Directory.CreateDirectory(data);
   var log=Path.Combine(folder,"example.log");
   var now=DateTime.UtcNow.AddHours(-2);var idle=Idle();
   Assert(idle.cpu>=0&&idle.cpu<=100&&idle.ramTotal>0&&idle.ramFree>=0,"hardware checks");
   File.WriteAllText(Path.Combine(folder,"profiles.json"),"{\"Screen\":0,\"Monitor\":{},\"Laptop\":{}}");
   File.WriteAllText(log,Stamp(now.AddMinutes(-2))+"unhandled exception\n[launcher] Play • test.exe\n[stdout] resolution  the title's output size this run: 2560x1440\n");
   var session=new Session(folder,"vodka",log,now);
   File.WriteAllText(Path.Combine(data,"benchmark.request"),"");
   Snapshot current=null;
   for(int i=1;i<=26;i++){
    var t=now.AddSeconds(i*5);
    File.AppendAllText(log,Frame(t,i%2==0?150:110,i%5==0?160:60));
    current=session.Poll(new Snapshot{cpu=37,gpu=55,temp=71,ramTotal=16384,ramFree=1500,vram=3072,vramTotal=8192},t);
    if(i==3)Assert(current.bench==55&&current.samples==2&&current.fps==22,"live/benchmark");
   }
   File.AppendAllText(log,"[launcher] Play finished\n");
   var end=session.Stop(now.AddSeconds(131),0);
   Assert(!end.crash&&end.complete&&end.samples==25&&end.near==13&&end.slow==12&&end.hitches==5&&current.history.Length==25&&current.history[23]==22&&current.history.Last()==30,"session totals");
   Assert(end.tune&&end.screen=="2560x1440"&&end.gpu==55&&end.p95==46.2,"safe tuning");
   Assert(File.Exists(Path.Combine(data,"last-good.json")),"recovery");
   var bench=Json.Deserialize<Snapshot>(File.ReadAllText(Path.Combine(data,"benchmark.json")));
   Assert(bench.seconds==60&&bench.samples==12&&bench.complete,"60-second report");
   var fault=new Session(folder,"vodka",log,now.AddSeconds(200));
   File.AppendAllText(log,Stamp(now.AddSeconds(201))+"ERROR DXGI_ERROR_DEVICE_REMOVED file=C:\\sample\\not-shared\n");
   var problem=fault.Stop(now.AddSeconds(202),-1);
   Assert(problem.crash&&problem.error=="Graphics device lost"&&!Json.Serialize(problem).Contains("not-shared"),"fixed diagnostics");
   var offline=new Snapshot{temp=72,ramFree=400};offline.Evaluate();Assert(offline.issue=="Low free memory","low memory");
   var heat=new Snapshot{thermal=true};heat.Evaluate();Assert(heat.issue.Contains("thermal"),"thermal alert");
   var empty=new Session(folder,"xcl","",now.AddSeconds(200)).Stop(now.AddSeconds(350),0);
   Assert(empty.fps<0&&!empty.tune&&!empty.crash,"unsupported runner");
   VerifyDesktop(folder,now.AddMinutes(12));
   Write(Path.Combine(Output,"QA"),"monitor-test.txt","Passed real sensors, synthetic live stats, 60-second benchmark, metrics, save recovery, memory and thermal warnings, private diagnostics, unsupported runner.\r\n"+Json.Serialize(idle));
  }
 }
}

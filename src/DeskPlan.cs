using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using KModeMonitor;

namespace Coast {
 internal sealed class DeskPicture {
  public int Draw=60,Crowd=40,Traffic=40;
  public bool Ultra=false,Balanced=false,Full=true,Neural=false;
  public int Frames=2,Budget=0;
  public bool Soft=false,Paired=false,QuickStart=false,FastInput=false;
  public NeuralLook Look=new NeuralLook();
  [ScriptIgnore] public int Effective{get{return Neural?(Paired?2:0):Frames;}}
  public void SetNeural(bool on,bool native){
   Neural=on;Paired=on&&native;
  }
  public void SetFrames(int factor,bool native){
   if(Neural&&(factor==0||factor==2&&native)){Paired=factor==2;return;}
   Choose(factor);
  }
  public void Choose(int value){VodkaFrames.Value(value,false);Frames=value;Neural=Paired=false;}
  public void Check(){
   VodkaFrames.Value(Frames,Neural,Paired);
   if(Look==null)Look=new NeuralLook();Look.Check();
   if(Budget<0||Budget>2)throw new InvalidDataException("Choose a valid VRAM setting.");
   if(!new[]{40,60,80}.Contains(Draw)||!new[]{25,40,65}.Contains(Crowd)||!new[]{25,40,65}.Contains(Traffic))
    throw new InvalidDataException("Check the saved world detail settings.");
  }
  internal string Render(string current,int limit){
   Check();
   if(!System.Text.RegularExpressions.Regex.IsMatch(current,@"(?im)^\[picture\]\s*$"))throw new IOException("Open VODKA and save picture settings first.");
   var edits=new Dictionary<string,string>{
    {"upscaler","dlss"},{"upscaler_mode",Balanced?"balanced":Ultra?"ultra quality":"quality"},{"upscaler_sharpening","0.2"},
    {"frame_generator","dlss"},{"reflex","on"},{"frame_rate",limit.ToString()},
    {"ray_reconstruction","on"},{"raw_reflections","off"},
    {"texture_detail",Full&&Budget!=2?"full":"1 level down"},{"draw_scale",Draw+"%"},{"crowd_density",Crowd+"%"},
    {"traffic_density",Traffic+"%"},{"motion_blur","off"},{"perf_overlay","off"},{"perf_alerts","off"}
   };
   foreach(var edit in edits)current=Sync.SetIni(current,edit.Key,edit.Value);
   return VodkaFrames.Apply(current,Frames,Neural,Paired,Look);
  }
 }
 internal sealed class DeskPlan {
  public bool KeepDlss=false,Capture=true;
  public DeskPicture InternalPicture=new DeskPicture(),ExternalPicture=new DeskPicture();
  internal DeskPicture Picture(int display){return display==0?InternalPicture:ExternalPicture;}
  internal void ApplyPicture(int display){
   var change=PictureChange(display);
   if(change!=null)Sync.CommitPicture(change);
  }
  Sync.Change PictureChange(int display){
   if(!KeepDlss)return null;
   if(!Machine.Dlss||!Machine.Gen)throw new IOException("Check your NVIDIA GPU or switch off automatic graphics in Graphics.");
   string reason=Check();if(reason!="")throw new IOException(reason);
   foreach(var dll in new[]{@"dlss\nvngx_dlss.dll",@"dlss\nvngx_dlssd.dll",@"streamline\nvngx_dlssg.dll",@"streamline\sl.reflex.dll"})
    if(!File.Exists(Path.Combine(Sync.V,dll)))throw new IOException("Repair DLSS and Streamline in VODKA before using this preset.");
   if(Picture(display).Neural)VodkaFrames.CheckModel(Picture(display).Paired);
   var before=File.ReadAllBytes(Sync.Files[1]);
   string s=new System.Text.UTF8Encoding(false,true).GetString(before).TrimStart('\uFEFF');
   string result=Picture(display).Render(s,Cap(display));
   if(result==s)return null;
   var after=Sync.Bytes(result,before.Take(3).SequenceEqual(new byte[]{239,187,191}));
   return new Sync.Change{Id=1,Before=before,After=after};
  }
  // Uses the same translation and request as Play, without committing files or starting a process.
  internal string Review(List<Output> outputs){
   string failure=Check();if(failure!="")throw new IOException(failure);
   var rows=new List<string>();
   for(int index=0;index<2;index++){
    string size=index==0?"1080p":"1440p";
    var p=Picture(index);
    var planned=PictureChange(index);
    if(!outputs.Any(x=>x.Match==index)){rows.Add(size+"   ·   Display disconnected");continue;}
    var copy=(DeskPlan)MemberwiseClone();copy.Auto=false;copy.Screen=index;
    var request=copy.Prepare(outputs);
    var env=request.EnvironmentVariables;
    string mode="VODKA settings";
    if(KeepDlss){
     mode=p.Neural?(p.Paired?"Neural + 2×":"Neural only"):p.Frames>0?p.Frames+"× FG":"FG off";
     if(!p.Neural&&p.Effective==0){
      var directIni=planned==null?File.ReadAllText(Sync.Files[1]):System.Text.Encoding.UTF8.GetString(planned.After);
      if(env.ContainsKey("LARP_MFG_UNLOCKER")||env.ContainsKey("LARP_DLSS_INT8_FG")||
       !System.Text.RegularExpressions.Regex.IsMatch(directIni,@"(?im)^[ \t]*frame_generation[ \t]*=[ \t]*off\b")||
       System.Text.RegularExpressions.Regex.IsMatch(directIni,@"(?im)^[ \t]*neural_rendering[ \t]*=[ \t]*on\b")||
       !System.Text.RegularExpressions.Regex.IsMatch(directIni,@"(?im)^[ \t]*reflex[ \t]*=[ \t]*on\b"))
       throw new InvalidDataException(size+" could not verify the controls profile.");
     }
     if(p.Neural){
      var ini=planned==null?File.ReadAllText(Sync.Files[1]):System.Text.Encoding.UTF8.GetString(planned.After);
      foreach(var expected in new[]{"frame_generation="+(p.Paired?"2x":"off"),"neural_rendering=on","neural_rendering_passes=1x",
       "frame_generator=dlss","reflex=on","neural_rendering_style="+p.Look.Style,"neural_rendering_strength="+p.Look.Strength}){
       var pair=expected.Split('=');
       if(!System.Text.RegularExpressions.Regex.IsMatch(ini,@"(?im)^[ \t]*"+pair[0]+@"[ \t]*=[ \t]*"+pair[1]+@"[ \t]*(?:[;#].*)?\r?$"))
        throw new InvalidDataException(size+" has a conflicting setting for "+pair[0]);
      }
      if(env.ContainsKey("LARP_MFG_UNLOCKER")||env.ContainsKey("LARP_NR_DIRECT_LEGACY")||env.ContainsKey("LARP_DLSS_INT8_FG"))
       throw new InvalidDataException("An incompatible frame generation option was requested.");
     }
    }
    if(env["LARP_RESOLUTION"]!=(index==0?"1920x1080":"2560x1440")||env["LARP_FRAME_RATE"]!=Cap(index).ToString()||
       env["LARP_LAZY_PIPELINES"]!=(p.QuickStart?"1":"0")||env["LARP_GAME_DIR"]!=Integrations.GameDir||
       p.FastInput&&env["LARP_FRAME_PACING"]!="0")
     throw new InvalidDataException("Display and runtime settings differ. Rescan game files.");
    rows.Add(size+"   ·   "+Cap(index)+" FPS   ·   "+mode+"   ·   "+(p.FastInput?"Faster controls":p.QuickStart?"Quick start":"Smooth play"));
   }
   return String.Join(Environment.NewLine,rows);
  }
  public bool AutoClose=true, Offline=true, Quiet=true, Auto=true;
  public bool Focus{get{return AutoClose||Offline;}}
  public int Delay=0, Screen=0, LaptopCap=60, MonitorCap=60;
  public Dictionary<string,bool> Selected=new Dictionary<string,bool>();
  internal static string Settings {get{return Path.Combine(Sync.Root,@"KMode\desk.json");}}
  static readonly int[] Caps={30,40,60};
  internal static DeskPlan Load(string file){
   DeskPlan p=new DeskPlan();
   if(File.Exists(file)){
    p=new JavaScriptSerializer().Deserialize<DeskPlan>(File.ReadAllText(file));
    if(p==null||p.Selected==null)throw new InvalidDataException("Can't read the Game Mode preferences.");
   }
   if(!Caps.Contains(p.LaptopCap))p.LaptopCap=60;
   if(!Caps.Contains(p.MonitorCap))p.MonitorCap=60;
   if(p.Screen!=1)p.Screen=0;
   p.Quiet=true;p.Delay=0;
   if(p.InternalPicture==null)p.InternalPicture=new DeskPicture();
   if(p.ExternalPicture==null)p.ExternalPicture=new DeskPicture();
   p.InternalPicture.Check();p.ExternalPicture.Check();
   bool fresh=!File.Exists(file);
   foreach(var app in App.Apps)if(!p.Selected.ContainsKey(app.key))p.Selected[app.key]=fresh;
   return p;
  }
  internal void Save(string file){
   Sync.Put(file,Sync.Bytes(new JavaScriptSerializer().Serialize(this),false));
  }
  internal int Pick(List<Output> screens){return Auto?Output.Decide(screens,false,Screen):Screen;}
  internal int Cap(int i){return i==0?LaptopCap:MonitorCap;}
  internal int Threshold(int i){return i==0?1024:1536;}
  internal static string Runtime{get{return Path.Combine(Sync.V,"vodka.exe");}}
  internal static string Title{get{return Path.Combine(Integrations.GameDir,"game_scarlett_master.exe");}}
  internal static string Check(){
   try{
    if(!Sync.Watching())return "Game Mode is missing. Run setup again.";
    if(!File.Exists(Integrations.VConfig)||!File.Exists(Sync.Targets[0]))return "Set up the VODKA folder in Game files.";
    Official.CheckGame();
    return "";
   }catch(IOException e){return e.Message;}
   catch{return "Open VODKA and check its game and data folders.";}
  }
  internal static string ConsoleName(string value){
   if(value!="series-s"&&value!="series-x")throw new InvalidDataException("Choose Series S or X in VODKA before starting.");
   return value;
  }
  internal ProcessStartInfo Prepare(List<Output> screens){
   int profile=Pick(screens);
   var target=screens.FirstOrDefault(s=>s.Match==profile);
   if(target==null)throw new IOException("Connect the selected screen or use Auto detect.");
   string issue=Check();
   if(issue!="")throw new IOException(issue);
   var cfg=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(Integrations.VConfig));
   var launch=(Dictionary<string,object>)cfg["launch"];
   var paths=(Dictionary<string,object>)cfg["paths"];
   string console=ConsoleName((string)launch["console"]);
   var start=new ProcessStartInfo(Runtime,"run \""+Title+"\" --execute --console "+console){
    WorkingDirectory=Sync.V,UseShellExecute=false,CreateNoWindow=true};
   var env=start.EnvironmentVariables;
   env["LARP_DATA_DIR"]=Integrations.VData;
   env["LARP_GAME_DIR"]=Integrations.GameDir;
   object cache;
   if(paths.TryGetValue("cacheDir",out cache)&&cache is string&&Path.IsPathRooted((string)cache)&&Directory.Exists((string)cache))
    env["LARP_CACHE_DIR"]=(string)cache;
   else if(Directory.Exists(Path.Combine(Sync.V,"cache")))env["LARP_CACHE_DIR"]=Path.Combine(Sync.V,"cache");
   foreach(var entry in new Dictionary<string,string>{{"DLSS_PATH","dlss"},{"STREAMLINE_DIR","streamline"},{"FSR_PATH","fsr"}}){
    string folder=Path.Combine(Sync.V,entry.Value);
    if(Directory.Exists(folder))env["LARP_"+entry.Key]=folder;
   }
   object enabled,library;
   var local=Path.Combine(Sync.V,@"mfg\MFGUnlocker.dll");
   env.Remove("LARP_NR_DIRECT_LEGACY");
   env.Remove("LARP_MFG_UNLOCKER");
   // Ada and Blackwell have a native 2x path. Never carry an unlocker into a neural session.
   var pic=Picture(profile);
   bool nativeOnly=KeepDlss&&(pic.Neural||pic.Frames<=2);
   if(!KeepDlss){
    string ini=File.ReadAllText(Sync.Files[1]);
    nativeOnly=System.Text.RegularExpressions.Regex.IsMatch(ini,@"(?im)^\s*neural_rendering\s*=\s*on\b")||
     System.Text.RegularExpressions.Regex.IsMatch(ini,@"(?im)^\s*frame_generation\s*=\s*(off|2x)\b");
   }
   if(nativeOnly)env.Remove("LARP_DLSS_INT8_FG");
   if(KeepDlss&&pic.Neural){
    VodkaFrames.CheckModel(pic.Paired);
   }
   if(!nativeOnly&&launch.TryGetValue("useMfgUnlocker",out enabled)&&true.Equals(enabled)&&
      launch.TryGetValue("mfgUnlocker",out library)&&String.Equals(library as string,local,StringComparison.OrdinalIgnoreCase)&&File.Exists(local))
    env["LARP_MFG_UNLOCKER"]=local;
   SetVideo(start,target);
   DeskBudget.Apply(start,pic.Budget,Machine.CanRT?Machine.Video:0);
   // The direct runtime normally emits warnings only. Request just the
   // channels that provide frame times, cache counters and DLSS status.
   if(Capture)env["RUST_LOG"]="warn,larp_gpu::host=info,larp_gpu::pipeline::blobs=info,larp_gpu::dlss::nr=info,larp_gpu::dlssfg=info,larp_gpu::reflex=info,larp_gpu::frame::cadence=info";
   if(pic.Soft)env["LARP_SECONDARY_MIP_BIAS"]="soft";
   return start;
  }
  void SetVideo(ProcessStartInfo start,Output target){
   int i=target.Match;
   if(i<0)throw new ArgumentException("Choose a 1080p or 1440p output.");
   var env=start.EnvironmentVariables;
   env["LARP_DISPLAY"]=target.Name;
   env["LARP_WINDOW_MEMORY"]="0";
   env["LARP_RESOLUTION"]=target.W+"x"+target.H;
   env["LARP_FRAME_RATE"]=Cap(i).ToString();
   // Disable only the optional smoothness delay for this game process.
   // Leave the hardware limiter, Reflex scheduling and global settings intact.
   if(Picture(i).FastInput)env["LARP_FRAME_PACING"]="0";
   env["LARP_PERF_OVERLAY"]="off";
   env["LARP_PIPELINE_BANNER"]="startup";
   env["LARP_LAZY_PIPELINES"]=Picture(i).QuickStart?"1":"0";
   env["LARP_HOST_RAM_FLOOR_MB"]=Threshold(i).ToString();
   env["LARP_IN_WORLD_PIPELINE_WORKERS"]="2";
  }
  internal static void Verify(){
   string testFile=Path.Combine(Sync.Root,@"KMode\QA\desk-"+Guid.NewGuid().ToString("N")+".json");
   try{
    DeskPlan plan=Load(testFile);
    Action<bool,string> check=(ok,s)=>{if(!ok)throw new Exception(s);};
    check(plan.Selected.Count==App.Apps.Length&&plan.Selected.Values.All(x=>x)&&plan.Focus&&plan.Offline,"Fresh selection");
    plan.AutoClose=false;check(plan.Focus,"Wi-Fi alone");plan.Offline=false;check(!plan.Focus,"Normal launch");
    plan.AutoClose=true;check(plan.Focus,"Apps alone");plan.Selected["Chrome"]=false;plan.MonitorCap=40;plan.Save(testFile);plan=Load(testFile);
    check(!plan.Selected["Chrome"]&&plan.MonitorCap==40&&plan.LaptopCap==60,"Preferences round trip");
    var json=new JavaScriptSerializer();
    var saved=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(testFile));
    check((bool)saved["Focus"]&&(bool)saved["AutoClose"]&&!(bool)saved["Offline"],"Session helper flags");
    plan.AutoClose=false;plan.Save(testFile);
    saved=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(testFile));
    check(!(bool)saved["Focus"],"Normal launch helper flag");
    var laptop=new Output{Name=@"\\.\DISPLAY1",Main=true,W=1920,H=1080};
    var qhd=new Output{Name=@"\\.\DISPLAY2",W=2560,H=1440};
    var screens=new List<Output>{laptop};
    check(plan.Pick(screens)==0,"Laptop fallback");screens.Add(qhd);
    check(plan.Pick(screens)==1,"Prefer monitor");plan.Auto=false;
    check(plan.Pick(screens)==0,"Laptop pin");
    foreach(Output display in screens){
     var psi=new ProcessStartInfo{UseShellExecute=false};
     plan.SetVideo(psi,display);var env=psi.EnvironmentVariables;
     check(env["LARP_DISPLAY"]==display.Name&&env["LARP_RESOLUTION"]==(display==laptop?"1920x1080":"2560x1440")&&
       env["LARP_FRAME_RATE"]==(display==laptop?"60":"40")&&env["LARP_HOST_RAM_FLOOR_MB"]==(display==laptop?"1024":"1536")&&
       env["LARP_LAZY_PIPELINES"]=="0"&&env["LARP_PERF_OVERLAY"]=="off","Profile mismatch");
    }
    plan.ExternalPicture.FastInput=true;
    plan.Save(testFile);plan=Load(testFile);
    foreach(Output display in screens){
     var inputTest=new ProcessStartInfo{UseShellExecute=false};
     inputTest.EnvironmentVariables["LARP_FRAME_PACING"]="1";
     plan.SetVideo(inputTest,display);
     check(inputTest.EnvironmentVariables["LARP_FRAME_PACING"]==(display==qhd?"0":"1"),"Per-display input response");
    }
    plan.ExternalPicture.FastInput=false;
    plan.KeepDlss=true;plan.ExternalPicture.Ultra=true;plan.ExternalPicture.Draw=80;
    plan.Save(testFile);plan=Load(testFile);
    string ini="[picture]\r\nupscaler = fsr\r\nneural_rendering = on\r\nframe_generation = 3x\r\nhdr = off\r\n\r\n[untested]\r\nother = saved\r\n";
    foreach(int i in new[]{0,1}){
     var pic=plan.Picture(i);string applied=pic.Render(ini,plan.Cap(i));
     check(plan.KeepDlss&&applied.Contains(i==0?"upscaler_mode = quality":"upscaler_mode = ultra quality")&&
      applied.Contains(i==0?"draw_scale = 60%":"draw_scale = 80%")&&applied.Contains("neural_rendering = off")&&
      applied.Contains("reflex = on")&&applied.Contains("frame_generation = 2x")&&applied.Contains("ray_reconstruction = on")&&
      applied.Contains("hdr = off")&&applied.Contains("other = saved")&&pic.Render(applied,plan.Cap(i))==applied,"RTX profile persistence");
    }
    plan.ExternalPicture.Budget=2;plan.ExternalPicture.Soft=true;
    plan.Save(testFile);plan=Load(testFile);
    var reduced=plan.ExternalPicture.Render(ini,40);
    check(plan.ExternalPicture.Soft&&!plan.InternalPicture.Soft&&plan.InternalPicture.Budget==0&&
     reduced.Contains("texture_detail = 1 level down")&&plan.ExternalPicture.Full&&
     plan.ExternalPicture.Render(reduced,40)==reduced,"Low VRAM override and isolation");
    plan.ExternalPicture.Budget=1;
    check(plan.ExternalPicture.Render(reduced,40).Contains("texture_detail = full"),"Restore full texture preference");
    foreach(int factor in VodkaFrames.Choices){
     var desktop=plan.ExternalPicture;desktop.Choose(factor);
     string variant=desktop.Render(ini,60);
     check(variant.Contains("frame_generation = "+(factor==0?"off":factor+"x"))&&variant.Contains("neural_rendering = off"),"FG choice");
     desktop.Neural=true;
     variant=desktop.Render(variant,60);
     check(variant.Contains("frame_generation = off")&&variant.Contains("neural_rendering = on")&&
      variant.Contains("neural_rendering_passes = 1x")&&desktop.Render(variant,60)==variant,"Neural interlock");
     plan.Save(testFile);plan=Load(testFile);
     check(plan.ExternalPicture.Neural&&plan.ExternalPicture.Frames==factor&&!plan.InternalPicture.Neural&&plan.InternalPicture.Frames==2,"Profile isolation");
    }
    var mix=plan.ExternalPicture;
    mix.SetNeural(true,true);
    mix.Look.Strength="80%";mix.Look.Style="cinematic";
    plan.Save(testFile);plan=Load(testFile);mix=plan.ExternalPicture;
    var pair=mix.Render(ini,40);
    check(mix.Paired&&mix.Effective==2&&mix.Frames==4&&pair.Contains("frame_generation = 2x")&&
     pair.Contains("neural_rendering = on")&&pair.Contains("neural_rendering_passes = 1x")&&
     pair.Contains("neural_rendering_style = cinematic")&&pair.Contains("neural_rendering_strength = 80%")&&
     pair.Contains("neural_rendering_auto_mask = on")&&pair.Contains("neural_rendering_local_tone = 0%")&&
     pair.Contains("neural_rendering_skin_detail = auto")&&pair.Contains("neural_rendering_preset = auto")&&
     pair.Contains("neural_rendering_detail = 50%")&&pair==mix.Render(pair,40)&&
     plan.InternalPicture.Look.Style=="natural","Neural tuning round-trip");
    mix.Look.Detail="40%";mix.Look.Skin="20%";mix.Look.Tone="80%";mix.Balanced=true;
    var migrated=mix.Render(ini,30);
    check(migrated.Contains("neural_rendering_detail = 50%")&&migrated.Contains("neural_rendering_local_tone = 75%")&&
      migrated.Contains("neural_rendering_skin_detail = 25%")&&migrated.Contains("upscaler_mode = balanced"),"Detail values and balanced DLSS");
    mix.Balanced=false;
    mix.SetFrames(0,true);check(mix.Effective==0&&mix.Neural,"Neural only");
    mix.SetFrames(2,true);check(mix.Effective==2&&mix.Paired&&mix.Frames==4,"Restore paired mode");
    mix.SetNeural(false,false);check(mix.Effective==4&&!mix.Paired,"Remember regular frames");
    mix.SetNeural(true,true);mix.SetFrames(3,true);
    check(!mix.Neural&&mix.Effective==3,"Prevent 3x combination");
    mix.SetNeural(true,true);mix.SetFrames(4,true);
    check(!mix.Neural&&mix.Effective==4,"Prevent 4x combination");
    mix.QuickStart=true;
    var quick=new ProcessStartInfo{UseShellExecute=false};plan.SetVideo(quick,qhd);
    check(quick.EnvironmentVariables["LARP_LAZY_PIPELINES"]=="1"&&!plan.InternalPicture.QuickStart,"Per-screen pipeline mode");
    mix.QuickStart=false;
    const string ada="NVIDIA RTX 5000 Ada Generation Laptop GPU";
    check(VodkaFrames.PairProblem(ada,62140,"0.9.2",true,true)==""&&
      VodkaFrames.PairProblem(ada,61087,"0.9.2",true,true)!=""&&
      VodkaFrames.PairProblem("NVIDIA RTX 5000",62140,"0.9.2",true,true)!=""&&
      VodkaFrames.PairProblem(ada,62140,"0.7.6",true,true)!=""&&
      VodkaFrames.PairProblem(ada,62140,"0.9.2",false,true)!=""&&
      VodkaFrames.PairProblem(ada,62140,"0.9.2",true,false)!="","Hardware and runtime gates");
    bool invalid=false;try{VodkaFrames.Value(9,false);}catch(InvalidDataException){invalid=true;}
    check(invalid,"Invalid multiplier");
    bool rejected=false;try{ConsoleName("bad --other");}catch(InvalidDataException){rejected=true;}
    check(rejected,"Console validation");
    string summary="Both screens, memory tiers, texture settings, Off/2x/3x/4x, DLSS 5 + native 2x, single pass, tuning and pipeline preferences passed.";
    string issue=Check();
    if(issue==""){
     plan.Screen=1;
     plan.ExternalPicture.Neural=false;
     // Request construction remains testable without installing the optional model.
     if(Machine.Dlss&&VodkaFrames.HasNeuralModel())plan.ExternalPicture.SetNeural(true,VodkaFrames.PairIssue()=="");
     plan.ExternalPicture.Frames=2;
     var neuralRequest=plan.Prepare(screens);
     check(!neuralRequest.EnvironmentVariables.ContainsKey("LARP_MFG_UNLOCKER")&&
      !neuralRequest.EnvironmentVariables.ContainsKey("LARP_NR_DIRECT_LEGACY"),"Neural launch compatibility");
     plan.ExternalPicture.Choose(0);plan.ExternalPicture.FastInput=true;
     var direct=plan.Prepare(screens);
     string testResponse=plan.ExternalPicture.Render(ini,plan.MonitorCap);
     check(!direct.EnvironmentVariables.ContainsKey("LARP_MFG_UNLOCKER")&&
      direct.EnvironmentVariables["LARP_FRAME_PACING"]=="0"&&testResponse.Contains("reflex = on")&&
      testResponse.Contains("frame_generation = off")&&testResponse.Contains("neural_rendering = off"),"Responsive mode");
     plan.ExternalPicture.Choose(3);
     plan.ExternalPicture.Budget=2;
     var psi=plan.Prepare(screens);
     check(psi.EnvironmentVariables["LARP_SECONDARY_MIP_BIAS"]=="soft"&&psi.EnvironmentVariables["LARP_RR_PREWARM_SR"]=="0","Memory and texture flags");
     check(psi.FileName==Runtime&&psi.WorkingDirectory==Sync.V&&psi.Arguments.StartsWith("run \""+Title+"\" --execute --console ")&&!psi.UseShellExecute,"VODKA request");
     check(psi.EnvironmentVariables["RUST_LOG"].Contains("larp_gpu::host=info"),"Direct log detail");
     summary+="\r\nVODKA paths checked. Launch request prepared only.";
    }else summary+="\r\nLocal VODKA preflight unavailable. "+issue;
    File.WriteAllText(Path.Combine(Sync.Root,@"KMode\QA\DeskTests.txt"),summary);
   }finally{if(File.Exists(testFile))File.Delete(testFile);}
  }
 }
}

using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Diagnostics;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Runtime.InteropServices;
namespace Coast {
 public class Profile {
  public string Preset="Custom",Ray="keep";
  public int Cap=30, Distance=60, Crowd=50, Traffic=50;
  public bool Generation=true, Reflex=true, Full=true, Blur=false, Vertical=false, HDR=false;
  public bool Windowed=false;
  public int VodkaFactor=-1;
  public bool Neural=false,NeuralPair=false;
  [ScriptIgnore] public int PreferredFactor{get{return VodkaFactor<0?(Generation?2:0):VodkaFactor;}}
  public int Factor(int launcher){return launcher==0?(Neural?(NeuralPair?2:0):PreferredFactor):(Generation?2:0);}
  public string FrameText(int launcher){return Factor(launcher)==0?"Off":Factor(launcher)+"×";}
  public string Sharp="default",Hud="default",Gamma="default",Placement="default";
  public int Workers=8;
  public string Budget="default";
  public Dictionary<string,string> VDetail=new Dictionary<string,string>();
  public Dictionary<string,string> Detail=new Dictionary<string,string>();
  [ScriptIgnore] public bool Quality{get{string mode;return VDetail!=null&&VDetail.TryGetValue("upscaler_mode",out mode)&&mode=="quality";}}
  public static Profile New(bool monitor){return monitor? new Profile{Distance=50,Crowd=40,Traffic=40}:new Profile();}
  public void Check(){
   if(VodkaFactor!=-1)VodkaFrames.Value(VodkaFactor,Neural);
   if(!new[]{"keep","off","hardware"}.Contains(Ray))throw new InvalidDataException("Unknown ray tracing mode.");
   if(!new[]{"default","0.1","0.2","0.3","0.4","0.5","0.6","0.7","0.8","0.9","1","off"}.Contains(Sharp)||
    !new[]{"default","50%","75%","100%","125%","150%"}.Contains(Hud)||!new[]{"default","centered","screen edges"}.Contains(Placement)||
    !Regex.IsMatch(Budget??"",@"^(default|[1-9][0-9]{0,6})$")||!Regex.IsMatch(Gamma??"",@"^(default|[0-9]|[12][0-9]|30)$")||!new[]{0,4,6,8}.Contains(Workers))throw new InvalidDataException("A display setting needs to be reset.");
   if(!new[]{30,40,60}.Contains(Cap)||!Sync.DistanceSteps.Contains(Distance)||
    !Sync.DensitySteps.Contains(Crowd)||!Sync.DensitySteps.Contains(Traffic))
    throw new InvalidDataException("A profile contains unsupported settings.");
  }
 }
 public class Options {
  public int Launcher=0,Screen=0;
  public bool FullScreen=true,PreferVodka=true,FollowMain=false,CheckOfficial=true;
  public bool Motion=true,Splash=true,Gamepad=true,Adaptive=true,LazyStart=true,Quiet=true,AutoInstall=false,AutoStage=false,AutoBackup=true,KeepLive=false;
  public string Observed="",LastFailure="";
  public bool Focus=false,AllSync=true,Confirm=true,Night=false,Minimize=true,Overlay=false,Intro=true,Async=true,Banner=true,Remember=true;
  public int Delay=5;
  public string Skin="chalk",Prepare="balanced",Runner="xcl",Lang="en";
  public bool Weather=false,Rain=false,Triggers=true,Haptics=true;public bool AutoUpdate=false;public bool Recommended=true,Review=true,SeriesS=false,LCIntro=false;
  public Dictionary<string,bool> Selected=new Dictionary<string,bool>{{"ChatGPT",true},{"Chrome",true},{"Teams",true},{"Spotify",true},{"Discord",true},{"Edge",false},{"Firefox",false},{"Brave",false},{"Telegram",false},{"Slack",false}};
  public Dictionary<string,string> ConsoleMode=new Dictionary<string,string>(),RunnerGpu=new Dictionary<string,string>();
  public string Console(){return ConsoleMode.ContainsKey(Runner)?ConsoleMode[Runner]:"off";}
  public string GPU(){return RunnerGpu.ContainsKey(Runner)?RunnerGpu[Runner]:"off";}
  public bool Automatic=true,Offline=true,CloseApps=true,Extra=true;
  public Profile Laptop=Profile.New(false),Monitor=Profile.New(true);
  [ScriptIgnore] public Profile Current{get{return Screen==0?Laptop:Monitor;}}
  [ScriptIgnore] public string Size{get{return Screen==0?"1920x1080":"2560x1440";}}
  public void Check(){if(!Sync.ValidRunner(Runner)||!Sync.Skins.Contains(Skin)||!Sync.Langs.Contains(Lang)||!new[]{"full","balanced","fast"}.Contains(Prepare)||
   !new[]{0,5,10,20}.Contains(Delay)||ConsoleMode.Any(e=>!new[]{"x","s","off"}.Contains(e.Value))||RunnerGpu.Any(e=>!new[]{"nvidia","amd","off"}.Contains(e.Value)))throw new InvalidDataException("Some saved launcher choices are unsupported.");
   if(Launcher<0||Launcher>2||Screen<0||Screen>1)throw new InvalidDataException("Invalid selection.");Laptop.Check();Monitor.Check();}
 }
 static class Sync {
  public static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
  public static string V="",L="",A="";
  public static string Conf=Path.Combine(Root,"profiles.json");
  public static string Back=Path.Combine(Root,"KMode","Saves");
  public static string America=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AmericasLauncher","config.json");
  public static string[] IDs={"xcl","mandy","cgbj","revictory","leila","custom","custom2","custom3"};
  public static string[] Labels={"XCL","Mandy","CGBJ","ReVIctory","Leila","Custom 1","Custom 2","Custom 3"};
  public const string Community="cnf:community";
  public static bool SupportsCommunity(){
   Version version;
   return Version.TryParse(Integrations.Current(1),out version)&&version>=new Version(3,4,7)&&
    Ready(2)&&File.Exists(Path.Combine(L,"series-x.cmd"))&&File.Exists(Path.Combine(L,"series-s.cmd"))&&File.Exists(Path.Combine(L,"game-dir.txt"));
  }
  public static bool ValidRunner(string id){return id==Community||id!=null&&Regex.IsMatch(id,@"^[a-zA-Z0-9._-]{0,64}$");}
  public static List<KeyValuePair<string,string>> RunnerChoices(){
   var list=new List<KeyValuePair<string,string>>{new KeyValuePair<string,string>("","Use Americas selection")};
   if(!Testing&&SupportsCommunity())list.Add(new KeyValuePair<string,string>(Community,"CNF / Community"));
   string file=Path.Combine(A,@"Data\runners.json");
   if(!Testing&&File.Exists(file)){
    try{
     if(new FileInfo(file).Length>2097152)return list;
     foreach(var row in json.Deserialize<Dictionary<string,object>[]>(File.ReadAllText(file))){
      if(!row.ContainsKey("id")||!row.ContainsKey("name"))continue;
      var id=row["id"] as string;var name=row["name"] as string;
      if(ValidRunner(id)&&!String.IsNullOrWhiteSpace(name)&&name.Length<=90&&!name.Any(Char.IsControl)&&list.All(x=>x.Key!=id))
       list.Add(new KeyValuePair<string,string>(id,name));
     }
    }catch{}
    return list;
   }
   for(int i=0;i<IDs.Length;i++)list.Add(new KeyValuePair<string,string>(IDs[i],Labels[i]));
   return list;
  }
  public static string[] Langs={"en","es","fr","ru","tr"},Skins={"chalk","obsidian","ember","zinc","paper"};
  public static int[] DistanceSteps={20,30,40,50,60,70,80,90,100,125,150},DensitySteps={0,10,25,40,50,65,75,85,100,125,150};
  public static string[] Presets={"full","balanced","fast"};
  public static bool Testing=false;
  public static T Clone<T>(T x){return json.Deserialize<T>(json.Serialize(x));}
  public static string[] Targets{get{return new[]{V+@"\vodka-launcher.exe",A+@"\AmericasLauncher.exe",L+@"\bin\larp.exe"};}}
  public static string[] Files{get{return new[]{Testing?V+@"\launcher-config.json":Integrations.VConfig,Testing?V+@"\data\7952987A\settings.ini":Path.Combine(Integrations.VData??"",@"7952987A\settings.ini"),L+@"\options.ini",L+@"\data\7952987A\settings.ini"};}}
  static JavaScriptSerializer json=new JavaScriptSerializer();
  // Framework reflection can reorder fields after loading an older profile.
  // Compare user settings by key so an identical profile stays untouched.
  static object Ordered(object input){
   var map=input as IDictionary<string,object>;
   if(map==null)return input;
   var ordered=new SortedDictionary<string,object>(StringComparer.Ordinal);
   foreach(var pair in map)ordered.Add(pair.Key,Ordered(pair.Value));
   return ordered;
  }
  static string Canonical(string data){return json.Serialize(Ordered(json.DeserializeObject(data)));}
  public static string Format(Options o){o.Check();return Canonical(json.Serialize(o));}
  public static Options Load(){
   var opt=File.Exists(Conf)?json.Deserialize<Options>(File.ReadAllText(Conf)):new Options();
   if(opt==null)throw new InvalidDataException("No readable profile. Restore the last profile from KMode/Saves.");
   if(!File.Exists(Conf)){Machine.Preset(opt.Laptop,0,false);Machine.Preset(opt.Monitor,0,true);}
   opt.Check();return opt;
  }
  public static int Detect(Options opt){return Output.Decide(Output.Scan(),opt.FollowMain,opt.Screen);}
  public static bool Running(string file){
   foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(file)))using(p){
    try{if(String.Equals(p.MainModule.FileName,file,StringComparison.OrdinalIgnoreCase))return true;}
    catch{return true;}
   }return false;
  }
  public static bool InGame(){return Hub.ActiveRun()||Running(V+@"\vodka.exe")||Running(L+@"\bin\larp.exe")||File.Exists(Path.Combine(Root,"restore.json"));}
  internal static string SetIni(string s,string key,string value,bool extra=false){
   var section=Regex.Match(s,extra?@"(?im)^[ \t]*\[untested\][ \t]*\r?$":@"(?im)^[ \t]*\[(?:picture|video)\][ \t]*\r?$");
   if(extra&&!section.Success)throw new InvalidDataException("The advanced options section is missing.");
   int begin=section.Success?section.Index+section.Length:0;
   int end=s.IndexOf("\n[",begin,StringComparison.Ordinal);
   if(end<0)end=s.Length;
   string part=s.Substring(begin,end-begin);
   Regex pat=new Regex(@"(?im)^([ \t]*"+Regex.Escape(key)+@"[ \t]*=[ \t]*)([^;#\r\n]*?)([ \t]*(?:[;#].*)?\r?)$");
   if(pat.Matches(part).Count==0&&section.Success){
    string nl=s.Contains("\r\n")?"\r\n":"\n";return s.Substring(0,end).TrimEnd('\r','\n')+nl+key+" = "+value+nl+s.Substring(end);
   }
   if(pat.Matches(part).Count!=1)throw new InvalidDataException("Check the "+key+" field in the installed settings. No changes made.");
   return s.Substring(0,begin)+pat.Replace(part,m=>m.Groups[1].Value+value+m.Groups[3].Value)+s.Substring(end);
  }
  public static string Update(string s,int index,Options opts){
   opts.Check();Profile p=opts.Current;
   if(index==0){
    var j=json.Deserialize<Dictionary<string,object>>(s);
    if(!j.ContainsKey("launch")||!j.ContainsKey("theme"))throw new InvalidDataException("Check your VODKA launcher settings.");
    var launch=(Dictionary<string,object>)j["launch"];
    var theme=(Dictionary<string,object>)j["theme"];
    bool changed=false;
    Action<Dictionary<string,object>,string,object> set=(section,key,value)=>{
     if(!section.ContainsKey(key))throw new InvalidDataException("VODKA settings are missing "+key+". Read settings before saving.");
     if(!Object.Equals(section[key],value)){section[key]=value;changed=true;}
    };
    foreach(var a in new Dictionary<string,object>{
      {"resolution",opts.Size},{"weatherFix",opts.Weather},{"rainFix",opts.Rain},{"dsTriggers",opts.Triggers},{"dsHaptics",opts.Haptics},
      {"skipIntro",opts.Intro},{"autoMinimize",opts.Minimize},{"asyncCompute",opts.Async},{"subrenderWorkers",p.Workers},
      {"vsync",p.Vertical},{"allowTearing",!p.Vertical},{"perfOverlay",!opts.Quiet&&opts.Overlay},{"hidePipelineBanner",!opts.Banner},
      {"prepareMode",opts.Prepare}
    })if(a.Key!="perfOverlay"||launch.ContainsKey(a.Key))set(launch,a.Key,a.Value);
    if(launch.ContainsKey("lazyPipelines"))set(launch,"lazyPipelines",opts.LazyStart);
    if(p.Ray!="keep")set(launch,"rt","hardware");
    set(j,"rememberWindowState",opts.Remember);set(theme,"preset",opts.Skin);
    return changed?json.Serialize(j):s;
   }
   if(index==2)return SetIni(SetIni(s,"frame_rate",p.Cap.ToString()),"stream_budget",p.Budget);
   if(index==1){
    s=SetIni(s,"frame_rate",p.Cap.ToString());
    if(Regex.IsMatch(s,@"(?im)^resolution\s*="))s=SetIni(s,"resolution",opts.Size);
    var vodka=VodkaList(s);
    foreach(var v in p.VDetail){
     var setting=vodka.FirstOrDefault(d=>d.Key==v.Key);
     if(setting==null||!setting.Values.Contains(v.Value))throw new InvalidDataException("Check the extra picture choices in VODKA.");
     if(v.Key=="upscaler_mode")continue; // Apply alongside the selected upscaler below.
     if(v.Value!="default"||Regex.IsMatch(s,@"(?im)^"+v.Key+@"\s*="))s=SetIni(s,v.Key,v.Value);
    }
    if(opts.Quiet){s=SetIni(s,"perf_alerts","off");if(Regex.IsMatch(s,@"(?im)^perf_overlay\s*="))s=SetIni(s,"perf_overlay","off");}
    else if(Regex.IsMatch(s,@"(?im)^\s*perf_alerts\s*=\s*off\b"))s=SetIni(s,"perf_alerts","default");
    s=SetIni(s,"draw_scale",p.Distance+"%");
    s=SetIni(s,"crowd_density",p.Crowd+"%");
    s=SetIni(s,"traffic_density",p.Traffic+"%");
    s=SetIni(s,"display_mode",p.Windowed?"windowed":"borderless");
   }else{s=SetIni(s,"resolution",opts.Size);
    if(Value(s,"frame_rate")!="default")s=SetIni(s,"frame_rate",p.Cap.ToString());
    var details=p.Detail.Count>0?DetailList():null;
    foreach(var item in p.Detail){
     var allowed=details.FirstOrDefault(d=>d.Key==item.Key);
     if(allowed==null||!allowed.Values.Contains(item.Value))throw new InvalidDataException("Reset the extra picture choices in LarpCity.");
     s=SetIni(s,item.Key,item.Value,allowed.Experimental);
    }
    s=SetIni(s,"hud_scale",p.Hud);s=SetIni(s,"hud_placement",p.Placement);s=SetIni(s,"gamma",p.Gamma);
   }
   s=SetIni(s,"motion_blur",p.Blur?"on":"off");s=SetIni(s,"hdr",p.HDR?"on":"off");
   if(index==3||p.Sharp!="default"||Regex.IsMatch(s,@"(?im)^upscaler_sharpening\s*="))s=SetIni(s,"upscaler_sharpening",p.Sharp);
   s=SetIni(s,"upscaler",Machine.Dlss||Testing?"dlss":"fsr");s=SetIni(s,"upscaler_mode",index==1&&p.Quality?"quality":"native");
   s=SetIni(s,"frame_generator",Machine.Dlss||Testing?"dlss":"fsr");
   if(index==1){
    if(!Testing&&!Machine.Gen&&(p.PreferredFactor>2||p.Neural))throw new InvalidDataException("Select a supported VODKA graphics mode on this GPU.");
    // Both VODKA views read the look from one per-display editor.
    var look=p.Neural&&!Testing&&File.Exists(DeskPlan.Settings)?DeskPlan.Load(DeskPlan.Settings).Picture(opts.Screen).Look:null;
    s=VodkaFrames.Apply(s,p.PreferredFactor,p.Neural,p.NeuralPair,look);
   }else s=SetIni(s,"frame_generation",p.Generation?"2x":"off");
   s=SetIni(s,"reflex",p.Reflex||index==1&&p.Neural&&p.NeuralPair?"on":"off");s=SetIni(s,"texture_detail",p.Full?"full":"1 level down");
   return s;
  }
  static string Value(string ini,string key){
   var m=Regex.Match(ini,@"(?im)^[ \t]*"+Regex.Escape(key)+@"[ \t]*=[ \t]*([^;#\r\n]+)");
   if(!m.Success)throw new InvalidDataException("Could not read "+key+" from this runner.");
   return m.Groups[1].Value.Trim().ToLowerInvariant();
  }
  public static int ReadProfile(Options opts,int i){
   if(i==1){opts.ConsoleMode.Clear();opts.RunnerGpu.Clear();ImportAmerica(opts);return opts.Screen;}
   var settings=File.ReadAllText(Files[i+1]);
   var other=File.ReadAllText(Files[i]);
   string size=i==0?Regex.Match(other,"\"resolution\"\\s*:\\s*\"([^\"]+)\"").Groups[1].Value:Value(settings,"resolution");
   if(size!="1920x1080"&&size!="2560x1440")throw new InvalidDataException("Only the native 1080p and 1440p sizes can be imported.");
   int index=size=="1920x1080"?0:1;
   Profile p=json.Deserialize<Profile>(json.Serialize(index==0?opts.Laptop:opts.Monitor));
   string cap=Value(i==0?settings:other,"frame_rate");
   if(i==2&&Value(settings,"frame_rate")!="default")cap=Value(settings,"frame_rate");
   if(cap!="default")p.Cap=int.Parse(cap);
   if(i==0){
    p.Distance=int.Parse(Value(settings,"draw_scale").TrimEnd('%'));
    p.Crowd=int.Parse(Value(settings,"crowd_density").TrimEnd('%'));
    p.Traffic=int.Parse(Value(settings,"traffic_density").TrimEnd('%'));
   }
   p.Blur=Optional(settings,"motion_blur","default")=="on";p.HDR=Optional(settings,"hdr","default")=="on";
   p.Sharp=Optional(settings,"upscaler_sharpening","default");
   if(i==0){
    p.VDetail.Clear();foreach(var d in VodkaList(settings))if(d.Values.Contains(d.Current))p.VDetail[d.Key]=d.Current;
    p.Windowed=Optional(settings,"display_mode","borderless")=="windowed";
    var j=json.Deserialize<Dictionary<string,object>>(other);var l=(Dictionary<string,object>)j["launch"];
    if(l.ContainsKey("rt"))p.Ray="hardware";p.Preset="Custom";
    p.Vertical=(bool)l["vsync"];p.Workers=Convert.ToInt32(l["subrenderWorkers"]);
    opts.Weather=(bool)l["weatherFix"];opts.Rain=(bool)l["rainFix"];opts.Triggers=(bool)l["dsTriggers"];opts.Haptics=(bool)l["dsHaptics"];opts.Intro=(bool)l["skipIntro"];opts.Minimize=(bool)l["autoMinimize"];opts.Overlay=l.ContainsKey("perfOverlay")&&(bool)l["perfOverlay"];opts.Banner=!(bool)l["hidePipelineBanner"];opts.Async=(bool)l["asyncCompute"];
    opts.LazyStart=l.ContainsKey("lazyPipelines")&&(bool)l["lazyPipelines"];opts.Prepare=(string)l["prepareMode"];opts.Remember=(bool)j["rememberWindowState"];
    opts.Skin=(string)((Dictionary<string,object>)j["theme"])["preset"];
   }else{
    p.Detail.Clear();foreach(var d in DetailList())if(d.Values.Contains(d.Current))p.Detail[d.Key]=d.Current;
    p.Hud=Value(settings,"hud_scale");p.Placement=Value(settings,"hud_placement");p.Gamma=Value(settings,"gamma");p.Budget=Value(other,"stream_budget");
   }
   string rate=Value(settings,"frame_generation");
   if(i==0){
    if(!new[]{"off","default","2x","3x","4x"}.Contains(rate))throw new InvalidDataException("Unsupported VODKA frame multiplier.");
    p.Neural=Optional(settings,"neural_rendering","off")=="on";
    p.NeuralPair=p.Neural&&rate=="2x";
    if(rate.EndsWith("x")&&!p.Neural)p.VodkaFactor=int.Parse(rate.Substring(0,1));
    else if(!p.Neural)p.VodkaFactor=0;
   }else{
    if(rate!="2x"&&rate!="off"&&rate!="default")throw new InvalidDataException("LarpCity supports 2× generation or Off.");
    p.Generation=rate=="2x";
   }
   p.Full=!Optional(settings,"texture_detail",p.Full?"full":"1 level down").Contains("down");
   p.Reflex=Value(settings,"reflex")!="off";p.Check();
   if(index==0)opts.Laptop=p;else opts.Monitor=p;
   opts.Screen=index;opts.Automatic=false;
   return index;
  }
  public static byte[] Bytes(string s,bool bom){
   var enc=new UTF8Encoding(bom,true);
   return enc.GetPreamble().Concat(enc.GetBytes(s)).ToArray();
  }
  public static void Put(string path,byte[] data){
   string t=path+".tmp-"+Guid.NewGuid().ToString("N");
   try{File.WriteAllBytes(t,data);if(File.Exists(path))File.Replace(t,path,null);else File.Move(t,path);}
   finally{if(File.Exists(t))File.Delete(t);}
  }

  public class Item{
    public string Title,Key,Hint,Current;
    public bool Experimental;
    public string[] Values;
  }
  public static List<Item> VodkaList(string settings){
   var list=new List<Item>();
   Action<string,string,string,string> add=(key,title,hint,values)=>{
    list.Add(new Item{Key=key,Title=title,Hint=hint,Current=Optional(settings,key,"default"),Values=("default|"+values).Split('|')});};
   add("upscaler_mode","Render mode","Quality scales up a lower resolution. Native and Default render at the display resolution.","native|quality");
   add("ray_reconstruction","Ray Reconstruction","Use DLSS to clean up ray-traced reflections on an RTX GPU.","off|on");
   add("panel_scale","Overlay size","Change the size of the F9 information panel.","75%|100%|125%|150%|200%");
   add("first_person","First-person view","Use the character’s viewpoint on foot and while driving. F7 switches views.","off|on");
   add("first_person_fov","First-person field of view","A larger number shows more of the scene.",String.Join("|",Enumerable.Range(70,51)));
   add("gamma","Brightness curve","15 is the game’s standard brightness curve.",String.Join("|",Enumerable.Range(0,31)));
   add("upscaler_sharpener","Sharpening filter","Choose the filter used for DLSS sharpening.","rcas|cas");
   add("motion_blur_limit","Blur limit","Only applies when motion blur is on.","4|8|12|16|24|32");
   add("motion_blur_scale","Blur strength","A lower value softens the blur effect.","0.25|0.5|0.75|1|1.5|2");
   add("taa","Temporal anti-aliasing","Leave this at Default for native DLAA.","0|1|2");
   add("depth_of_field","Depth of field","Off keeps distant objects in focus. Restart to see changes.","off|on");
   add("vignette","Corner shading","Darken the corners of the image.","off|on");
   add("aim_vignette","Shading while aiming","Darken the corners while aiming.","off|on");
   add("dark_edges","Dark edges","Switch back to On if square blocks appear.","off|on");
   add("heat_haze","Heat haze","Shimmer over hot surfaces.","off|on");
   foreach(var d in list.Skip(10))d.Experimental=true;
   return list;
  }
  public static List<Item> DetailList(){
   var result=new List<Item>();
   if(!File.Exists(Files[3]))return result;
   string[] shared={"resolution","frame_rate","upscaler","upscaler_mode","upscaler_sharpening","hud_placement","hud_scale","hdr","frame_generator","frame_generation","reflex","texture_detail","motion_blur","gamma","pipeline_cache_dir","keep_graphics_pipelines","desired_fps","sync_interval"};
   var lines=File.ReadAllLines(Files[3]);bool untested=false;
   for(int k=2;k<lines.Length;k++){
    if(lines[k].StartsWith("["))untested=lines[k].StartsWith("[untested]");
    var m=Regex.Match(lines[k],@"^([a-z][a-z0-9_]+)\s*=\s*([^;#]*)");
    if(!m.Success||shared.Contains(m.Groups[1].Value))continue;
    var v=Regex.Match(lines[k-1],@"^;\s*Values:\s*(default(?:,\s*[a-zA-Z0-9% /+-]+(?:\.[0-9]+)?)+)\.");
    if(!v.Success)continue;
    string[] items=v.Groups[1].Value.Split(',').Select(a=>a.Trim()).ToArray();
    if(items.Length==2&&items[1]=="0 to 4")items=new[]{"default","0","1","2","3","4"};
    if(items.Any(a=>a.Length>30||a.Contains(" to ")))continue;
    var parts=Regex.Replace(lines[k-2],@"^;\s*","").Split(new[]{". "},2,StringSplitOptions.None);
    result.Add(new Item{Experimental=untested,Key=m.Groups[1].Value,Title=parts[0].TrimEnd('.'),Hint=parts.Length>1?parts[1]:"Use the game's default if unsure.",Values=items,Current=m.Groups[2].Value.Trim()});
   }
   return result;
  }
  static string Optional(string source,string key,string fallback){
   return Regex.IsMatch(source,@"(?im)^[ \t]*"+Regex.Escape(key)+@"\s*=")?Value(source,key):fallback;
  }
  static Dictionary<string,object> Block(Dictionary<string,object> j,string k){
   if(!j.ContainsKey(k))j[k]=new Dictionary<string,object>();return (Dictionary<string,object>)j[k];
  }
  static void ImportAmerica(Options o){
   if(!File.Exists(America))throw new IOException("Save the profile once to create Project Americas settings.");
   var j=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(America));
   if(j.ContainsKey("AutoUpdate"))o.AutoUpdate=(bool)j["AutoUpdate"];
   if(j.ContainsKey("Language"))o.Lang=(string)j["Language"];
   if(j.ContainsKey("SelectedRunnerId")){string id=j["SelectedRunnerId"] as string;o.Runner=RunnerChoices().Any(c=>c.Key==id)?id:"";}
   if(j.ContainsKey("OneClickRunnerId")&&Convert.ToString(j["OneClickRunnerId"])==Community&&SupportsCommunity()){
    o.Runner=Community;o.SeriesS=j.ContainsKey("OneClickCnfConsole")&&Convert.ToString(j["OneClickCnfConsole"])=="s";
   }
   if(j.ContainsKey("UseRecommended"))o.Recommended=(bool)j["UseRecommended"];
   if(j.ContainsKey("ReviewBeforeBuild"))o.Review=(bool)j["ReviewBeforeBuild"];
   foreach(var id in IDs){
    if(Block(j,"SeriesS").ContainsKey(id)&&(bool)Block(j,"SeriesS")[id])o.ConsoleMode[id]="s";
    if(Block(j,"ConsoleMode").ContainsKey(id))o.ConsoleMode[id]=(string)Block(j,"ConsoleMode")[id];
    if(Block(j,"RunnerGpu").ContainsKey(id))o.RunnerGpu[id]=(string)Block(j,"RunnerGpu")[id];
   }
  }
  static string Americas(string src,Options o){
   var j=json.Deserialize<Dictionary<string,object>>(src);
   if(j==null)throw new InvalidDataException("Unreadable Project Americas settings.");
   string gd=Testing?A+@"\game":Integrations.GameDir,gx=gd+@"\game_scarlett_master.exe";
   if(!j.ContainsKey("GameFolder")||String.IsNullOrWhiteSpace((string)j["GameFolder"]))j["GameFolder"]=gd??"";
   if(!j.ContainsKey("GameExe")||String.IsNullOrWhiteSpace((string)j["GameExe"]))j["GameExe"]=String.IsNullOrEmpty(gd)?"":gx;
   bool selected=o.Runner!=""&&RunnerChoices().Any(x=>x.Key==o.Runner);
   if(o.Runner==Community){
    if(!selected)throw new IOException("Connect LarpCity and Americas 3.4.7 or later before using CNF.");
    CheckPath();
    if(j.ContainsKey("CnfCommunityFolder")&&!String.Equals(Convert.ToString(j["CnfCommunityFolder"]),L,StringComparison.OrdinalIgnoreCase))j.Remove("CnfCommunityTag");
    j["CnfSelected"]="Community";j["CnfCommunityFolder"]=L;
    string build=File.ReadLines(Path.Combine(L,"BUILD.txt")).FirstOrDefault()??"";
    if(build.Contains("Windows NVIDIA"))j["CnfCommunityPlatform"]="Windows-Nvidia";
    else if(build.Contains("Windows AMD"))j["CnfCommunityPlatform"]="Windows-Amd";
    j["OneClickRunnerId"]=Community;j["OneClickCnfConsole"]=o.SeriesS?"s":"x";
   }else if(selected){
    j["SelectedRunnerId"]=o.Runner;
    if(j.ContainsKey("OneClickRunnerId")&&Convert.ToString(j["OneClickRunnerId"])==Community)j["OneClickRunnerId"]=o.Runner;
   }
   j["Language"]=o.Lang;j["UseRecommended"]=o.Recommended;j["ReviewBeforeBuild"]=o.Review;
   foreach(var item in o.ConsoleMode)if(IDs.Contains(item.Key))Block(j,"ConsoleMode")[item.Key]=item.Value;
   foreach(var item in o.RunnerGpu)if(IDs.Contains(item.Key)&&item.Key!="xcl"&&item.Key!="leila")Block(j,"RunnerGpu")[item.Key]=item.Value;
   j["AutoUpdate"]=o.AutoUpdate;
   if(selected&&IDs.Contains(o.Runner)&&o.Runner!="leila")Block(j,"ConsoleMode")[o.Runner]=o.Console();
   if(!j.ContainsKey("RunnerGpu"))Block(j,"RunnerGpu");
   string result=json.Serialize(j);return json.Serialize(json.DeserializeObject(src))==result?src:result;
  }
  public static string[] Paths{get{return Files.Concat(new[]{America,Conf}).ToArray();}}
  public static string[] Desc={"VODKA launcher","VODKA picture","LarpCity options","LarpCity picture","Project Americas","GTA K Mode"};
  public static string Fingerprint(){
   return String.Join("|",Paths.Select(p=>File.Exists(p)?File.GetLastWriteTimeUtc(p).Ticks.ToString():"0"));
  }
  public class Change{
   public int Id;public byte[] Before,After;
   public string PathName{get{return Paths[Id];}}
  }
  static byte[] Read(string p){return File.Exists(p)?File.ReadAllBytes(p):null;}
  static bool Eq(byte[] a,byte[] b){return a==b||(a!=null&&b!=null&&a.SequenceEqual(b));}
  public static bool Ready(int id){
   if(!File.Exists(Targets[id]))return false;
   if(id==1)return true;
   return File.Exists(Files[id])&&File.Exists(Files[id+1]);
  }
  public static List<Change> Plan(Options o,int target){
   o.Check();var list=new List<Change>();
   for(int i=0;i<6;i++){
    if(i<5&&target!=-1&&target!=(i<2?0:i<4?2:1)&&!(target==1&&o.Runner==Community&&(i==2||i==3)))continue;
    if(!Testing&&i<5){
     int n=i<2?0:i<4?2:1;
     if(!Ready(n)){
      if(target==-1)continue;
      throw new IOException("Set up this launcher in Updates, then open its own settings once.");
     }
    }
    if(i==1&&!Testing&&o.Current.Neural)VodkaFrames.CheckModel(o.Current.NeuralPair);
    string path=Paths[i];var before=Read(path);byte[] after;
    if(i==5){
     string normalized=Format(o);
     if(before!=null&&Canonical(new UTF8Encoding(false,true).GetString(before).TrimStart('\uFEFF'))==normalized)continue;
     after=Bytes(normalized,false);
    }
    else{
     if(i<4&&before==null)throw new IOException(Desc[i]+" settings are missing. Turn off ‘Sync all launchers’ to use a different launcher.");
     bool bom=before!=null&&before.Take(3).SequenceEqual(new byte[]{239,187,191});
     var text=before==null?"{}":new UTF8Encoding(false,true).GetString(before).TrimStart('\uFEFF');
     var updated=i==4?Americas(text,o):Update(text,i,o);
     after=Bytes(updated,bom);
    }
    if(!Eq(before,after))list.Add(new Change{Id=i,Before=before,After=after});
   }
   return list;
  }
  public static void Commit(List<Change> list){CommitCore(list,false);}
  internal static void CommitPicture(Change picture){
   if(picture.Id!=1)throw new InvalidOperationException("Expected a VODKA picture change.");
   bool waiting=Armed()&&File.Exists(Root+"restore.json")&&
    File.ReadAllText(Path.Combine(Root,@"KMode\desk-active.txt")).Trim()=="waiting"&&
    !Running(Path.Combine(V,"vodka.exe"))&&!Running(Path.Combine(L,@"bin\larp.exe"))&&
    !Running(Path.Combine(Integrations.GameDir,"game_scarlett_master.exe"));
   CommitCore(new List<Change>{picture},waiting);
  }
  static void CommitCore(List<Change> list,bool waiting){
   if(list.Count==0)return;
   if(!Testing){
    if(!waiting&&InGame()&&list.Any(x=>x.Id!=5))throw new IOException("Finish the current session before changing game settings.");
    if(list.Any(x=>x.Id<2)&&Running(Targets[0]))throw new IOException("Close VODKA before syncing. Use Save only if you just want to keep your edits.");
    if(list.Any(x=>x.Id==4)&&Running(Targets[1]))throw new IOException("Close Project Americas before changing its settings.");
    if(list.Any(x=>x.Id==2||x.Id==3))CheckPath();
   }
   string folder=Path.Combine(Back,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,5));
   Directory.CreateDirectory(folder);int written=0;
   foreach(var c in list){
    if(c.Before!=null)File.WriteAllBytes(Path.Combine(folder,c.Id+".old"),c.Before);
    else File.WriteAllText(Path.Combine(folder,c.Id+".new"),"Created by GTA K Mode");
    File.WriteAllBytes(Path.Combine(folder,c.Id+".saved"),c.After);
   }
   try{
    foreach(var c in list){
     if(!Eq(Read(c.PathName),c.Before))throw new IOException("Settings changed during sync. Reload the profile and try again.");
     Directory.CreateDirectory(Path.GetDirectoryName(c.PathName));Put(c.PathName,c.After);written++;
     if(!Eq(Read(c.PathName),c.After))throw new IOException("Write check failed for "+Desc[c.Id]);
    }
    File.WriteAllText(Path.Combine(folder,"done.txt"),String.Join(", ",list.Select(c=>Desc[c.Id])));
   }catch{
    foreach(var c in list.Take(written).Reverse())if(Eq(Read(c.PathName),c.After)){
     if(c.Before!=null)Put(c.PathName,c.Before);else File.Delete(c.PathName);
    }
    throw;
   }
  }
  public static string[] History(){
    if(!Directory.Exists(Back))return new string[0];
    return Directory.GetDirectories(Back).Where(p=>File.Exists(Path.Combine(p,"done.txt"))).OrderByDescending(p=>p).ToArray();
  }
  public static bool HasNewerEdits(List<Change> list){
   var history=History();
   foreach(var c in list){
    string file=history.Select(h=>Path.Combine(h,c.Id+".saved")).FirstOrDefault(f=>File.Exists(f));
    if(file!=null&&!Eq(Read(file),c.Before))return true;
   }
   return false;
  }
  public static void Undo(){
   var folder=History().FirstOrDefault();if(folder==null)throw new IOException("There is no earlier save.");
   var list=new List<Change>();
   for(int i=0;i<6;i++){
    var saved=Read(Path.Combine(folder,i+".saved"));if(saved==null)continue;
    var prior=Read(Path.Combine(folder,i+".old"));
    if(!Eq(saved,Read(Paths[i])))throw new IOException(Desc[i]+" changed outside GTA K Mode. Use Read settings to avoid overwriting newer edits.");
    if(prior==null&&i==4)prior=Bytes("{}",false);
    if(prior!=null)list.Add(new Change{Id=i,Before=saved,After=prior});
   }
   Commit(list);
  }
  public static void CheckPath(){
   if(!File.Exists(L+@"\bin\larp.exe")||!File.Exists(Path.Combine(Integrations.GameDir??"","game_scarlett_master.exe")))throw new IOException("Check the LarpCity installation.");
   var path=File.ReadAllLines(L+@"\game-dir.txt")[0].Trim().TrimEnd('\\');
   if(!String.Equals(path,(Integrations.GameDir??"").TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))throw new IOException("LarpCity is set to another game directory.");
  }
  public static Process Helper(string args){
   return Process.Start(new ProcessStartInfo(Root+"KMonitor.exe",args){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Root});
  }
  public static bool Watching(){return File.Exists(Root+"KMonitor.exe");}
  public static bool Armed(){
   try{using(var m=System.Threading.Mutex.OpenExisting(@"Local\GTAKMode.NativeSession.v32"))return true;}catch{return false;}
  }
  public static void Launch(Options o){int i=o.Launcher;
   if(Integrations.Read(i).RequiresUpdate)throw new IOException("Please update the selected launcher before playing.");
   if(!Watching())throw new IOException("Reinstall the missing KMonitor.exe from the release ZIP.");
   if(InGame()||Armed())throw new IOException("A game session is already active.");
   if(i==1&&Running(Targets[i]))throw new IOException("This launcher is already open. Close it before using the launch button.");
   if(!File.Exists(Targets[i]))throw new FileNotFoundException("Launcher file is missing.");
   if(i==2){
    if(!File.Exists(L+@"\bin\larp.exe")||!File.Exists(Path.Combine(Integrations.GameDir??"","game_scarlett_master.exe")))throw new IOException("Check the game and LarpCity installation.");
    CheckPath();Helper("--session larp").Dispose();
   }else{
    if(i==0)Official.CheckGame();
    var p=i==0?Official.Request(true):new ProcessStartInfo(Targets[i]){WorkingDirectory=Path.GetDirectoryName(Targets[i]),UseShellExecute=false};
    if(i==0){
     p.EnvironmentVariables.Remove("LARP_NR_DIRECT_LEGACY");
     if(o.Current.Neural){
      p.EnvironmentVariables.Remove("LARP_MFG_UNLOCKER");
      p.EnvironmentVariables.Remove("LARP_DLSS_INT8_FG");
     }
     if(o.Banner)p.EnvironmentVariables["LARP_PIPELINE_BANNER"]="startup";
    }
    if(i==1&&o.Runner==Community){
     if(!SupportsCommunity())throw new IOException("Check the Americas and LarpCity installation folders.");
     CheckPath();p.Arguments="--play cnf-community --console "+(o.SeriesS?"s":"x")+" --exit-on-close";
    }
    if(i==1&&o.Quiet)p.EnvironmentVariables["LARP_PERF_OVERLAY"]="0";
    using(var process=Process.Start(p)){if(process==null)throw new IOException("Windows could not start the launcher.");Helper("--session "+(i==1?"americas-":"")+process.Id).Dispose();}
   }
  }

  static void Assert(bool t,string message){if(!t)throw new InvalidOperationException("Test failed: "+message);}
  public static void Test(){
   Assert(Canonical("{\"b\":{\"y\":1,\"x\":0},\"a\":true}")==Canonical("{\"a\":true,\"b\":{\"x\":0,\"y\":1}}"),"JSON property order");
   bool available=Ready(0)&&Ready(2);var originals=Files;
   Testing=true;var original=available?originals.Select(f=>File.ReadAllBytes(f)).ToArray():null;
   var tmp=Path.Combine(Root,"KMode","QA","Run-"+DateTime.Now.ToString("HHmmssfff"));Directory.CreateDirectory(tmp);
   V=tmp+@"\V";L=tmp+@"\L";Back=tmp+@"\backups";Conf=tmp+@"\test.json";America=tmp+@"\Americas\config.json";
   if(!available){var profile=new Options();Commit(Plan(profile,3));Assert(Load().Launcher==0,"portable preferences");File.WriteAllText(Path.Combine(tmp,"OK.txt"),"Portable profile round trip passed. Missing launcher integrations skipped.");return;}
   for(int i=0;i<4;i++){Directory.CreateDirectory(Path.GetDirectoryName(Files[i]));File.WriteAllBytes(Files[i],original[i]);}
   var o=new Options();
   for(int i=0;i<2;i++){
    o.Screen=i;Commit(Plan(o,-1));var saved=Load();
    Assert(ReadProfile(saved,0)==i&&ReadProfile(saved,2)==i,"import");
    Assert(saved.Screen==i&&saved.Current.Distance==o.Current.Distance,"display");
    Assert(Plan(o,-1).Count==0,"idempotent sync");
   }
   var extras=DetailList();Assert(extras.Count>90&&extras.Any(x=>x.Experimental),"documented options");
   foreach(var entry in extras)o.Current.Detail[entry.Key]=entry.Values.Last();
   foreach(var entry in VodkaList(File.ReadAllText(Files[1])))o.Current.VDetail[entry.Key]=entry.Values.Last();
   Commit(Plan(o,-1));
   var round=Clone(o);ReadProfile(round,2);ReadProfile(round,0);
   Assert(o.Current.Detail.All(e=>round.Current.Detail[e.Key]==e.Value)&&o.Current.VDetail.All(e=>round.Current.VDetail[e.Key]==e.Value),"every extra setting");
   Assert(Plan(o,-1).Count==0,"all picture settings idempotent");
   Assert(Value(File.ReadAllText(Files[1]),"upscaler_mode")=="quality"&&Value(File.ReadAllText(Files[1]),"ray_reconstruction")=="on"&&
    Value(File.ReadAllText(Files[3]),"upscaler_mode")=="native","VODKA quality and independent LarpCity rendering");
   foreach(int f in new[]{3,4}){
    var trial=Clone(o);trial.Current.VodkaFactor=f;Commit(Plan(trial,0));ReadProfile(trial,0);
    Assert(trial.Current.Factor(0)==f&&trial.Current.Factor(2)==2,"Import "+f+"x and keep LarpCity separate");
    trial.Current.Neural=true;Commit(Plan(trial,0));ReadProfile(trial,0);
    Assert(trial.Current.Neural&&trial.Current.Factor(0)==0&&trial.Current.PreferredFactor==f&&
     Value(File.ReadAllText(Files[1]),"neural_rendering_passes")=="1x","Neural switch and remembered multiplier");
    trial.Current.NeuralPair=true;Commit(Plan(trial,0));ReadProfile(trial,0);
    Assert(trial.Current.Neural&&trial.Current.Factor(0)==2&&trial.Current.PreferredFactor==f&&
     Value(File.ReadAllText(Files[1]),"frame_generation")=="2x","Native paired frame rate");
   }
   Commit(Plan(o,0));
   var all=Files.Select(f=>File.ReadAllText(f)).ToArray();
   o.Current.Generation=false;o.Current.Cap=40;o.Current.Traffic=65;o.Current.Sharp="0.2";o.Current.Blur=true;o.Current.Vertical=true;
   o.Runner="revictory";o.ConsoleMode["revictory"]="s";o.RunnerGpu["revictory"]="nvidia";o.Lang="fr";
   Commit(Plan(o,1));ReadProfile(o,1);
   Assert(all.SequenceEqual(Files.Select(f=>File.ReadAllText(f)))&&o.Lang=="fr"&&o.GPU()=="nvidia"&&o.Console()=="s","Americas");
   Commit(Plan(o,0));Assert(Value(File.ReadAllText(Files[1]),"perf_alerts")=="off","quiet advisor");Assert(File.ReadAllText(Files[1]).Contains("frame_generation = off")&&File.ReadAllText(Files[3])==all[3],"VODKA");
   Commit(Plan(o,2));Assert(File.ReadAllText(Files[2]).Contains("frame_rate = 40")&&File.ReadAllText(Files[3]).Contains("upscaler_sharpening = 0.2"),"LarpCity");
   Undo();Assert(File.ReadAllText(Files[3])==all[3],"rollback");
   var ch=Plan(o,2);string options=File.ReadAllText(Files[2]);File.AppendAllText(Files[3],"\n; external");
   bool conflict=false;try{Commit(ch);}catch(IOException){conflict=true;}
   Assert(conflict&&File.ReadAllText(Files[2])==options,"concurrent changes");
   Assert(HasNewerEdits(Plan(o,2)),"detect launcher edits");
   File.WriteAllText(Path.Combine(tmp,"OK.txt"),"Profiles, import, three launchers, round trip, backup and rollback passed.");
  }
 }
}

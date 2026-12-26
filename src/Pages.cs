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
 public partial class Hub {

  void Number(string title,string hint,int x,int y,int value,int[] values,Action<int> set,string suffix="%"){
   Cycle(title,hint,x,y,382,values.Select(v=>v==0&&suffix!="%"?(suffix==" sec"?"Now":"Auto"):v+suffix).ToArray(),Array.IndexOf(values,value),i=>set(values[i]));
  }
  void Values(string title,string hint,int x,int y,string value,string[] values,Action<string> set){
   Cycle(title,hint,x,y,382,values.Select(v=>v=="default"?"Default":v).ToArray(),Array.IndexOf(values,value),i=>set(values[i]));
  }
  void Tip(int y,int h,string head,string text,string color=null){
   Box(230,y,798,h,panel,3,edge);Glyph(14,248,y+17,2,color??mint);
   Label(head,285,y+11,16,color??mint,true);Wrap(text,285,y+37,722);
  }
  void Reset(){
   Profile p=Profile.New(opt.Screen==1);Machine.Preset(p,0,opt.Screen==1);
   foreach(string key in opt.Current.Detail.Keys)p.Detail[key]="default";
   foreach(string key in opt.Current.VDetail.Keys)p.VDetail[key]="default";
   if(opt.Screen==0)opt.Laptop=p;else opt.Monitor=p;
   Changed();Note("Recommended picture ready to save");
  }
  string Recommendation(){
   var q=Profile.New(opt.Screen==1);Machine.Preset(q,0,opt.Screen==1);
   return q.Distance+"% distance with "+q.Crowd+"% crowds and traffic.";
  }
  void FineTune(){
   var p=opt.Current;
   Cap("SMOOTHNESS",230,234);Cap("DETAIL",646,234);
   Number("Real frame limit","Frames the game draws",230,263,p.Cap,new[]{30,40,60},v=>p.Cap=v," FPS");
   if(opt.Launcher==0&&Machine.Gen)
    Cycle("Frame generation",p.Neural?"3× or 4× turns DLSS 5 off":"DLSS multiplier",230,330,382,
     new[]{"Off","2×","3×","4×"},Array.IndexOf(VodkaFrames.Choices,p.Factor(0)),i=>{
      int factor=VodkaFrames.Choices[i];
      if(p.Neural&&(factor==0||factor==2&&VodkaFrames.PairIssue()=="")){
       p.NeuralPair=factor==2;if(p.NeuralPair)p.Reflex=true;
      }else{p.Neural=p.NeuralPair=false;p.VodkaFactor=factor;}
     });
   else Toggle("Frame generation",Machine.Gen?"Add a frame between real frames":"Requires a compatible RTX GPU",230,330,382,p.Generation,v=>p.Generation=v,Machine.Gen);
   Toggle("NVIDIA Reflex","Reduce input delay",230,397,382,p.Reflex,v=>p.Reflex=v,Machine.Dlss&&!(opt.Launcher==0&&p.Neural&&p.NeuralPair));
   Toggle("Motion blur","Soften movement while driving",230,464,382,p.Blur,v=>p.Blur=v);
   Toggle("Full textures","Keep fine detail on surfaces",646,263,382,p.Full,v=>p.Full=v);
   Values("Sharpness","Bring out edges",646,330,p.Sharp,new[]{"default","off","0.1","0.2","0.3","0.4","0.5","0.6","0.7","0.8","0.9","1"},v=>p.Sharp=v);
   Toggle("HDR","Only for an HDR screen with HDR on",646,397,382,p.HDR,v=>p.HDR=v);
   Btn("Distance, crowds & traffic   →",646,467,382,41,()=>{opt.Launcher=0;dirty=true;Go(2);},dim,fg);
   if(opt.Launcher==0&&Machine.Gen){
    bool installed=VodkaFrames.HasNeuralModel();
    Toggle("DLSS 5 Neural Rendering",installed?(p.Neural&&p.NeuralPair?"Single pass with native 2× FG":"Single pass · Experimental"):"Check the model in VODKA > Runtimes",230,541,382,
     p.Neural,v=>{p.Neural=v;p.NeuralPair=v&&VodkaFrames.PairIssue()=="";if(p.NeuralPair)p.Reflex=true;},installed||p.Neural);
    Wrap(p.Neural?"Use Off or native 2× with DLSS 5. Turning DLSS 5 off restores the previous multiplier.":"Open GTA 6 Game Mode → DLSS 5 to tune the look. 3× and 4× work separately from Neural Rendering.",646,545,377,14);
   }else Tip(541,100,small[opt.Screen]+"   /   "+opt.Size.Replace("x"," × ")+"   /   "+Machine.Picture(opt),
    Recommendation()+(Machine.Gen?" Aim for 30 real FPS with 2× generation.":" Keep generation off for this GPU.")+" Lower distance if busy streets slow down.");
  }
  void Launchers(){
   Start("LAUNCHERS","Pick a launcher to edit its settings and make it your Play button.");
   Tabs(230,163,803,names,opt.Launcher,Pick);int i=opt.Launcher;
   if(!Sync.Ready(i)){Tip(254,115,"One step left","Set the launcher folder in Updates. Start the native app once so it can create its settings. You can keep using the other launchers.");Btn("Set up launcher",230,410,208,46,()=>{updateTab=i;Go(8);},dim,accent);return;}
   if(i==0)Vodka();else if(i==1)Americas();else Larp();
   Rule(230,588,798);
   Btn("Read settings",230,605,152,38,ReadNative,dim,fg).ToolTip="Bring saved settings from this launcher into the editor.";
   Btn("Open folder",393,605,132,38,()=>ShowFolder(new[]{Sync.V,Sync.A,Sync.L}[i]));
   Btn("Sync this launcher",536,605,165,38,()=>Save(i,false),dim,mint);
   Label(small[opt.Screen]+"   /   "+(i==1?"Runner controls picture":opt.Size.Replace("x"," × ")),722,614,14,muted,true,306).TextAlignment=TextAlignment.Right;
  }
  void Vodka(){
   var p=opt.Current;
   Tabs(230,218,803,new[]{"City & display","Startup & style","Controller & fixes","Extra picture"},sub,i=>{sub=i;Draw();});
   if(sub==0){
    int[] density=Sync.DensitySteps;
    Number("Draw distance","How far you can see",230,277,p.Distance,Sync.DistanceSteps,v=>p.Distance=v);
    Number("Crowds","People on the street",230,350,p.Crowd,density,v=>p.Crowd=v);
    Number("Traffic","Cars on the road",230,423,p.Traffic,density,v=>p.Traffic=v);
    Number("Rendering workers","CPU threads for drawing",646,277,p.Workers,new[]{0,4,6,8},v=>p.Workers=v,"");
    Toggle("Vertical sync","Reduce tearing at the cost of delay",646,350,382,p.Vertical,v=>p.Vertical=v);
    Toggle("Play in a window","Off keeps a borderless picture",646,423,382,p.Windowed,v=>p.Windowed=v);
    Tip(495,77,"Recommended for "+small[opt.Screen].ToLower(),Recommendation()+" Use borderless mode.");
   }else if(sub==1){
    Values("Launcher theme","VODKA’s own colors",230,269,opt.Skin,Sync.Skins,v=>opt.Skin=v);
    Values("Shader preparation","Full takes longer at startup",230,330,opt.Prepare,Sync.Presets,v=>opt.Prepare=v);
    Toggle("Skip intro","Get to the menu sooner",230,391,382,opt.Intro,v=>opt.Intro=v);
    Toggle("Minimize on play","Hide VODKA during play",230,452,382,opt.Minimize,v=>opt.Minimize=v);
    Toggle("Remember window","Keep the last size and position",646,269,382,opt.Remember,v=>opt.Remember=v);
    Toggle("Performance overlay","Unlock in Graphics → Quiet gameplay",646,330,382,!opt.Quiet&&opt.Overlay,v=>opt.Overlay=v,!opt.Quiet);
    Toggle("Startup progress","Show pipeline work while loading",646,391,382,opt.Banner,v=>opt.Banner=v);
    Toggle("Parallel graphics work","Let the GPU handle tasks together",646,452,382,opt.Async,v=>opt.Async=v);
    Toggle("Lighter startup","Load priority pipelines first on low RAM",230,524,382,opt.LazyStart,v=>opt.LazyStart=v);
    Wrap("Balanced prepares previously used graphics. Lighter startup can shift some work to the first visit.",646,527,372,13);
   }else{
    if(sub==3){Extras(true);return;}
    Toggle("Adaptive triggers","For supported DualSense controllers",230,286,382,opt.Triggers,v=>opt.Triggers=v);
    Toggle("Controller feedback","DualSense vibration effects",230,365,382,opt.Haptics,v=>opt.Haptics=v);
    Toggle("Weather fix","Try if the weather renders incorrectly",646,286,382,opt.Weather,v=>opt.Weather=v);
    Toggle("Rain fix","Try if rain appears broken",646,365,382,opt.Rain,v=>opt.Rain=v);
    Tip(457,105,"Using an Xbox controller?","Leave the controller switches as they are. They only affect DualSense. K Mode keeps USB, Bluetooth, audio and controller drivers available.");
   }
  }
  void Americas(){
   var choices=Sync.RunnerChoices();
   int selected=Math.Max(0,choices.FindIndex(c=>c.Key==opt.Runner));
   string id=choices[selected].Key;
   bool legacy=Sync.IDs.Contains(id);
   Cycle("Runner","Installed list",230,229,382,choices.Select(c=>c.Value).ToArray(),selected,i=>opt.Runner=choices[i].Key,true);
   Cycle("Language","Launcher text",646,229,382,new[]{"English","Spanish","French","Russian","Turkish"},Array.IndexOf(Sync.Langs,opt.Lang),i=>opt.Lang=Sync.Langs[i],true);
   if(id==Sync.Community){
    Toggle("Use Series S","Off starts Series X with Community",230,309,382,opt.SeriesS,b=>opt.SeriesS=b);
   }else if(legacy&&id!="leila"){
    Cycle("Console","Runner preset",230,309,382,new[]{"Off","Series X","Series S"},Array.IndexOf(new[]{"off","x","s"},opt.Console()),i=>opt.ConsoleMode[id]=new[]{"off","x","s"}[i]);
   }else Wrap("Choose the console inside Americas.",230,325,365);
   Toggle("Review before building","Show a summary in Americas",646,309,382,opt.Review,v=>opt.Review=v,id!="leila");
   if(legacy&&id!="leila"&&id!="xcl"){
    Cycle("Graphics card","For this runner",230,388,382,new[]{"Off","NVIDIA","AMD"},Array.IndexOf(new[]{"off","nvidia","amd"},opt.GPU()),i=>opt.RunnerGpu[id]=new[]{"off","nvidia","amd"}[i]);
   }else Wrap("Americas handles graphics card selection.",230,406,375);
   Toggle("Recommended options","Let the runner choose its defaults",646,388,382,opt.Recommended,v=>opt.Recommended=v,id!="leila");
   Toggle("Auto update","Let Americas update itself when opened",230,474,382,opt.AutoUpdate,v=>opt.AutoUpdate=v);
   Label("First play in Project Americas",647,469,15,gold,true);
   Wrap(id==Sync.Community?"Quick Play uses your LarpCity folder and the same display preset. The publisher runs its own launch script.":"Finish setup for your chosen runner in Americas. Check the resolution in that runner.",647,495,372);
  }
  void Larp(){
   var p=opt.Current;
   Tabs(230,218,803,new[]{"Display & startup","Extra picture settings"},sub,i=>{sub=i;Draw();});
   if(sub==0){
    Values("Radar size","Scale the map",230,278,p.Hud,new[]{"default","50%","75%","100%","125%","150%"},v=>p.Hud=v);
    Cycle("Radar position","For wide screens",230,351,382,new[]{"Default","Center","Edges"},Array.IndexOf(new[]{"default","centered","screen edges"},p.Placement),i=>p.Placement=new[]{"default","centered","screen edges"}[i]);
    Values("Brightness curve","15 is the standard value",230,424,p.Gamma,new[]{"default"}.Concat(Enumerable.Range(0,31).Select(i=>i.ToString())).ToArray(),v=>p.Gamma=v);
    Toggle("Show intro","Play the opening sequence",646,278,382,opt.LCIntro,v=>opt.LCIntro=v);
    Toggle("Series S preset","Off uses the Series X preset",646,351,382,opt.SeriesS,v=>opt.SeriesS=v);
    Values("Texture budget","Memory limit in MB",646,424,p.Budget,new[]{"default","3000","3500","4000","5000","6000"},v=>p.Budget=v);
    Tip(495,77,"Play directly","LarpCity starts the game immediately. Keep the default texture budget on this GPU.");
   }else{
    Extras(false);
   }
  }
  string search="";
  void Extras(bool vodka){
    var p=opt.Current;
    var settings=vodka?p.VDetail:p.Detail;var other=vodka?(opt.Screen==0?opt.Monitor:opt.Laptop).VDetail:(opt.Screen==0?opt.Monitor:opt.Laptop).Detail;
    var data=vodka?Sync.VodkaList(File.ReadAllText(Sync.Files[1])):Sync.DetailList();
    var list=data.Where(d=>d.Title.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0||d.Key.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0).ToList();
    int total=Math.Max(1,(list.Count+3)/4);detailPage=Math.Min(total-1,detailPage);
    int n=0;foreach(var d in list.Skip(detailPage*4).Take(4)){
     int y=263+n++*61;string val=settings.ContainsKey(d.Key)?settings[d.Key]:d.Current;
     Cycle(d.Title+(d.Experimental?"   ·   Untested":""),"",230,y,798,d.Values,Array.IndexOf(d.Values,val),i=>{if(!other.ContainsKey(d.Key))other[d.Key]=d.Current;settings[d.Key]=d.Values[i];},true);
     var desc=Label(d.Hint,231,y+28,13,muted,false,540);desc.TextTrimming=TextTrimming.CharacterEllipsis;desc.ToolTip=WrapTip(d.Hint);
    }
    if(list.Count==0)Wrap("No matches. Try a shorter name.",230,280,520);
    Btn("‹  Back",230,525,95,39,()=>{detailPage=(detailPage+total-1)%total;Draw();});
    Label((detailPage+1)+" / "+total,337,534,14,muted,true,76).TextAlignment=TextAlignment.Center;
    Btn("Next  ›",425,525,95,39,()=>{detailPage=(detailPage+1)%total;Draw();});
    Btn("Default extras",858,525,170,39,()=>{if(Ask("Reset all extra picture choices for this screen and launcher?")){foreach(var d in data){if(!other.ContainsKey(d.Key))other[d.Key]=d.Current;settings[d.Key]="default";}Changed();}});
    Label("Find",539,535,14,muted,true);
    var find=At(new TextBox{Background=B(dim),Foreground=B(fg),CaretBrush=B(accent),BorderBrush=B(edge),VerticalContentAlignment=VerticalAlignment.Center,FontSize=15,Padding=new Thickness(7,0,4,0),MaxLength=45,Text=search,ToolTip="Type a setting name. Untested settings may have no effect."},581,525,162,39);
    AutomationProperties.SetName(find,"Search picture settings");
    Label(list.Count+" found",754,535,14,muted);
    find.TextChanged+=(s,e)=>{
     int idx=find.CaretIndex;search=find.Text;detailPage=0;Draw();
     var box=ui.Children.OfType<TextBox>().FirstOrDefault();if(box!=null){box.Focus();box.CaretIndex=idx;}
    };
  }
  TextBlock WrapTip(string t){return new TextBlock{Text=t,TextWrapping=TextWrapping.Wrap,MaxWidth=360};}

  void BackgroundPage(){
   Start("BACKGROUND","Choose what closes when the game starts. K Mode reopens the apps it closed after you exit.");
   Tabs(230,163,803,new[]{"Normal   /   Keep everything open","K Mode   /   Use my choices"},opt.Focus?1:0,i=>{opt.Focus=i==1;Changed();});
   Toggle("Disconnect Wi-Fi","Reconnect to the same network after play",230,214,382,opt.Offline,b=>opt.Offline=b,opt.Focus);
   Number("Wait before closing","After the game starts",646,214,opt.Delay,new[]{0,5,10,20},v=>opt.Delay=v," sec");
   Rule(230,278,798);
   Cap(opt.Focus?"ASK THESE APPS TO CLOSE":"SAVED FOR K MODE",230,300,accent);
   Btn("Select all",834,288,99,32,()=>{foreach(var a in appKeys)opt.Selected[a]=true;Changed();});
   Btn("Clear",941,288,87,32,()=>{foreach(var a in appKeys)opt.Selected[a]=false;Changed();});
   for(int j=0;j<10;j++){
    int i=j,x=i<5?230:646,y=330+48*(i%5);bool running=false;
    foreach(var p in Process.GetProcessesByName(procs[i]))using(p){try{if(p.MainWindowHandle!=IntPtr.Zero)running=true;}catch{}}
    string a=appKeys[i];bool selected=opt.Selected[a];
    Button b=Btn("",x,y,382,42,()=>{opt.Selected[a]=!opt.Selected[a];Changed();},selected?dim:panel,fg,14,selected?"#474967":panel);
    AutomationProperties.SetName(b,a+(selected?" selected":" unchecked"));
    var c=new Canvas{Width=380,Height=40};b.Content=c;
    Box(13,10,20,20,selected?mint:rail,1,selected?mint:edge,c);if(selected)Glyph(16,18,15,1,ink,c);
    Label(a,45,9,15,fg,true,-1,c);if(running)Label("Open now",295,10,13,muted,false,-1,c);
   }
   Wrap(opt.Focus?"Save work first. Apps can ask to save or stay in the tray. Your speakers, controller, Bluetooth and Windows services stay available.":"Normal leaves your network and apps alone. These choices apply next time you select K Mode.",230,588,795,14,muted);
  }
  string[] Reports(){
   string folder=assets+"Sessions";
   string[] f=Directory.Exists(folder)?Directory.GetFiles(folder,"*.txt").OrderByDescending(s=>s).ToArray():new string[0];
   return f.Length>0?f:File.Exists(Sync.Root+"Latest gameplay.txt")?new[]{Sync.Root+"Latest gameplay.txt"}:f;
  }
  string Find(string report,string pattern,string fallback="—"){
   var m=Regex.Match(report,pattern,RegexOptions.Multiline);return m.Success?m.Groups[1].Value:fallback;
  }
  void Sessions(){
   Start("SESSIONS","Compare real frames measured during gameplay. Hardware warnings stay in the post-game report.");
   var files=Reports();
   Btn("Refresh",916,82,112,36,()=>{session=0;Draw();});
   if(files.Length==0){Tip(207,102,"Your first drive","Play a supported session and exit the game. Return here to see the summary.");return;}
   session=Math.Min(session,files.Length-1);
   var lines=File.ReadAllLines(files[session]);if(lines.Length==0)return;
   var text=String.Join("\n",lines);
   string size=Find(text,@"Output (\d+x\d+)","");
   Cap(lines[0].Replace("gameplay starting","  /  ")+(size.Length==0?"":"    /    "+size),230,180,mint);
   Btn("‹ Newer",807,169,105,35,()=>{session--;Draw();}).IsEnabled=session>0;
   Btn("Older ›",923,169,105,35,()=>{session++;Draw();}).IsEnabled=session<files.Length-1;
   string avg=Find(text,@"^([\d.,]+) real FPS");
   if(avg=="—"){Tip(238,119,"No frame sample",String.Join("  ·  ",lines.Skip(1)));return;}
   var values=new[]{avg,Find(text,@"([\d.,]+) seconds"),Find(text,@"was ([\d,]+) MiB")};
   var labels=new[]{"AVERAGE REAL FPS","SECONDS MEASURED","LOWEST FREE RAM / MiB"};
   for(int i=0;i<3;i++){
    int x=230+270*i;Box(x,228,258,107,panel,3,edge);Cap(labels[i],x+17,245);
    Pixel(values[i].Replace(",",""),x+17,283,4,i==0?accent:fg);
   }
   string n=Find(text,@"(\d+) of \d+ averaged","0"),t=Find(text,@"\d+ of (\d+) averaged","0");
   Label("Samples near 30 real FPS",230,361,16,fg,true);
   Label(n+" of "+t+" samples",748,361,15,muted,true,280).TextAlignment=TextAlignment.Right;
   double part=double.Parse(n)/Math.Max(1,double.Parse(t));
   for(int i=0;i<40;i++)Box(230+20*i,400,17,14,i<Math.Round(part*40)?mint:edge);
   Wrap("Five-second averages ran from "+Find(text,@"ranged from (.+?) real FPS")+" FPS.  "+lines.FirstOrDefault(s=>s.StartsWith("DLSS")),230,437,798);
   string slow=Find(text,@"Below 25 real FPS in (\d+)",""),hitch=Find(text,@"100 ms frame in (\d+)","");
   if(slow!=""){
    string userHint="Try the same drive with lighter city settings. Compare runs at the same resolution.";
    Tip(485,101,slow+" samples below 25 FPS"+(hitch!=""?"   /   "+hitch+" with a 100 ms hitch":""),userHint+" 2× generation needs a steady 30 real FPS to aim for 60.");
   }else Tip(485,101,"Why 30 matters","2× generation needs a steady 30 real frames per second to aim for 60 on screen. Compare the same area and route to judge a change.");
   Btn("Open full report",230,607,185,38,()=>Process.Start(new ProcessStartInfo(files[session]){UseShellExecute=true}));
   Label((session+1)+" of "+files.Length+" saved sessions",433,616,14,muted);
   string csv=Path.ChangeExtension(files[session],".csv");
   if(File.Exists(csv))Btn("Sample data",602,607,120,38,()=>Process.Start(new ProcessStartInfo(csv){UseShellExecute=true}));
   Btn("Compare",733,607,128,38,CompareRuns,dim,fg).IsEnabled=files.Length>1;
   Btn("Try lighter city",871,607,157,38,TryLighter,dim,mint);
  }
  void CompareRuns(){
   string[] files=Reports();var data=new List<string>();int shown=0;
   foreach(var f in files.Skip(session)){
    string text=File.ReadAllText(f);
    var rate=Find(text,@"^([\d.,]+) real FPS","");if(rate.Length==0)continue;
    data.Add(Path.GetFileNameWithoutExtension(f)+"    /    "+Find(text,@"Output (\d+x\d+)","Size unrecorded")+"\n"+rate+" real FPS    /    "+Find(text,@"(\d+ of \d+) averaged")+" samples near 30 FPS\n"+Find(text,@"At launch (.+)","Settings unrecorded")+"\n");
    if(++shown==3)break;
   }
   if(shown<2){Warn("Open a newer session with at least one earlier measured run.");return;}
   Warn("This session and the previous measured runs\n\n"+String.Join("\n",data)+"\nUse the same route and resolution for a fair test.");
  }
  void Tools(){
   Start("OPTIONS","Decide when to sync, check your setup and recover a previous save.");
   Toggle("Sync all launchers","Send shared choices to all three on Play",230,170,382,opt.AllSync,v=>opt.AllSync=v);
   Toggle("Confirm changes","Review affected files before saving",646,170,382,opt.Confirm,v=>opt.Confirm=v);
   Toggle("Open full screen","Press F11 to switch while using the app",230,238,382,opt.FullScreen,v=>opt.FullScreen=v);
   Toggle("Moonlight theme","Use the night skyline and mint buttons",646,238,382,opt.Night,v=>opt.Night=v);
   Toggle("Animation","Moving skyline, lights and traffic",230,303,382,opt.Motion,b=>opt.Motion=b);
   Toggle("Splash screen","Short opening animation",646,303,382,opt.Splash,b=>opt.Splash=b);
   Toggle("Controller navigation","Use the D-pad to move between buttons",230,367,382,opt.Gamepad,b=>opt.Gamepad=b);
   Toggle("Stay available in game","Minimize the app for live stats",646,367,382,opt.KeepLive,b=>opt.KeepLive=b);
   Rule(230,440,798);
   Label("Save & recovery",230,467,17,fg,true);
   Btn("Preview sync",230,505,183,43,Preview,dim,mint);
   Btn("Save only",426,505,183,43,()=>Save(3,false));
   Btn("Undo last save",622,505,192,43,Undo);
   Btn("View backups",827,505,201,43,()=>{Directory.CreateDirectory(Sync.Back);ShowFolder(Sync.Back);});
   Wrap("Save only keeps changes in GTA K Mode. Sync writes them to launcher files. Undo restores the previous saved version if the files are still unchanged.",230,567,796);
   Btn("See what’s new  →",230,616,191,33,()=>Process.Start(new ProcessStartInfo(assets+"Features.txt"){UseShellExecute=true}),panel,accent);
   Btn("Recover last good settings",436,616,261,33,Recover,dim,fg);
   var release=typeof(Hub).Assembly.GetName().Version.ToString(3);
   Btn("Credits  /  "+release,820,616,208,33,()=>Warn("GTA K Mode "+release+"\nCreated by Sheikh Mamoon Ijaz (@SheikhMamoonIjaz)\n\nLauncher projects\nVODKA   /   skuza-oss and contributors\nAmericas Launcher   /   isaac-btw and contributors\nLarpCity   /   larpcity and contributors\n\nOriginal GTA K Mode code and artwork are available under the MIT license. See CREDITS.md and LICENSE in the app folder.\n\ngithub.com/SheikhMamoonIjaz/gta-k-mode"),dim,fg);
  }
  void Guide(){
   Start("QUICK GUIDE","F1 opens this guide. Press F11 for full screen and Esc to return to a window.");
   Tabs(230,164,803,new[]{"First drive","Picture tips","Launchers","Shortcuts","Live tools"},guide,i=>{guide=i;Draw();});
   string[][] tips={
    new[]{"Pick a launcher","Play GTA 6 uses VODKA Quick Play. If you see Update first, choose Install now in Updates or use the publisher’s updater.",
    "Choose your screen","Auto detect checks active screens. Prefer the 1440p monitor, follow your main display or choose a profile manually.",
    "Pick Normal or K Mode","Normal keeps your apps and internet. K Mode closes selected windows after the game starts. Save work first.",
    "Use the highlighted launch button","Your settings sync first. After you quit, check Sessions for real FPS. Restore now brings apps and Wi-Fi back early."},
    new[]{"Keep native resolution","Use native rendering to keep fine edges. Leave sharpening at Default to start.",
    "Aim for 30 real frames","Keep 2× generation and Reflex on. Generated frames smooth motion. Your controls still respond at the real frame rate.",
    "Free up the processor","In VODKA, lower distance, crowds and traffic one step at a time. Keep full textures if the picture stays smooth.",
    "Compare one change at a time","Try the same street for a minute after shaders finish. Use Sessions to compare real FPS and free memory."},
    new[]{"Bring changes back","If you changed settings in a launcher, close it and use Read settings on its Launchers page before you sync.",
    "Choose who gets changes","Options can sync all three or just the selected launcher. VODKA and LarpCity share native picture choices.",
    "Project Americas","Select the runner you have set up. Choose NVIDIA where available. Check the picture size in that runner.",
    "Restore your setup","Use Undo last save for settings. Use Restore now for apps and Wi-Fi. Some apps may reopen on their home screen."},
    new[]{"Ctrl + Enter    /    Open or play","Start VODKA or LarpCity gameplay directly, or open Project Americas. Alt + 6 shows launcher updates.",
    "Ctrl + S    /    Save & sync","Save both display profiles and write the selected screen’s settings to the launchers.",
    "Ctrl + R    /    Restore now","Leave K Mode early without closing your game. You can also use Restore Wi-Fi and Apps on the desktop.",
    "Alt + 9    /    Live statistics","Alt + 2 opens Display. Alt + 6 opens Updates. Alt + 8 opens Controller. F11 toggles full screen."},
    new[]{"Check a drive","Open Live while playing. Real FPS counts measured frames. A dash means the selected runner or driver has no data.",
     "Compare results","Queue a benchmark and drive for a minute. Repeat with one change on the same route and at the same resolution.",
     "Clean up memory","Save your K Mode app list first. Memory can ask those windows to close. Review any save prompts and use Restore now to bring apps back.",
     "Investigate a crash","Recovery explains recognized errors and loads graphics from a successful run. Review a short report before sharing it yourself."}
   };
   string[] list=tips[guide];
   for(int i=0;i<4;i++){
    int y=231+i*105;Box(230,y,46,46,dim,2);Pixel("0"+(i+1),242,y+16,2,accent);
    Label(list[i*2],296,y-2,17,fg,true);Wrap(list[i*2+1],296,y+27,722,15);
    if(i!=3)Rule(296,y+84,730);
   }
  }
 }
}

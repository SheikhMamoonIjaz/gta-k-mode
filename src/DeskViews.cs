using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using App=KModeMonitor.App;

namespace Coast {
 internal sealed partial class GameDesk {
  new const int Left=240;
  readonly string[] pages={"Overview","App cleanup","Audio & input","Game files","Graphics","Video memory","Shaders","DLSS 5"};
  readonly string[] hints={"Choose a screen and prepare your PC for GTA 6.","Choose which apps can close. Save your work before cleanup.",
    "Check your controller, microphone and speakers before play.","Check the local installation and tune each screen separately.","Choose how GTA 6 looks on each screen. Changes save automatically.",
    "Choose how much graphics memory VODKA should aim to use on each display.",
    "Check for shader errors and prepare the cache before your next drive.",
    "Tune the neural image and pair it with native 2× frame generation."};
  string StateName(){
   return mode=="pending"?"Restore needed":mode=="restoring"?"Restoring…":mode=="waiting"?"Waiting for GTA 6":mode=="active"?"Game Mode on":
    mode=="cleanup"?"Apps closed":active?"Game Mode":playing?"Game running":"Normal mode";
  }
  void Draw(){
   signature=LayoutKey();
   board.Children.Clear();labels.Clear();buttons.Clear();bars.Clear();
   const string rail="#11192A";
   Box(0,0,208,H,rail,rail,0);Box(207,0,1,H,Line,Line,0);
   var logo=new Image{Source=new BitmapImage(new Uri(Data("K.png"))),Stretch=Stretch.Uniform};
   RenderOptions.SetBitmapScalingMode(logo,BitmapScalingMode.NearestNeighbor);Place(logo,21,28,42,42);
   Text("GTA K Mode",74,25,132,19,White,true);
   Text("VERSION  "+typeof(GameDesk).Assembly.GetName().Version.ToString(3),75,53,125,11,Mint,true);
   string[] icons={"\uE80F","\uE74D","\uE7FC","\uE8B7","\uE790","\uE950","\uE945","\uE7C1"};
   int[] order={0,4,7,5,6,1,2,3};
   for(int row=0;row<order.Length;row++){
    int i=order[row];
    int j=i;string bg=i==page?"#1A3B40":rail,color=i==page?Mint:Soft;
    var b=Btn("p"+i,pages[i],13,84+row*38,182,36,()=>Navigate(j),bg,color,bg);
    var c=Inside(b);IconAt(icons[i],14,7,19,color,c);Text(pages[i],45,5,134,15,color,true,"",c);
   }
   Box(24,392,160,1,Line,Line,0);
   Text("SESSION",25,409,150,12,Dim,true);
   string accent=mode=="pending"?Gold:active?Mint:Soft;
   Box(25,451,9,9,accent,accent,5);Text(StateName(),43,442,158,16,accent,true);
   var enable=Btn("on",active?"Mode is on":"Turn on now",22,488,164,42,()=>Command("Activate"),"#1C3641",Mint,"#28505C",
    "Start cleanup now. Wait up to 15 minutes for GTA 6, then restore when it exits.");
   enable.IsEnabled=plan.Focus&&!active&&mode!="pending"&&!busy&&File.Exists(DeskPlan.Title);
   Btn("restore","Restore now",22,540,164,42,()=>Command("Restore"),"#25334C",White,Line,
    "Return to normal mode. Leave the game running.  Ctrl + R").IsEnabled=restore&&!busy;
   Text("Restores Wi-Fi and apps",24,599,178,13,Dim);
   Text("when the game exits.",24,619,180,13,Dim);
   var zoom=Btn("zoom",full?"Exit full screen":"Full screen",20,677,169,38,Fullscreen,rail,Soft,Line);
   var z=Inside(zoom);IconAt(full?"\uE73F":"\uE740",12,9,16,Soft,z);
   Text(full?"Window":"Full screen",41,7,85,14,Soft,true,"",z);Text("F11",128,8,35,13,Dim,false,"",z);
   Text(page==0?"Play GTA 6":page==7?"DLSS 5 Neural Rendering":pages[page],Left,20,540,31,White,true);
   Text(hints[page],Left+1,66,684,15,Soft);
   Box(938,31,170,38,issue==""?Deep:Panel,issue==""?"#25514A":Line,19);
   Box(957,46,8,8,issue==""?Mint:Gold,issue==""?Mint:Gold,4);
   Text("VODKA"+(version==""?"":"   "+version),977,39,125,14,issue==""?Mint:Gold,true);
   if(page==0)Home();else if(page==1)Cleanup();else if(page==2)Input();else if(page==3)Files();else if(page==4)GraphicsPage();else if(page==5)MemoryPage();else if(page==7)NeuralPage();else ShaderPage();
   Box(Left,626,868,1,Line,Line,0);
   var t=Text("",Left,648,476,14,Soft,false,"notice");t.TextWrapping=TextWrapping.Wrap;t.Height=76;t.IsHitTestVisible=true;
   if(page==4||page==7)Btn("applyPicture","Apply now",729,652,148,58,()=>{
    if(readonlyPreview)return;
    if(Integrations.Installing||Sync.Armed()||Sync.InGame())throw new IOException("Finish the current session or update before applying.");
    Integrations.Scan();plan.ApplyPicture(editScreen);
    Notice((editScreen==0?"Laptop":"Monitor")+" graphics saved to VODKA. Start GTA 6 uses your active display profile.");
   },"#23334E",White,"#334866","Write this screen’s graphics to VODKA without starting the game.").IsEnabled=plan.KeepDlss&&!busy&&!playing&&!active&&mode!="pending";
   else if(page==3)Btn("review","Test profiles",729,652,148,58,()=>{
    if(readonlyPreview)return;
    Integrations.Scan();Scan();Draw();
    Notice("Launch settings checked. The game stayed closed.\n"+plan.Review(screens));
   },"#23334E",White,"#334866","Check both profiles without starting the game or changing VODKA.").IsEnabled=!busy&&!active&&!playing;
   else if(page==5)Btn("pictureLink","Graphics",729,652,148,58,()=>Navigate(4),"#23334E",White,"#334866");
   else Btn("free","Free RAM",729,652,148,58,()=>Command("DeskRam"),"#23334E",White,"#334866",
    "Ask selected apps to close once. Wi-Fi stays on. Restore now reopens apps.").IsEnabled=!busy&&!active&&mode!="pending"&&plan.Selected.Values.Any(b=>b);
   string playText=playing?(active?"Game running":"Enable cleanup"):"Start GTA 6";
   var run=Btn("play",playText,891,652,217,58,()=>{if(playing)Command("Activate");else Play();},Mint,"#092822",Mint,
    "Run GTA 6 through VODKA. The dashboard closes when gameplay starts.");
   var rc=Inside(run);IconAt(playing?"\uE7FC":"\uE768",22,18,19,Deep,rc);
   Text(playText,56,14,156,18,Deep,true,"",rc);
   run.IsEnabled=!busy&&mode!="pending"&&mode!="restoring"&&!(playing&&active);
   Refresh();
  }
  void Home(){
   var drive=new ShoreDrive(false);
   var art=new Image{Source=drive.bitmap,Stretch=Stretch.Fill};
   RenderOptions.SetBitmapScalingMode(art,BitmapScalingMode.NearestNeighbor);
   art.Clip=new RectangleGeometry(new Rect(0,0,540,147),13,13);
   Place(art,Left,108,540,147);
   int picked=plan.Pick(screens);
   var pic=plan.Picture(picked);
   string badge=(picked==0?"1080p":"1440p")+"   /   "+plan.Cap(picked)+" FPS LIMIT";
   if(plan.KeepDlss)badge+=pic.Neural?(pic.Paired?"   /   NR + 2×":"   /   NEURAL"):pic.Frames==0?"":"   /   "+pic.Frames+"× FG";
   Box(Left+14,213,246,29,"#100F23","#100F23",6);
   Text(badge,Left+25,218,230,13,Gold,true);
   var shortcut=Btn("budgetLink",budgetNames[pic.Budget]+"   →",Left+382,211,144,34,()=>Navigate(5),"#100F23",Mint,"#503F62","Change the video memory target");
   shortcut.FontSize=14;
   Box(795,108,313,147);
   Text("AVAILABLE RAM",815,123,255,12,Soft,true);
   Text("",814,139,280,29,White,true,"free");
   Meter("free",815,192,272,8,Mint);
   Text("",815,213,278,14,Soft,false,"target");
   Text("Display profile",Left,278,310,20,White,true);
   Text("Auto detect",946,282,100,15,plan.Auto?Mint:Soft,true);
   Switch("auto","Auto detect",1054,278,plan.Auto,()=>{plan.Auto=!plan.Auto;Save();},!playing&&!busy);
   for(int i=0;i<2;i++){
    int j=i;var display=screens.FirstOrDefault(s=>s.Match==i);bool current=picked==i;
    string name=i==0?"Laptop":"External monitor";
    int x=Left+i*441;
    var b=Btn("screen"+i,name,x,322,427,100,()=>{plan.Auto=false;plan.Screen=j;Save();},
     current?"#153236":Panel,White,current?Mint:Line,"Select "+name+" for the next launch. Auto detect will switch off.");
    b.IsEnabled=!playing&&!busy;
    var c=Inside(b);
    IconAt(i==0?"\uE770":"\uE7F4",22,30,34,current?Mint:Soft,c);
    Text(name,80,15,255,19,White,true,"",c);
    string detail=i==0?"1920 × 1080":"2560 × 1440";
    Text(detail+"    ·    "+(display==null?"Disconnected":display.Hz+" Hz")+"    ·    "+plan.Cap(i)+" FPS",80,51,323,15,display==null?Gold:Soft,false,"",c);
    if(current)IconAt("\uE73E",379,20,21,Mint,c);
   }
   Text("When you start GTA 6",Left,444,410,20,White,true);
   Btn("choose","Choose apps  →",952,442,156,36,()=>Navigate(1),Bg,Mint,Bg);
   Box(Left,491,868,114);
   Text("Close selected apps",260,504,360,16,White,true);
   Text("Recheck about every 5 seconds during play",260,530,374,14,Soft);
   Switch("focus","Close selected apps during gameplay",604,514,plan.AutoClose,()=>{
    plan.AutoClose=!plan.AutoClose;Save();
   },!active&&!busy);
   Box(682,511,1,53,Line,Line,0);
   Text("Turn Wi-Fi off",707,504,263,16,White,true);
   Text("Keep Bluetooth and USB on",707,530,300,14,Soft);
   Switch("wifi","Turn Wi-Fi off in Game Mode",1032,514,plan.Offline,()=>{plan.Offline=!plan.Offline;Save();},!active&&!busy);
   Text("Audio, microphone, controller, graphics and Windows services stay available.",260,569,826,14,Dim);
  }
  void UpdateStatus(){
   string msg=DateTime.UtcNow<noticeUntil?status:"";
   if(String.IsNullOrEmpty(msg)){
    if(mode=="pending")msg="Recovery needed. Use Restore now before starting a new session.";
    else if(active||restore)msg=(mode=="waiting"?"Waiting up to 15 minutes. ":"")+Read("cleanup-status.txt");
    else if(issue!="")msg=issue;
    else if(page==1)msg="Tray apps without a close option use "+ram.Hidden.Sum(g=>g.MiB).ToString("N0")+" MiB. "+(ram.Valid?"Excluding selected apps and the game, about "+Math.Max(0,ram.BackgroundGiB-ram.Optional.Where(g=>plan.Selected[g.Key]).Sum(g=>g.MiB)/1024).ToString("0.0")+" GiB is in use.":"Save prompts need your attention.");
    else if(page==2)msg="Device checks use your Windows defaults. The mic test runs locally for eight seconds and saves no audio.";
    else if(page==3)msg="Test profiles checks settings without opening the game. Pipeline replay applies at the next launch.";
    else if(page==5)msg=plan.KeepDlss?"Settings save automatically. Start GTA 6 applies your active display’s profile. Memory targets are estimates.":"Automatic DLSS settings are off. VODKA keeps your texture choice. Memory targets still apply at launch.";
    else if(page==6)msg=preparing?"Preparing shaders. Leave this window open until VODKA finishes.":"Preparation keeps your existing cache. New areas may still need to compile shaders while you play.";
    else if(page==7)msg=NeuralStatus();
    else if(page==4)msg=plan.KeepDlss?"Apply now writes this profile to VODKA. Start GTA 6 uses the active display’s settings.":"Automatic graphics are off. Start GTA 6 keeps VODKA’s existing picture choices.";
    else msg=plan.Focus?"Save your work first. "+(plan.AutoClose?"Selected apps will close. ":"")+(plan.Offline?"Wi-Fi will turn off. ":"")+"Use Restore now to undo.":"Normal launch keeps your apps and Wi-Fi as they are.";
   }
   if(String.IsNullOrEmpty(msg))msg="Session in progress. Use Restore now to return to normal.";
   Label("notice",msg,mode=="pending"?Gold:Soft);
   if(labels.ContainsKey("notice"))labels["notice"].ToolTip=msg;
  }
  void Cleanup(){
   Box(Left,108,868,108);
   string[] names={"AVAILABLE","IN USE","GTA 6 + VODKA","OTHER MEMORY"};
   for(int i=0;i<4;i++){
    int x=Left+20+i*216;
    if(i>0)Box(x-20,125,1,70,Line,Line,0);
    Text(names[i],x,127,177,12,Soft,true);
    Text("",x,151,190,24,i==0?Mint:White,true,"metric"+i);
   }
   Text("",Left,235,535,16,White,true,"selection");
   Btn("select","Select all",863,230,116,36,()=>SelectAll(true)).IsEnabled=!busy&&!active;
   Btn("clear","Clear all",991,230,116,36,()=>SelectAll(false)).IsEnabled=!busy&&!active;
   var all=App.Apps.OrderByDescending(a=>ram.Optional.Concat(ram.Hidden).Where(g=>g.Key==a.key).Sum(g=>g.MiB)).ThenBy(a=>a.label).ToList();
   int count=(all.Count+11)/12;
   if(groupOffset>=count)groupOffset=0;
   int row=0;
   foreach(var a in all.Skip(groupOffset*12).Take(12)){
    int x=Left+(row%2)*441,y=280+(row/2)*47;row++;
    bool selected=plan.Selected[a.key];string key=a.key;
    var b=Btn("app"+key,a.label,x,y,427,41,()=>{plan.Selected[key]=!plan.Selected[key];Save();},Panel,White,Line,
     a.label+"   ·   "+(selected?"Ask to close":"Leave open"));
    b.IsEnabled=!busy&&!active;
    AutomationProperties.SetName(b,a.label+(selected?", close":", keep"));
    var c=Inside(b);
    IconAt(selected?"\uE73A":"\uE739",14,10,18,selected?Mint:Dim,c);
    Text(a.label,48,8,230,15,White,true,"",c);
    Text("",277,9,132,14,Dim,false,"use"+key,c).TextAlignment=TextAlignment.Right;
   }
   if(File.Exists(Data("Last game memory.txt")))Btn("report","Last game RAM report",Left,570,230,38,()=>Process.Start(new ProcessStartInfo(Data("Last game memory.txt")){UseShellExecute=true}));
   else Text("Tray apps with no close option stay open. Uncheck to keep.",Left,579,494,14,Soft);
   Btn("back","Previous",825,570,105,38,()=>{groupOffset--;Draw();}).IsEnabled=groupOffset>0;
   Text((groupOffset+1)+" / "+count,940,577,56,15,White,true).TextAlignment=TextAlignment.Center;
   Btn("next","Next",1007,570,101,38,()=>{groupOffset++;Draw();}).IsEnabled=groupOffset+1<count;
  }
  void SelectAll(bool selected){
   foreach(var a in App.Apps)plan.Selected[a.key]=selected;
   Save();
  }
  void Input(){
   Box(Left,108,868,163);
   IconAt("\uE720",263,132,23,Mint);
   Text("Microphone",303,123,424,19,White,true);
   Text("",303,157,593,15,Soft,false,"mic");
   Meter("level",265,202,819,9,Mint);
   Text("",265,226,800,14,Dim,false,"message");
   Btn("test","Test mic",906,132,178,46,()=>{
    if(audio.Testing)audio.StopMicTest();else audio.StartMicTest();RefreshMeter();
   });
   string[] labels={"Sound output","Controller","Bluetooth","Wi-Fi"};
   string[] symbols={"\uE767","\uE7FC","\uE702","\uE701"};
   for(int i=0;i<4;i++){
    int y=287+67*i;
    Box(Left,y,868,59);IconAt(symbols[i],262,y+18,21,Soft);
    Text(labels[i],306,y+15,180,16,White,true);
    Text("",498,y+16,592,15,Soft,false,"device"+i);
   }
   Text("Connect the USB receiver and press a controller button to check input.",Left,571,650,15,Soft);
   Btn("sound","Sound settings",919,558,189,47,()=>Process.Start("ms-settings:sound"));
  }
  void RefreshMeter(){
   if(page!=2||closed)return;
   Level("level",audio.Testing?audio.Level/100.0:audio.Peak/100.0);
   Label("message",audio.Message+(audio.Peak>0?"     ·     Peak "+audio.Peak+"%":""));
   if(buttons.ContainsKey("test"))buttons["test"].Content=audio.Testing?"Stop test":"Test mic";
   var pad=Hub.DeskPad();
   if(pad.online)Label("device1","Controller "+pad.slot+"   ·   "+(pad.Pressed()==""?"Ready":pad.Pressed()),Mint);
   else Label("device1","Connect an Xbox-compatible controller",Soft);
  }
  int editScreen;
  void GraphicsPage(){
   bool edit=!busy&&!playing;
   ScreenTabs();
   Text("Apply DLSS at every launch",801,117,233,15,White,true);
   Switch("protect","Apply DLSS at every launch",1053,114,plan.KeepDlss,()=>{plan.KeepDlss=!plan.KeepDlss;Save();},edit&&(Machine.Gen||plan.KeepDlss));
   var pic=plan.Picture(editScreen);bool enabled=edit&&plan.KeepDlss;
   Box(Left,162,868,122);
   Text("Frame Generation",259,174,354,17,White,true);
   Text("DLSS 5 Neural Rendering",710,174,341,17,White,true);
   int col=0;
   foreach(int item in VodkaFrames.Choices){
    int factor=item;bool selected=pic.Effective==factor;
    string titleText=factor==0?"Off":factor+"×";
    var choice=Btn("factor"+factor,titleText,259+col++*98,204,89,38,()=>{
     pic.SetFrames(factor,gallery||VodkaFrames.PairIssue()=="");Save();
    },selected?Deep:Panel,selected?Mint:White,selected?Mint:Line,
     factor==0?"Use only rendered frames":factor==2?"Use native 2× on compatible hardware":"Use multi-frame generation without Neural Rendering");
    choice.IsEnabled=enabled;AutomationProperties.SetName(choice,"Frame Generation "+titleText+(selected?", selected":""));
   }
   Box(666,178,1,65,Line,Line,0);
   bool installed=gallery||VodkaFrames.HasNeuralModel();
   bool pairing=gallery||VodkaFrames.PairIssue()=="";
   Btn("neuralSettings",!installed?"Model missing  →":pic.Neural?(pic.Paired?"Native 2× + neural  →":"Neural only  →"):"Tune DLSS 5  →",
    710,204,254,38,()=>Navigate(7),Panel,Mint,Line);
   Switch("neural","DLSS 5 Neural Rendering",1034,208,pic.Neural,()=>{
    pic.SetNeural(!pic.Neural,pairing);Save();
   },enabled&&(installed||pic.Neural));
   Text(!installed?"Check System → Runtimes in VODKA for the Neural Rendering model.":pic.Neural?
    "One neural pass. Choose Off or native 2× here. 3× and 4× switch off Neural Rendering.":
    pairing?"DLSS 5 uses native 2×. Your current multiplier returns when you turn DLSS 5 off.":"Open DLSS 5 to check support for native 2× pairing.",
    259,251,834,14,Soft);
   Text("Image quality",Left,292,420,19,White,true);
   for(int n=0;n<2;n++){
    bool ultra=n==1,on=ultra==pic.Ultra;
    var b=Btn("quality"+n,ultra?"Ultra Quality":"Quality",Left+n*221,332,209,46,()=>{pic.Ultra=ultra;Save();},on?Deep:Panel,on?Mint:White,on?Mint:Line);
    b.IsEnabled=enabled;
   }
   Text("Full textures",744,337,260,16,White,true);
   Text(pic.Budget==2?"Low VRAM uses lighter textures":"Uses more graphics memory",744,361,276,14,pic.Budget==2?Gold:Soft);
   Switch("full","Full textures",1034,342,pic.Full&&pic.Budget!=2,()=>{pic.Full=!pic.Full;Save();},enabled&&pic.Budget!=2);
   Text(pic.Ultra?"Higher render resolution. Switch to Quality if driving feels uneven.":"DLSS Quality   ·   Reflex on   ·   Ray Reconstruction on",Left,391,856,14,pic.Ultra?Gold:Soft);
   string[] title={"Draw distance","Crowd density","Traffic density"};
   for(int r=0;r<3;r++){
    int row=r,y=433+57*r;
    Text(title[r],Left,y+8,280,16,White,true);
    int j=0;
    foreach(int item in (r==0?new[]{40,60,80}:new[]{25,40,65})){
     int value=item;bool on=value==(r==0?pic.Draw:r==1?pic.Crowd:pic.Traffic);
     var b=Btn("world"+r+j,value+"%",554+j*187,y,179,43,()=>{
      if(row==0)pic.Draw=value;else if(row==1)pic.Crowd=value;else pic.Traffic=value;Save();
     },on?Deep:Panel,on?Mint:White,on?Mint:Line,title[r]);
     b.IsEnabled=enabled;AutomationProperties.SetName(b,title[r]+" "+value+" percent");j++;
    }
   }
  }
  void Files(){
   string[] paths={Sync.V,Integrations.GameDir,Integrations.VData};
   string[] names={"VODKA","GTA 6 folder","Game data"};
   for(int i=0;i<3;i++){
    var folder=paths[i];int y=108+i*64;
    Box(Left,y,868,56);
    Text(names[i],260,y+15,146,15,White,true);
    Text(folder,405,y+16,i==1?430:555,14,Soft);
    if(i==1)Btn("chooseGame","Change",850,y+8,128,40,ChooseGame,Panel,Mint,Line,
     "Choose the GTA 6 game folder and save it to VODKA.").IsEnabled=!active&&!playing&&!busy&&!readonlyPreview;
    Btn("folder"+i,"Open",991,y+8,101,40,()=>{
     if(Directory.Exists(folder))Process.Start(new ProcessStartInfo(folder){UseShellExecute=true});
    },Panel,Mint,Line,folder).IsEnabled=Directory.Exists(folder);
   }
   Text(issue==""?"Game and runtime paths match.":issue,Left,310,500,14,issue==""?Mint:Gold,true);
   Btn("scan","Rescan",754,302,120,40,()=>{Integrations.Scan();Scan();Draw();Notice(issue==""?"Game files located.":issue);}).IsEnabled=!active&&!playing&&!busy;
   Btn("locate","Find VODKA folder",885,302,223,40,()=>{
    using(var pick=new System.Windows.Forms.FolderBrowserDialog{Description="Choose the VODKA folder that contains vodka.exe and vodka-launcher.exe.",ShowNewFolderButton=false}){
     if(pick.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
     Integrations.SetFolder(0,pick.SelectedPath);Scan();Draw();
    }
   }).IsEnabled=!active&&!playing&&!busy;
   Text("Frame limits and pipeline replay",Left,358,650,20,White,true);
   for(int i=0;i<2;i++){
    int j=i,x=Left+i*441;
    var profile=plan.Picture(i);
    string device=i==0?"Laptop":"Monitor";
    Box(x,397,427,211);
    Text(device+(i==0?"   ·   1080p":"   ·   1440p"),x+20,410,237,17,White,true);
    Text(plan.Threshold(i)+" MiB RAM floor",x+215,413,191,13,Soft).TextAlignment=TextAlignment.Right;
    int k=0;
    foreach(int rate in new[]{30,40,60}){
     int value=rate;bool picked=plan.Cap(i)==rate;
     var button=Btn("cap"+i+rate,rate+" FPS",x+20+k++*132,447,120,42,()=>{
      if(j==0)plan.LaptopCap=value;else plan.MonitorCap=value;Save();
     },picked?Deep:Panel,picked?Mint:White,picked?Mint:Line);
     button.IsEnabled=!playing&&!busy;
     AutomationProperties.SetName(button,device+" base "+rate+" FPS"+(picked?", selected":""));
    }
    for(int n=0;n<2;n++){
     bool quick=n==1,selected=quick==profile.QuickStart;
     string caption=quick?"Quick start":"Smooth play";
     var button=Btn("pipeline"+i+n,caption,x+20+n*198,503,186,43,()=>{profile.QuickStart=quick;Save();},
      selected?Deep:Panel,selected?Mint:White,selected?Mint:Line);
     button.IsEnabled=!busy&&!playing;
     AutomationProperties.SetName(button,device+" "+caption+(selected?", selected":""));
    }
    Text(profile.QuickStart?"Start sooner. New areas may stutter.":"Replay the full pipeline list before play.",x+20,563,391,14,Soft);
   }
  }
  void Refresh(){
   if(page==0){
    Label("free",ram.Valid?ram.AvailableGiB.ToString("0.0")+" / "+ram.TotalGiB.ToString("0.0")+" GiB":"Checking…");
    Level("free",ram.Valid?ram.AvailableGiB/ram.TotalGiB:0);
    Label("target",!ram.Valid?"RAM unavailable":ram.BackgroundGiB.ToString("0.0")+" GiB outside game   ·   Goal < 8",ram.UnderTarget?Mint:Gold);
   }
   if(page==1){
    int i=0;foreach(double value in new[]{ram.AvailableGiB,ram.UsedGiB,ram.GameGiB,ram.BackgroundGiB}){
     Label("metric"+i,ram.Valid?value.ToString("0.00")+" GiB":"—",i==3&&!ram.UnderTarget?Gold:i==0?Mint:White);i++;
    }
    double selected=ram.Optional.Where(g=>plan.Selected[g.Key]).Sum(g=>g.MiB);
    Label("selection",App.Apps.Count(a=>plan.Selected[a.key])+" selected   ·   "+(ram.Valid?selected.ToString("N0")+" MiB in eligible apps":"No estimate")+(ram.Partial?"   ·   Partial reading":""));
    foreach(var a in App.Apps){
     var group=ram.Optional.FirstOrDefault(g=>g.Key==a.key);
     var hidden=ram.Hidden.FirstOrDefault(g=>g.Key==a.key);
     Label("use"+a.key,group!=null?group.MiB.ToString("N0")+" MiB":hidden!=null?"Tray "+hidden.MiB.ToString("N0")+" MiB":"—",group==null?Dim:Gold);
    }
   }
   if(page==2){
    Label("mic",io.Mic,io.MicMuted?Gold:Soft);
    Label("device0",io.Output,io.OutputMuted?Gold:Soft);
    Label("device2",io.Bluetooth);Label("device3",io.Wifi);
    RefreshMeter();
   }
   UpdateStatus();
  }
 }
}

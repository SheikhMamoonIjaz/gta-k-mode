using System;
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Web.Script.Serialization;
using Session=KModeMonitor.Snapshot;

namespace Coast {
 internal sealed partial class GameDesk {
  static readonly string[] budgetNames={"Standard","Balanced","Low VRAM"};
  bool gallery,preparing,scanning,fullPrep;
  int revision;
  Session previous=new Session();
  DeskShaders.Report shaders=new DeskShaders.Report();
  void LoadSession(){
   previous=new Session();
   try{
    var s=new JavaScriptSerializer().Deserialize<Session>(Read("last-run.json"));
    if(s!=null&&!s.active)previous=s;
   }catch(ArgumentException){}catch(InvalidOperationException){}
  }
  // Fixed sample data only for the public screenshot gallery.
  void DemoData(){
   screens=new System.Collections.Generic.List<Output>{
    new Output{Name="Laptop",W=1920,H=1080,Hz=60},new Output{Name="Monitor",Main=true,W=2560,H=1440,Hz=120}};
   plan=new DeskPlan{KeepDlss=true,Auto=true,Screen=1};
   foreach(var item in KModeMonitor.App.Apps)plan.Selected[item.key]=true;
   plan.InternalPicture.Budget=1;
   plan.ExternalPicture.Budget=2;plan.ExternalPicture.Soft=true;plan.ExternalPicture.Frames=3;
   plan.ExternalPicture.SetNeural(true,true);
   previous=new Session{seconds=2460,vram=9824,vramTotal=16384,ramFree=2752,temp=74,pipelineHitches=3,worstPipelineWaitMs=51};
   shaders=new DeskShaders.Report{Headline="Shader cache reused",Cache="18,406 hits · 2 misses · 0 write errors · 0 damaged",
    Detail="No cache errors in this checkpoint. New scenes or settings may still trigger compilation.",
    LastRun="Demo session   ·   Game Mode log",NeuralState="Evaluated",GenerationState="2× enabled",CanPrepare=true,measured=true};
   ram=new DeskMemory.Snapshot{Valid=true,TotalGiB=16,AvailableGiB=10.2,BackgroundGiB=5.8};
   mode="normal";version="0.9.2";active=restore=playing=false;issue="";
  }
  void ScreenTabs(){
   for(int n=0;n<2;n++){
    int pick=n;bool on=n==editScreen;
    Btn("edit"+n,n==0?"Laptop   ·   1080p":"Monitor   ·   1440p",Left+n*220,108,208,42,()=>{editScreen=pick;Draw();},on?Deep:Panel,on?Mint:Soft,on?Mint:Line);
   }
  }
  void MemoryPage(){
   ScreenTabs();
   var pic=plan.Picture(editScreen);
   int video=gallery?16384:Machine.CanRT?Machine.Video:0;
   Text(video>0?(video/1024.0).ToString("0.0")+" GiB detected":"Automatic memory detection",812,117,295,15,Soft,true).TextAlignment=TextAlignment.Right;
   string[] top={"Use VODKA’s own budget","Release idle DLSS memory","Load extra models as needed"};
   string[] sub={"Keep texture preferences","Keep texture preferences",plan.KeepDlss?"Lower textures by one level":"Keep VODKA textures"};
   string[] colors={"#A7BFFF",Gold,Mint};
   for(int i=0;i<3;i++){
    int k=i,x=Left+i*294;bool on=i==pic.Budget;
    string accent=colors[i];
    var b=Btn("budget"+i,budgetNames[i],x,169,280,155,()=>{pic.Budget=k;Save();},on?Deep:Panel,White,on?Mint:Line,DeskBudget.Describe(i,video));
    b.IsEnabled=!playing&&!busy;
    AutomationProperties.SetName(b,budgetNames[i]+(on?", selected. ":". ")+top[i]+". "+sub[i]);
    var c=Inside(b);
    for(int j=0;j<8;j++){
     string color=j<8-2*i?accent:"#374963";
     Box(20+j*12,21,8,13,color,color,1,c);
    }
    if(on)IconAt("\uE73E",233,17,21,Mint,c);
    Text(budgetNames[i],18,43,248,22,White,true,"",c);
    Text(top[i],19,86,250,15,Soft,false,"",c);
    Text(sub[i],19,113,250,14,i==2&&plan.KeepDlss?Gold:Soft,false,"",c);
   }
   Text(DeskBudget.Describe(pic.Budget,video),Left+2,337,860,15,Mint,true);
   Box(Left,375,868,84);
   Text("Reduce texture shimmer",260,387,540,17,White,true);
   Text("Soften distant textures that flicker when the camera moves.",260,416,743,15,Soft);
   Switch("soft","Reduce texture shimmer",1032,401,pic.Soft,()=>{pic.Soft=!pic.Soft;Save();},!busy&&!playing);
   Text("Last session",Left,477,300,19,White,true);
   Text(previous.seconds>0?(previous.seconds/60)+" min   ·   "+(previous.thermal?"GPU reached its thermal limit":previous.ramFree>=0&&previous.ramFree<1024?"Low system RAM":"Session summary"):"Play once to collect results",
    Left+258,481,609,14,previous.thermal||previous.ramFree>=0&&previous.ramFree<1024?Gold:Soft,true).TextAlignment=TextAlignment.Right;
   Box(Left,515,868,90);
   string[] titles={"PEAK VRAM","LOWEST FREE RAM","PEAK GPU TEMPERATURE"};
   string[] values={previous.vram<0?"—":(previous.vram/1024).ToString("0.0")+" GiB",previous.ramFree<0?"—":previous.ramFree.ToString("N0")+" MiB",previous.temp<0?"—":previous.temp.ToString("0")+" °C"};
   for(int i=0;i<3;i++){
    int x=Left+20+i*288;
    if(i>0)Box(x-20,531,1,55,Line,Line,0);
    Text(titles[i],x,528,254,12,Soft,true);
    Text(values[i],x,548,250,24,(i==2&&previous.thermal||i==1&&previous.ramFree>=0&&previous.ramFree<1024)?Gold:White,true);
   }
  }
  async void ScanShaders(){
   if(preparing||readonlyPreview)return;
   int current=++revision;scanning=true;LoadSession();Draw();
   try{
    var result=await DeskShaders.ReadAsync();
    if(current==revision)shaders=result;
   }catch(Exception e){if(current==revision)shaders=new DeskShaders.Report{Headline="Could not read shader log",Detail=e.Message,Warning=true};}
   finally{if(current==revision){scanning=false;if(!closed&&(page==6||page==7))Draw();}}
  }
  async void PrepareShaders(){
   if(busy||readonlyPreview||preparing||scanning||!shaders.CanPrepare)return;
   busy=preparing=true;audio.StopMicTest();noticeUntil=DateTime.MinValue;Draw();
   try{
    shaders=await DeskShaders.PrepareAsync(fullPrep);
    if(shaders.Success)Sync.Put(Data("shader-prepared.txt"),Sync.Bytes(DateTime.UtcNow.ToString("o"),false));
    Notice(shaders.Headline+". "+shaders.Detail);
   }catch(Exception e){Notice(e.Message);}
   finally{busy=preparing=false;if(!closed){SyncState();Draw();Sample();}}
  }
  string Prepared(){
   if(gallery)return "Last prepared   ·   12 May, 14:30";
   DateTimeOffset time;
   if(!DateTimeOffset.TryParse(Read("shader-prepared.txt"),CultureInfo.InvariantCulture,DateTimeStyles.None,out time))return "No preparation recorded yet";
   return "Last prepared   ·   "+time.LocalDateTime.ToString("dd MMM, HH:mm");
  }
  void ShaderPage(){
   var r=shaders;
   bool wait=preparing||scanning;
   string shade=wait?Mint:r.Warning?Gold:r.measured||r.Success?Mint:Soft;
   Box(Left,108,868,200);
   IconAt(wait?"\uE895":r.Warning?"\uE7BA":r.measured||r.Success?"\uE73E":"\uE946",260,130,23,shade);
   Text(preparing?"Preparing shaders…":scanning?"Reading cache report…":r.Headline,298,120,633,22,shade,true);
   Btn("rescanShaders","Refresh",964,123,122,39,ScanShaders).IsEnabled=!busy&&!wait;
   Text(wait?"VODKA   ·   Local cache":r.LastRun,298,156,625,14,Soft);
   var detail=Text(preparing?"VODKA is compiling shaders. Keep this window open. You can minimize it.":scanning?"Checking the latest local log.":r.Detail,260,188,827,15,White);
   detail.TextWrapping=TextWrapping.Wrap;detail.Height=48;
   if(preparing){
    Place(new ProgressBar{IsIndeterminate=true,Foreground=Ink(Mint),Background=Ink(Line)},260,250,825,8);
   }else{
    Text(scanning?"":r.Cache,260,238,822,16,shade,true);
    string stalls=previous.pipelineHitches>0?"Last session   ·   "+previous.pipelineHitches+" long frames with pipeline waits   ·   Longest wait "+previous.worstPipelineWaitMs.ToString("N0")+" ms":
     previous.samples>0?"Last session   ·   No long pipeline waits recorded":"No pipeline timings from the last session";
    Text(stalls,260,271,825,14,Soft);
   }
   Text("Prepare before play",Left,326,419,20,White,true);
   Text(Prepared(),679,331,428,14,Soft,true).TextAlignment=TextAlignment.Right;
   for(int i=0;i<2;i++){
    bool deep=i==1,chosen=deep==fullPrep;
    var button=Btn("prepMode"+i,deep?"Full":"Balanced",Left+i*268,371,256,85,()=>{fullPrep=deep;Draw();},chosen?Deep:Panel,White,chosen?Mint:Line);
    var c=Inside(button);button.IsEnabled=!busy;
    Text(deep?"Full":"Balanced",16,10,190,17,chosen?Mint:White,true,"",c);
    if(chosen)IconAt("\uE73E",213,14,18,Mint,c);
    Text(deep?"Warm every shader pipeline":"Recommended for most runs",16,44,226,14,Soft,false,"",c);
   }
   Btn("prepare",preparing?"Preparing…":"Prepare shaders",776,371,332,85,PrepareShaders,"#263B50",Mint,"#39617A").IsEnabled=!busy&&!wait&&r.CanPrepare&&!active&&!playing&&mode!="pending";
   var hint=Text(wait?"Please wait for the current operation to finish.":r.BlockReason!=""?r.BlockReason:
    "This uses VODKA’s compiler. Your apps and Wi-Fi stay on. The game stays closed.",Left,470,867,14,r.BlockReason!=""&&!wait?Gold:Soft);
   hint.TextWrapping=TextWrapping.Wrap;hint.Height=44;
   Box(Left,519,868,86);
   Text("Save a local performance log",260,532,670,17,White,true);
   Text("Records frame times and shader messages. Each logged launch replaces the previous log.",260,561,750,14,Soft);
   Switch("capture","Save local performance log",1032,546,plan.Capture,()=>{plan.Capture=!plan.Capture;Save();},!active&&!busy&&!playing);
  }
 }
}

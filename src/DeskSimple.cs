using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Web.Script.Serialization;

namespace Coast {
 internal sealed partial class GameDesk {
  static bool IsDetail(int n){return n>=3&&n<=7;}
  static bool DisplayPage(int n){return n==3||n==4||n==5||n==7||n==8;}
  string PictureTitle(DeskPicture pic){
   if(!plan.KeepDlss)return "VODKA settings";
   if(pic.Neural)return pic.Look.Style=="natural"?"Natural":pic.Look.Style=="cinematic"?"Cinematic":"Standard";
   return pic.Frames==3?"Smooth motion":pic.Frames==2?"Everyday":pic.Frames==0?(pic.FastInput?"Responsive":"Original frames"):"Custom";
  }
  string PictureSummary(DeskPicture p){
   if(!plan.KeepDlss)return "Uses your current game settings";
   return (p.Neural?"DLSS 5":"DLSS")+"   ·   "+(p.Effective==0?"No frame generation":p.Effective+"× frame generation");
  }
  bool HasThree(){
   if(gallery)return true;
   try{
    var config=new JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(File.ReadAllText(Integrations.VConfig));
    var launch=(System.Collections.Generic.Dictionary<string,object>)config["launch"];
    var dll=Path.Combine(Sync.V,@"mfg\MFGUnlocker.dll");
    return true.Equals(launch["useMfgUnlocker"])&&String.Equals(launch["mfgUnlocker"] as string,dll,StringComparison.OrdinalIgnoreCase)&&File.Exists(dll);
   }catch{return false;}
  }
  void SimplePage(){
   ScreenTabs();
   var p=plan.Picture(editScreen);
   bool edit=!busy&&!active&&!playing;
   bool ready=gallery||Machine.Gen;
   string reason=gallery?"":VodkaFrames.PairIssue();
   bool canThree=HasThree();
   int selected=!plan.KeepDlss?-1:p.Neural?(p.Paired&&p.Look.Style=="natural"?0:-1):p.Frames==3?1:p.Frames==2?2:p.Frames==0&&p.FastInput?3:-1;
   Text(selected<0?"Current picture   ·   "+PictureTitle(p):"Saves automatically",774,120,332,14,Soft,true).TextAlignment=TextAlignment.Right;
   string[] names={"Natural","Smooth motion","Everyday","Responsive"};
   string[] subtitles={"DLSS 5  +  native 2×","3× frame generation","Native 2×","Rendered frames only"};
   string[] a={"Bring out detail in","Prioritize smooth motion.","Use less GPU power","Skip frame generation"};
   string[] b={"faces and scenery.","Neural Rendering is off.","than Natural.","and extra smoothing."};
   string[] colors={Mint,"#FFBC98","#ACB6FF","#FFDA89"};
   string[] icons={"\uE706","\uE916","\uE7F4","\uE7FC"};
   int[][] shapes={new[]{1,2,4,6,7,6,4,2,1,2,3},new[]{1,1,2,2,3,4,6,1,2,3,4},new[]{2,2,3,3,5,5,4,4,2,2,3},new[]{2,2,2,7,2,2,2,7,2,2,2}};
   int column=0;
   foreach(int index in new[]{3,0,2,1}){
    int k=index;bool on=selected==k;
    bool available=ready&&(k==0?reason=="":k==1?canThree:true);
    var button=Btn("look"+k,names[k],Left+column++*220,172,208,249,()=>{
     plan.KeepDlss=true;
     if(k==0){p.Look.Style="natural";p.SetNeural(true,true);}
     else if(k==3){p.Choose(0);p.FastInput=true;}
     else p.Choose(k==1?3:2);
     Save();
    },on?"#123336":Panel,White,on?Mint:Line);
    button.IsEnabled=edit&&available;
    var c=Inside(button);
    string color=colors[k];
    Box(13,15,178,69,k==0?"#1E4648":k==1?"#43313F":k==2?"#293456":"#3A342E",Line,9,c);
    IconAt(icons[k],25,32,31,color,c);
    for(int j=0;j<11;j++){
     int h=shapes[k][j]*5;Box(76+j*9,66-h,6,h,color,color,1,c);
    }
    Text(names[k],14,99,182,19,White,true,"",c);
    Text(subtitles[k],15,133,182,14,color,true,"",c);
    Text(a[k],15,167,182,14,Soft,false,"",c);
    Text(b[k],15,188,182,14,Soft,false,"",c);
    Text(!available?"Unavailable":on?"✓   Selected":"Choose   →",15,219,182,13,on?Mint:Soft,true,"",c);
    AutomationProperties.SetName(button,names[k]+" "+subtitles[k]+(on?", selected":""));
   }
   Box(Left,440,868,72,"#162639","#2C4458");
   IconAt("\uE946",259,464,20,Mint);
   var note=Text(selected==3?"Reflex stays on. Neural Rendering and frame generation are off. For a sharper image, try Quality in Graphics.":
    reason!=""?reason:!canThree?"3× is unavailable. Check the frame generation options in VODKA.":
    "Natural pairs Neural Rendering with 2×. Smooth motion uses 3× separately. For quicker steering, try Responsive.",
    296,454,783,15,White);
   note.TextWrapping=TextWrapping.Wrap;note.Height=52;
   Text("Faster controls",Left,533,194,18,White,true);
   Switch("fastInput","Faster controls for this screen",646,534,p.FastInput,()=>{p.FastInput=!p.FastInput;Save();},edit);
   Text(p.FastInput?"Extra smoothing is off. Motion can look less even.":"Skip extra smoothing to reduce controller delay.",Left,571,484,14,Soft);
   Btn("fine","Graphics",735,540,158,50,()=>Navigate(4),Panel,White,Line);
   Btn("fineNeural","DLSS 5 settings",906,540,202,50,()=>Navigate(7),Panel,Mint,Line);
  }
  void AdvancedPage(){
   int[] target={4,7,5,6,3};
   string[] icons={"\uE790","\uE7C1","\uE950","\uE945","\uE8B7"};
   string[] notes={"DLSS quality, frame generation and city detail","Style, lighting, skin detail and the last log","Texture quality and graphics memory targets","Prepare shaders and check for slowdowns","Game folder, frame limits and pipeline replay"};
   string[] colors={"#B9C3FF",Mint,"#A6D8FF",Gold,"#FFC2A1"};
   for(int i=0;i<5;i++){
    int k=target[i];string title=k==7?"DLSS 5 Neural Rendering":pages[k];
    var btn=Btn("p"+k,title,Left,108+i*100,868,87,()=>Navigate(k),Panel,White,Line);
    var c=Inside(btn);Box(17,16,53,53,"#25324A","#25324A",10,c);IconAt(icons[i],31,30,24,colors[i],c);
    Text(title,91,13,630,19,White,true,"",c);
    Text(notes[i],91,46,683,15,Soft,false,"",c);
    IconAt("\uE76C",819,30,21,Soft,c);
    AutomationProperties.SetName(btn,title+". "+notes[i]);
   }
  }
 }
}

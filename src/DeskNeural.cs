using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

namespace Coast {
 internal sealed partial class GameDesk {
  void ChooseGame(){
   if(readonlyPreview||busy||active||playing)return;
   using(var picker=new System.Windows.Forms.FolderBrowserDialog{
    Description="Choose the game folder or the folder that contains it. VODKA and Game Mode will use the same location.",
    SelectedPath=Integrations.GameDir,ShowNewFolderButton=false}){
    if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
    string folder=GameFolder.Locate(picker.SelectedPath);
    GameFolder.Bind(folder);Scan();Draw();
    Notice(issue==""?"Game folder verified and linked to VODKA.":issue);
   }
  }
  string NeuralStatus(){
   string problem=gallery?"":VodkaFrames.PairIssue();
   if(problem!="")return problem;
   var pic=plan.Picture(editScreen);
   if(!plan.KeepDlss)return "Enable auto DLSS to apply your graphics profile when starting GTA 6.";
   if(!pic.Neural)return "DLSS 5 is off. Your regular frame generation preference is in use.";
   return pic.Paired?"Set for the next launch. The last log shows what VODKA reported during a previous run.":
     "One neural pass without generated frames. Select Neural + 2× to use both.";
  }
  void NeuralRow(string id,string title,string info,int y,string[] choices,string current,Action<string> update,bool enabled){
   Text(title,Left+2,y+1,230,16,White,true);
   Text(info,Left+2,y+24,252,13,Soft);
   double step=614.0/choices.Length;
   for(int i=0;i<choices.Length;i++){
    string value=choices[i];bool selected=value==current;
    string caption=Char.ToUpperInvariant(value[0])+value.Substring(1);
    var b=Btn(id+i,caption,502+i*step,y+3,step-8,39,()=>{update(value);Save();},
     selected?Deep:Panel,selected?Mint:White,selected?Mint:Line,info);
    b.IsEnabled=enabled;b.FontSize=14;
    AutomationProperties.SetName(b,title+", "+caption+(selected?", selected":""));
   }
  }
  void NeuralPage(){
   ScreenTabs();
   var pic=plan.Picture(editScreen);var look=pic.Look;
   bool available=gallery||Machine.Gen&&VodkaFrames.HasNeuralModel(),edit=!playing&&!busy&&!active;
   string issuePair=gallery?"":VodkaFrames.PairIssue();
   bool enabled=edit&&plan.KeepDlss&&available;
   bool on=pic.Neural&&plan.KeepDlss;
   if(!plan.KeepDlss)
    Btn("enableAuto","Enable auto DLSS",905,108,203,42,()=>{plan.KeepDlss=true;Save();},Deep,Mint,Mint).IsEnabled=available&&edit;
   else Btn("resetLook","Restore Natural",917,108,191,42,()=>{pic.Look=new NeuralLook();Save();},Panel,Mint,Line,
    "Restore the Natural look for this display. Keeps the frame mode unchanged.").IsEnabled=enabled;
   Text("ONE PASS",746,120,151,12,Gold,true).TextAlignment=TextAlignment.Right;
   int modeIndex=on?(pic.Paired?2:1):0;
   string[] modes={"DLSS 5 off","Neural only","Neural + 2×"};
   string[] hints={"Restore regular frame settings","Use only rendered frames","Use native frame generation"};
   for(int i=0;i<3;i++){
    int k=i;bool chosen=modeIndex==i;
    string tip=i==2&&issuePair!=""?issuePair:hints[i];
    var b=Btn("neuralMode"+i,modes[i],Left+i*294,163,280,72,()=>{
     pic.SetNeural(k!=0,k==2);Save();
    },chosen?Deep:Panel,White,chosen?Mint:Line,tip);
    b.IsEnabled=i==0?edit&&plan.KeepDlss:enabled&&(i!=2||issuePair=="");
    var c=Inside(b);
    Text(modes[i],15,8,220,17,chosen?Mint:White,true,"",c);
    if(chosen)IconAt("\uE73E",237,13,19,Mint,c);
    Text(hints[i],15,37,255,13,Soft,false,"",c);
    AutomationProperties.SetName(b,modes[i]+(chosen?", selected":""));
   }
   NeuralRow("style","Style","Natural preserves scene lighting",245,NeuralLook.Styles,look.Style,v=>look.Style=v,enabled);
   NeuralRow("strength","Strength","Blend with the original image",295,NeuralLook.Strengths,look.Strength,v=>look.Strength=v,enabled);
   NeuralRow("detail","Surface detail","Fine texture contrast",345,NeuralLook.Amounts,look.Detail,v=>look.Detail=v,enabled);
   NeuralRow("tone","Local tone","Contrast in shadows and highlights",395,NeuralLook.Amounts,look.Tone,v=>look.Tone=v,enabled);
   NeuralRow("skin","Skin detail","Auto follows the model",445,NeuralLook.Skins,look.Skin,v=>look.Skin=v,enabled);
   Text("Model",Left+2,501,145,16,White,true);
   Text("B is lighter on the GPU",Left+2,524,240,13,Soft);
   for(int i=0;i<3;i++){
    string model=NeuralLook.Presets[i];bool selected=look.Preset==model;
    var b=Btn("model"+i,i==0?"Auto":model.ToUpperInvariant(),502+98*i,502,90,39,()=>{look.Preset=model;Save();},
     selected?Deep:Panel,selected?Mint:White,selected?Mint:Line);
    b.IsEnabled=enabled;
    AutomationProperties.SetName(b,"Neural model "+model+(selected?", selected":""));
   }
   Text("Auto mask",876,510,144,15,White,true);
   Switch("mask","Auto mask foreground and characters",1054,506,look.Mask=="on",()=>{look.Mask=look.Mask=="on"?"off":"on";Save();},enabled);
   Box(Left,557,868,53,"#131C2D",Line,10);
   Text("LAST LOG",255,563,303,11,Dim,true);
   Text(scanning?"Checking…":shaders.LastRun,255,579,309,13,Soft,true);
   Text("Neural   ·   "+(scanning?"…":shaders.NeuralState),565,572,296,14,
    shaders.NeuralState=="Evaluated"?Mint:shaders.NeuralState=="Unconfirmed"?Soft:Gold,true);
   Text("FG   ·   "+(scanning?"…":shaders.GenerationState),866,572,221,14,Soft,true).TextAlignment=TextAlignment.Right;
  }
 }
}

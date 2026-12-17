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


  // The updater is maintenance-only. Returning from it can unlock Play,
  // but can never start a game on its own.
  readonly HashSet<string> notified=new HashSet<string>();
  string noticeText="";
  bool popup;
  bool checkingPlay,updateDraw;
  int editSerial;
  DateTime nextReleaseCheck=DateTime.UtcNow.AddMinutes(30);

  int[] PendingUpdates(){
   return Enumerable.Range(0,3).Where(i=>Integrations.Read(i).RequiresUpdate).ToArray();
  }
  void OpenUpdates(int id){
   ClearNotification();updateTab=id;Go(8);
  }
  void ViewUpdates(){
   var ids=PendingUpdates();
   OpenUpdates(ids.Length==0||ids.Contains(opt.Launcher)?opt.Launcher:ids[0]);
  }
  void ClearNotification(){noticeText="";popup=false;}
  void Later(){ClearNotification();Draw();}
  void NotifyReleases(){
   if(demo||!opt.CheckOfficial||Sync.InGame()||Sync.Armed())return;
   var changed=PendingUpdates().Where(i=>notified.Add(i+"/"+Integrations.Read(i).Latest)).ToArray();
   if(changed.Length==0)return;
   noticeText=String.Join("    /    ",changed.Select(i=>names[i]+" "+Integrations.Read(i).Latest));
   updateDraw=true;
  }
  void DrawNotice(){
   popup=false;
   if(noticeText==""||!demo&&(startCover!=null||dialog||!IsActive||WindowState==WindowState.Minimized||Sync.InGame()||Sync.Armed()))return;
   popup=true;
   foreach(var control in ui.Children.OfType<Button>())control.IsEnabled=false;
   int x=(logicalWidth-592)/2;
   At(new Canvas{Background=B("#C0080A19")},0,0,logicalWidth,752);
   Box(x+8,238,592,286,"#090B1D");Box(x,230,592,286,panel,3,accent);
   Box(x+3,233,586,6,accent);
   Img("K.png",x+28,259,54,54);Pixel("LAUNCHER UPDATES",x+100,270,3,fg);
   Label("GTA K MODE    /    RELEASE CENTER",x+101,300,12,mint,true);
   Wrap(noticeText,x+32,338,528,17);
   Wrap(Integrations.Installing?"Installing verified updates. Play unlocks when the selected launcher is ready.":"Review the changes before playing. Your game will stay closed.",x+32,393,528,14);
   Btn("Dismiss",x+32,448,153,41,Later,dim,fg);
   var review=Btn("Review updates   →",x+313,448,247,41,ViewUpdates,accent,ink,15);
   if(!demo)review.Focus();
  }
  void RefreshBadges(){
   if(dialog||startCover!=null||Mouse.Captured!=null||WindowState==WindowState.Minimized){updateDraw=true;return;}
   updateDraw=false;Draw();
  }
  void UpdateClock(){
   if(popup&&(Sync.InGame()||Sync.Armed())){ClearNotification();updateDraw=true;}
   if(!popup&&noticeText!=""&&IsActive&&startCover==null)updateDraw=true;
   if(DateTime.UtcNow>=nextReleaseCheck&&!Sync.InGame()&&!checkingPlay&&!dialog){
    nextReleaseCheck=DateTime.UtcNow.AddMinutes(30);CheckOfficial(false);
   }
   if(updateDraw&&!dialog&&startCover==null&&WindowState!=WindowState.Minimized)RefreshBadges();
  }
  void ShowRequired(int id){
   var e=Integrations.Read(id);
   if(!e.RequiresUpdate){OpenUpdates(id);return;}
   ClearNotification();updateTab=id;page=8;
   Note("Please update "+e.Name+" to "+e.Latest+" before playing.");
  }
  void StartWhenReady(){
   if(Integrations.Installing){ViewUpdates();return;}
   if(Sync.Armed()&&!ActiveRun()){Note("Waiting for gameplay   /   Restore now cancels detection");return;}
   int id=opt.Launcher;
   if(ActiveRun()){Go(10);return;}
   if(Sync.InGame()){Warn("A game or restore is still active. Wait for it to finish before playing.");return;}
   if(!Sync.Ready(id)){OpenUpdates(id);return;}
   var e=Integrations.Read(id);
   if(e.RequiresUpdate){ShowRequired(id);return;}
   if(checkingPlay||e.Busy||updateBusy&&e.NeedsCheck){
    Note("Checking launchers   /   Select Play when ready");return;
   }
   if(!opt.CheckOfficial||!e.NeedsCheck){FinishCheck(id);return;}
   int serial=editSerial,from=page;
   checkingPlay=true;
   Note("Checking "+names[id]+" before play…");
   Integrations.CheckBeforePlay(id,()=>ReturnFromWorker(()=>{
    checkingPlay=false;
    try{
     NotifyReleases();
     if(serial!=editSerial||id!=opt.Launcher||from!=page||dialog||!IsActive||WindowState==WindowState.Minimized||Sync.InGame()){
      toast="";RefreshBadges();return;
     }
     FinishCheck(id);
    }catch(Exception ex){Warn(ex.Message);}
   }));
  }
  void FinishCheck(int id){
   var entry=Integrations.Read(id);
   toast="";
   if(entry.RequiresUpdate){ShowRequired(id);return;}
   if(entry.Busy){Note("Please wait for the launcher check to finish");return;}
   if(opt.CheckOfficial&&!entry.Confirmed){
    if(!Ask("Could not confirm the latest "+names[id]+" version.\n\n"+entry.Hint+"\n\nPlay with the installed version anyway?")){
     OpenUpdates(id);return;
    }
   }
   Save(Target(),true);
  }
 }
}

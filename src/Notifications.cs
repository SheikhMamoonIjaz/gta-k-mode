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
  System.Windows.Forms.NotifyIcon alert;
  System.Drawing.Icon alertIcon;
  DispatcherTimer hideAlert;
  bool checkingPlay,updateDraw;
  int editSerial;
  DateTime nextReleaseCheck=DateTime.UtcNow.AddMinutes(30);

  int[] PendingUpdates(){
   return Enumerable.Range(0,3).Where(i=>Integrations.Read(i).RequiresUpdate).ToArray();
  }
  void OpenUpdates(int id){
   updateTab=id;Go(8);
  }
  void ViewUpdates(){
   var ids=PendingUpdates();
   OpenUpdates(ids.Length==0||ids.Contains(opt.Launcher)?opt.Launcher:ids[0]);
  }
  void ClearNotification(){
   if(hideAlert!=null){hideAlert.Stop();hideAlert=null;}
   if(alert!=null){alert.Visible=false;alert.Dispose();alert=null;}
   if(alertIcon!=null){alertIcon.Dispose();alertIcon=null;}
  }
  void NotifyReleases(){
   if(demo||!opt.CheckOfficial||Sync.InGame())return;
   var changed=PendingUpdates().Where(i=>notified.Add(i+"/"+Integrations.Read(i).Latest)).ToArray();
   if(changed.Length==0)return;
   string versions=String.Join(", ",changed.Select(i=>names[i]+" "+Integrations.Read(i).Latest));
   try{
    ClearNotification();
    alertIcon=new System.Drawing.Icon(assets+"K.ico");
    alert=new System.Windows.Forms.NotifyIcon{Icon=alertIcon,Text="GTA K Mode updates",Visible=true};
    Action open=()=>ReturnFromWorker(()=>{
     if(dialog||Sync.InGame())return;
     if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
     Activate();OpenUpdates(changed[0]);ClearNotification();
    });
    alert.BalloonTipClicked+=(s,e)=>open();
    alert.DoubleClick+=(s,e)=>open();
    alert.ShowBalloonTip(12000,"GTA K Mode  •  Update available",versions+". Please update before playing. Click to review.",System.Windows.Forms.ToolTipIcon.Info);
    hideAlert=new DispatcherTimer{Interval=TimeSpan.FromSeconds(40)};
    hideAlert.Tick+=(s,e)=>ClearNotification();hideAlert.Start();
   }catch{ClearNotification();} // The in-app notice works without notification area support.
  }
  void RefreshBadges(){
   if(dialog||startCover!=null||Mouse.Captured!=null||WindowState==WindowState.Minimized){updateDraw=true;return;}
   updateDraw=false;Draw();
  }
  void UpdateClock(){
   if(DateTime.UtcNow>=nextReleaseCheck&&!Sync.InGame()&&!checkingPlay&&!dialog){
    nextReleaseCheck=DateTime.UtcNow.AddMinutes(30);CheckOfficial(false);
   }
   if(updateDraw&&!dialog&&startCover==null&&WindowState!=WindowState.Minimized)RefreshBadges();
  }
  void ShowRequired(int id){
   var e=Integrations.Read(id);
   if(!e.RequiresUpdate){OpenUpdates(id);return;}
   updateTab=id;page=8;
   Note("Please update "+e.Name+" to "+e.Latest+" before playing.");
  }
  void StartWhenReady(){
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

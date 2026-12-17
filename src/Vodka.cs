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
using System.Net;
using System.Web.Script.Serialization;
namespace Coast {
 internal static class Official {
  public static string VersionOfLauncher(){return Integrations.Current(0);}
  public static ProcessStartInfo Request(bool play){
   var exe=Sync.Targets[0];
   if(!File.Exists(exe))throw new FileNotFoundException("VODKA launcher is missing. Check your installation.");
   return new ProcessStartInfo(exe,play?"--play":""){WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false};
  }
  public static void CheckGame(){
   var config=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(Sync.Files[0]));
   var paths=(Dictionary<string,object>)config["paths"];
   string runtime=Path.GetFullPath((string)paths["larpExe"]), game=Path.GetFullPath((string)paths["gameDir"]);
   if(!String.Equals(runtime,Path.Combine(Sync.V,"vodka.exe"),StringComparison.OrdinalIgnoreCase)||!File.Exists(runtime))
    throw new IOException("Check the runtime path in VODKA. This installation needs vodka.exe in its own folder.");
   if(!String.Equals(game.TrimEnd('\\'),Integrations.GameDir,StringComparison.OrdinalIgnoreCase)||!File.Exists(Path.Combine(game,"game_scarlett_master.exe")))
    throw new IOException("The game folder differs from the folder monitored by GTA K Mode. Check VODKA’s game path.");
   if(!String.Equals(Path.GetFullPath((string)paths["dataDir"]).TrimEnd('\\'),Integrations.VData,StringComparison.OrdinalIgnoreCase)||!File.Exists(Sync.Files[1]))
    throw new IOException("VODKA’s data path changed. Check the picture settings folder before playing.");
  }
  static int CopySaves(string source,string dest){
   if((File.GetAttributes(source)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked save folders cannot be backed up.");
   Directory.CreateDirectory(dest);int count=0;
   foreach(string f in Directory.GetFiles(source)){
    if((File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked files are skipped for safety.");
    string target=Path.Combine(dest,Path.GetFileName(f));File.Copy(f,target,false);
    using(var sha=System.Security.Cryptography.SHA256.Create())using(var input=File.OpenRead(f))using(var copy=File.OpenRead(target)){
     if(!sha.ComputeHash(input).SequenceEqual(sha.ComputeHash(copy)))throw new IOException("A save changed during backup. Try again after closing the game.");
    }
    count++;
   }
   foreach(string folder in Directory.GetDirectories(source))count+=CopySaves(folder,Path.Combine(dest,Path.GetFileName(folder)));
   return count;
  }
  public static string BackupSaves(string source,string directory){
   if(!Directory.Exists(source))throw new IOException("No VODKA save folder was found.");
   var folder=Path.Combine(directory,DateTime.Now.ToString("yyyy-MM-dd HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,4));
   int count=CopySaves(source,folder+".incomplete");
   if(count==0)throw new IOException("No saves found.");
   // Windows can briefly keep a handle on the newly verified directory.
   // Retry only the rename. Never merge into an existing backup.
   for(int attempt=0;;attempt++){
    try{Directory.Move(folder+".incomplete",folder);return folder;}
    catch(IOException){if(attempt>=5||Directory.Exists(folder))throw;}
    catch(UnauthorizedAccessException){if(attempt>=5||Directory.Exists(folder))throw;}
    Thread.Sleep(80*(attempt+1));
   }
  }
  public static void Verify(){
   string temp=Path.Combine(Sync.Root,"KMode","QA","sample-saves");
   Directory.CreateDirectory(Path.Combine(temp,"player"));File.WriteAllText(Path.Combine(temp,"player","sample.dat"),"test save");
   var test=BackupSaves(temp,Path.Combine(Sync.Root,"KMode","QA","test-backups"));
   if(File.ReadAllText(Path.Combine(test,"player","sample.dat"))!="test save")throw new IOException("Backup test failed.");
   if(!Sync.Ready(0))return;CheckGame();var play=Request(true);var setup=Request(false);
   if(play.Arguments!="--play"||setup.Arguments!=""||play.FileName!=setup.FileName||play.WorkingDirectory!=Sync.V||play.UseShellExecute)throw new Exception("Quick Play validation failed.");
   File.WriteAllLines(Sync.Root+@"KMode\QA\QuickPlay.txt",new[]{"Validated without starting the game.",VersionOfLauncher(),play.FileName+" "+play.Arguments,"Management uses the plain executable.","Configured game, settings and runtime paths exist."});
  }
 }
 public partial class Hub {
  void TryLighter(){
   var p=opt.Current;int distance=Lower(Sync.DistanceSteps,p.Distance,30),crowd=Lower(Sync.DensitySteps,p.Crowd,25),traffic=Lower(Sync.DensitySteps,p.Traffic,25);
   if(distance==p.Distance&&crowd==p.Crowd&&traffic==p.Traffic){Warn("City settings are already light. Try reducing texture detail or turning off ray tracing in Graphics.");return;}
   if(!Ask("Try lighter city settings for "+small[opt.Screen]+"?\n\nDraw distance  "+distance+"%\nCrowds  "+crowd+"%   /   Traffic  "+traffic+"%\n\nKeeps native resolution and your current frame settings. Review the changes before saving."))return;
   opt.Launcher=0;p.Distance=distance;p.Crowd=crowd;p.Traffic=traffic;p.Preset="Custom";
   dirty=true;Go(2);Note("City test ready   /   Review before saving");
  }
  void SaveCopy(){
   if(Sync.InGame()||Sync.Running(Sync.Targets[0]))throw new IOException("Close VODKA and the game before making a save backup.");
   string folder=Official.BackupSaves(Path.Combine(Integrations.VData,@"7952987A\saves"),Path.Combine(assets,"Save backups"));
   Note("Game saves copied and verified");ShowFolder(folder);
  }

  int updateTab;
  bool updateBusy;
  string appVersions="";
  string InstalledList(){return String.Join("/",Enumerable.Range(0,3).Select(Integrations.Current));}
  bool Upgrade{get{return Enumerable.Range(0,3).Any(i=>Integrations.Read(i).Update);}}
  string LauncherLine(int i){
   var item=Integrations.Read(i);return !item.Found?"Set up in Updates":(item.Installed==""?"Local":"v"+item.Installed)+"  ·  "+(item.Update?"Update ready":i==0?"Quick Play":i==1?(opt.Runner==Sync.Community?"CNF Quick Play":"Open app"):"Play directly");
  }
  void ReturnFromWorker(Action a){
   if(!Dispatcher.HasShutdownStarted)try{Dispatcher.BeginInvoke(new Action(()=>{if(IsLoaded)a();}));}catch{}
  }
  void RefreshAppVersions(){
   var ver=InstalledList();
   if(ver!=appVersions){
    bool finished=Enumerable.Range(0,3).Any(i=>{var e=Integrations.Read(i);return e.Installed!=""&&e.Installed==e.Latest&&appVersions.Split('/').ElementAtOrDefault(i)!=e.Installed;});
    appVersions=ver;if(finished)toast="Launcher updated   /   Ready to play";
    RefreshBadges();CheckOfficial(false);
   }
  }
  void CheckOfficial(bool force){
   if(demo||Sync.Armed()||Integrations.Installing||updateBusy||checkingPlay||(!force&&!opt.CheckOfficial)||Sync.InGame())return;
   updateBusy=true;
   Integrations.CheckAll(force,()=>ReturnFromWorker(()=>{
    updateBusy=false;if(toast.StartsWith("Checking launchers"))toast="";
    NotifyReleases();
    if(opt.AutoInstall&&installSaved)NextInstall(0);
    else if(opt.AutoStage&&!Sync.InGame())for(int i=0;i<3;i++){
     var e=Integrations.Read(i);if(e.Update&&e.CanStage&&!e.Staged&&!e.Busy)StartStage(i);
    }
    RefreshBadges();
   }));
   if(force&&page==8)Draw();
  }
  bool installSaved;
  void NextInstall(int start){
   if(!opt.AutoInstall||!installSaved||!opt.CheckOfficial||Sync.InGame()||Sync.Armed()||Integrations.Installing||checkingPlay)return;
   for(int i=start;i<2;i++){
    var e=Integrations.Read(i);
    if(!e.Update||!e.CanStage||e.Busy)continue;
    InstallOne(i,true);return;
   }
  }
  void InstallOne(int i,bool next){
   if(Integrations.Installing)return;
   Integrations.InstallUpdate(i,result=>ReturnFromWorker(()=>{
    appVersions=InstalledList();
    toast=result==""?names[i]+" "+Integrations.Current(i)+" installed":names[i]+"   /   "+result;
    if(next)NextInstall(i+1);
    if(noticeText!=""&&!Integrations.Installing&&PendingUpdates().Length==0)noticeText="Installed   /   "+noticeText;
    RefreshBadges();
   }));
   RefreshBadges();
  }
  void UpdateOrOpen(int id){
   if(Integrations.Read(id).CanStage)InstallOne(id,false);else Manage(id);
  }
  string stageProgress="";
  void UpdateProgress(){
   if(page!=8||dialog||Mouse.Captured!=null)return;
   var item=Integrations.Read(updateTab);
   string state=item.Status+"|"+item.StageStatus;
   if(state!=stageProgress){stageProgress=state;Draw();}
  }
  void StartStage(int i){
   if(Sync.InGame())throw new IOException("Downloads pause during gameplay.");
   Integrations.Stage(i,()=>ReturnFromWorker(()=>{RefreshBadges();}));
  }
  void SelectDir(int i){
   if(Sync.InGame())throw new IOException("Wait until gameplay has finished to change a folder.");
   using(var dlg=new System.Windows.Forms.FolderBrowserDialog{Description="Choose the "+names[i]+" installation folder",ShowNewFolderButton=false}){
    var p=Integrations.Read(i);if(p.Found)dlg.SelectedPath=p.Folder;
    dialog=true;try{if(dlg.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;}finally{dialog=false;}
    Integrations.SetFolder(i,dlg.SelectedPath);stamp=Sync.Fingerprint();
    Note(names[i]+" folder saved");
   }
  }
  void InstallNew(int i){
   if(!Ask("Install "+names[i]+" in the GTA K Mode apps folder? This will verify the archive again. You can open the launcher afterwards to set its game folder."))return;
   Integrations.FirstInstall(i,result=>ReturnFromWorker(()=>{
    if(result==""){stamp=Sync.Fingerprint();Note("Installed   /   Open the launcher to finish setup");}
    else {Draw();Warn(result);}
   }));Draw();
  }
  void Manage(int i){
   if(dirty&&!Ask("Open maintenance using the last saved settings? Changes in this window will stay here."))return;
   Integrations.Open(i);Note("Opened "+names[i]+" maintenance");
  }
  void VPage(){
   var focus=Integrations.Read(updateTab);
   Start("UPDATES",focus.RequiresUpdate?"Please update "+focus.Name+" to "+focus.Latest+" first. Return here after installation to play.":"Connect each launcher and check its official release channel.");
   Btn(updateBusy||checkingPlay?"Checking…":"Check all",881,82,147,39,()=>CheckOfficial(true),dim,accent).IsEnabled=!updateBusy&&!checkingPlay&&!Sync.InGame();
   Tabs(230,159,803,names.Select((n,j)=>Integrations.Read(j).RequiresUpdate?n+"  ↑":n).ToArray(),updateTab,i=>{updateTab=i;Draw();});
   int id=updateTab;var e=Integrations.Read(id);
   Box(230,211,798,149,panel,2,edge);
   Cap("INSTALLED",250,229);Cap("RELEASE",409,229);Cap("CHANNEL",568,229);
   string current=e.Installed==""?(e.Found?"Local":"Missing"):"v"+e.Installed;
   Label(current,250,252,18,fg,true);Label(e.Latest==""?"Unknown":"v"+e.Latest,409,252,18,fg,true);
   var status=Label(e.Status,568,252,16,e.Update||!e.Confirmed?gold:mint,true,235);status.TextTrimming=TextTrimming.CharacterEllipsis;status.ToolTip=e.Hint;
   var tip=Wrap(e.Staged||e.Busy||e.StageStatus.StartsWith("Update stopped")||e.StageStatus.StartsWith("Installed")||e.StageStatus.Contains("failed")||e.StageStatus.Contains("Paused")?e.StageStatus:e.Hint,250,292,535,13);tip.MaxHeight=56;tip.ToolTip=e.Hint;
   bool upgrade=e.Update&&e.CanStage;
   Btn(upgrade?"Install now":!e.Found&&e.Staged?"Install launcher":e.ActionLabel,799,227,206,37,()=>{if(upgrade)InstallOne(id,false);else if(!e.Found&&e.Staged)InstallNew(id);else Manage(id);},dim,accent).IsEnabled=!Integrations.Installing&&!e.Busy&&!Sync.InGame()&&!Sync.Armed();
   Btn("Release notes",799,270,206,35,()=>Process.Start(new ProcessStartInfo(e.ReleaseUrl){UseShellExecute=true}));
   var zip=Btn(e.Found&&!e.CanStage?"Open folder":e.Staged?"View download":"Download & verify",799,311,206,34,()=>{if(e.Found&&!e.CanStage){ShowFolder(e.Folder);}else if(e.Staged)ShowFolder(Path.GetDirectoryName(e.StagePath));else{StartStage(id);Draw();}});
   zip.IsEnabled=(e.Found||e.CanStage)&&!e.Busy&&!Sync.InGame();zip.ToolTip=e.CanStage?"Save a verified publisher archive.":"See the installed launcher files.";
   var path=Label(e.Found?(demo?"Connected to "+e.Name:e.Folder):e.CanStage?"Choose an existing folder or download a new copy.":"No installation found. Choose a folder to connect.",231,382,14,muted,false,462);
   path.TextTrimming=TextTrimming.CharacterEllipsis;path.ToolTip=e.Folder;
   Btn("Find apps",704,372,136,38,()=>{if(Sync.InGame()||Sync.Armed()||Integrations.Installing)throw new IOException("Finish gameplay and updates first.");Integrations.Scan();stamp=Sync.Fingerprint();Note("Launcher locations refreshed");});
   Btn("Choose folder",850,372,178,38,()=>SelectDir(id),dim,fg);
   Toggle("Update notifications","At startup, every 30 min and before play",230,428,385,opt.CheckOfficial,b=>{opt.CheckOfficial=b;if(b)CheckOfficial(false);else{opt.AutoStage=opt.AutoInstall=false;ClearNotification();}});
   Toggle("Install updates automatically","VODKA and Americas while the hub is open",646,428,382,opt.AutoInstall,b=>{opt.AutoInstall=b;opt.AutoStage=false;if(b)opt.CheckOfficial=true;});
   if(id==0){
    Toggle("Back up saves on play","Copy changed VODKA saves before launch",230,492,385,opt.AutoBackup,b=>opt.AutoBackup=b);
    Btn("Back up game saves",650,501,180,38,SaveCopy,dim,fg).IsEnabled=e.Found;
    Btn("View save copies",842,501,186,38,()=>{Directory.CreateDirectory(assets+"Save backups");ShowFolder(assets+"Save backups");});
   }else if(id==1){
    Toggle("Americas auto update","Use its own updater on the next start",230,492,385,opt.AutoUpdate,b=>opt.AutoUpdate=b);
    Wrap(e.ActiveAutoUpdate!=opt.AutoUpdate?"Save and sync to apply this choice to Americas.":e.ActiveAutoUpdate?"Enabled in Project Americas.":"Use the update button inside Americas.",647,507,374);
   }else Wrap("LarpCity needs an official release package. An unavailable feed leaves your installed build in place.",230,506,774);
   Rule(230,564,798);
   Wrap(id==2?"LarpCity is checked alongside the other launchers. Use the publisher’s release page for installation. Never install a package from an unknown mirror.":"Save to enable automatic installs. Updates are verified, backed up and applied before play. Close the launcher first. Personal settings, saves and game files stay in place.",230,581,788,13);
   if(id<2)Btn("Launcher backups   →",230,622,205,32,()=>{Directory.CreateDirectory(Integrations.Backups);ShowFolder(Integrations.Backups);},dim,mint);
  }
  void BackupBeforePlay(){
   if(opt.Launcher!=0||!opt.AutoBackup||demo||Sync.InGame())return;
   string saves=Path.Combine(Integrations.VData,@"7952987A\saves");
   if(!Directory.Exists(saves))return;
   string location=assets+"Save backups";var key=Path.Combine(location,"last-auto.txt");
   string mark=SaveMark(saves);
   if(mark==""||File.Exists(key)&&File.ReadAllText(key)==mark&&Directory.GetDirectories(location).Any(d=>!d.EndsWith(".incomplete")))return;
   Official.BackupSaves(saves,location);
   File.WriteAllText(key,mark);
  }
  static string SaveMark(string path){
   if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Check the save folder link.");
   string result="";
   foreach(string f in Directory.GetFiles(path).OrderBy(s=>s)){
    FileInfo item=new FileInfo(f);result+=item.Name+"|"+item.Length+"|"+item.LastWriteTimeUtc.Ticks+"\n";
   }
   foreach(string folder in Directory.GetDirectories(path).OrderBy(s=>s))result+=SaveMark(folder);
   return result;
  }
 }
}

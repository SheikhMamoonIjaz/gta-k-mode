using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;

namespace Coast {
 internal static class Setup {
  static readonly string[] Payload={"GTA K Mode.exe","KMonitor.exe","Read me.txt","CREDITS.md","LICENSE",
   @"KMode\K.ico",@"KMode\K.png",@"KMode\Sun.png",@"KMode\Moon.png",@"KMode\Features.txt"};
  static readonly string Source=AppDomain.CurrentDomain.BaseDirectory;
  static readonly string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  static readonly string Desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
  static readonly string Start=Environment.GetFolderPath(Environment.SpecialFolder.Startup);
  static readonly string App="GTA K Mode.exe";
  static bool Active(string name){
   try{using(var m=Mutex.OpenExisting(@"Local\"+name))return true;}catch(WaitHandleCannotBeOpenedException){return false;}
  }
  static void Link(dynamic shell,string name,string dest,string args){
   string path=Path.Combine(Desktop,name+".lnk");
   dynamic link=shell.CreateShortcut(path);
   if(File.Exists(path)){
    string old=link.TargetPath;
    if(!String.Equals(Path.GetDirectoryName(old),dest,StringComparison.OrdinalIgnoreCase)&&
     !((string)link.Arguments).Contains(Path.Combine(dest,"GameMode.ps1")))throw new IOException("Please rename the existing "+name+" shortcut first.");
   }
   link.TargetPath=Path.Combine(dest,args==""||args=="--desk"?App:"KMonitor.exe");
   link.WorkingDirectory=dest;link.Arguments=args;
   link.IconLocation=Path.Combine(dest,@"KMode\K.ico")+",0";
   link.WindowStyle=1;link.Description=name;link.Save();
  }
  static void RetireWatcher(dynamic shell,string dest,string backup){
   string old=Path.Combine(dest,"GameMode.ps1");
   if(!File.Exists(old))return;
   string startup=Path.Combine(Start,"VODKA Game Mode.lnk");
   if(File.Exists(startup)){
    dynamic link=shell.CreateShortcut(startup);
    string args=link.Arguments;
    if(args.IndexOf("\""+old+"\"",StringComparison.OrdinalIgnoreCase)>=0&&args.EndsWith("-Action Watch",StringComparison.OrdinalIgnoreCase)){
     Directory.CreateDirectory(backup);File.Copy(startup,Path.Combine(backup,"VODKA Game Mode.lnk"));File.Delete(startup);
    }
   }
   if(!Active("VODKA_GameMode_Watcher_v1"))return;
   string flag=Path.Combine(dest,"disabled.flag");bool ours=!File.Exists(flag);
   if(ours)using(File.Open(flag,FileMode.CreateNew)){}
   try{
    for(int i=0;i<60&&Active("VODKA_GameMode_Watcher_v1");i++)Thread.Sleep(250);
    if(Active("VODKA_GameMode_Watcher_v1"))throw new IOException("The old session is still running. Retry after signing out.");
   }finally{if(ours)File.Delete(flag);}
  }
  static void Check(string dest){
   if(Active("GTA.K.Mode.Desk")||Active("GTA.K.Mode.Interface")||Active("GTAKMode.NativeSession.v32")||Active("GTAKMode.LauncherUpdates")||
      File.Exists(Path.Combine(dest,"restore.json"))||File.Exists(Path.Combine(dest,@"KMode\cleanup.json")))
    throw new IOException("Finish any active game, use Restore now if needed, then close GTA K Mode before setup.");
  }
  static string Install(){
   string dest=Path.Combine(Local,"GTA-K-Mode"),old=Path.Combine(Local,"VODKA-GameMode");
   if(!File.Exists(Path.Combine(dest,App))&&File.Exists(Path.Combine(old,App)))dest=old;
   if(String.Equals(Source.TrimEnd('\\'),dest,StringComparison.OrdinalIgnoreCase))throw new IOException("Run setup in the extracted release folder.");
   Check(dest);
   var files=new Dictionary<string,string>();
   foreach(string item in Payload){
    string file=Path.Combine(Source,item);
    if(!File.Exists(file)||new FileInfo(file).Length==0)throw new IOException("Extract the entire ZIP before setup. Missing "+item);
    files.Add(item,file);
   }
   var version=typeof(Setup).Assembly.GetName().Version;
   foreach(string exe in new[]{App,"KMonitor.exe"})
    if(System.Reflection.AssemblyName.GetAssemblyName(files[exe]).Version!=version)throw new IOException("Mixed application versions. Extract the ZIP in a new folder.");
   string backup=Path.Combine(dest,@"Backups\Setup-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff"));
   dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   RetireWatcher(shell,dest,backup+"-startup");
   foreach(string script in new[]{"GameMode.ps1","Cleanup.ps1"})
    if(File.Exists(Path.Combine(dest,script))&&File.Exists(Path.Combine(dest,App)))files.Add(script,null);
   FileBatch.Apply(dest,backup,files,()=>Check(dest),()=>{
    Link(shell,"GTA K Mode",dest,"");
    Link(shell,"GTA 6 Game Mode",dest,"--desk");
    Link(shell,"Restore Wi-Fi and Apps",dest,"--memory Restore");
   });
   return dest;
  }
  [STAThread] public static int Main(string[] args){
   bool quiet=args.Length==1&&args[0]=="--install-only";
   if(!quiet&&args.Length!=0)return 2;
   try{
    bool first;using(var l=new Mutex(true,@"Local\GTAKMode.Setup",out first)){
     if(!first)return 3;
     string dest=Install();
     if(!quiet)Process.Start(new ProcessStartInfo(Path.Combine(dest,App)){UseShellExecute=false,WorkingDirectory=dest});
    }
    return 0;
   }catch(Exception ex){
    if(!quiet)MessageBox.Show(ex.Message,"GTA K Mode setup");
    else try{File.WriteAllText(Path.Combine(Source,"setup-error.log"),ex.ToString());}catch{}
    return 1;
   }
  }
 }
}

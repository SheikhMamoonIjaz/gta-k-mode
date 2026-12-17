using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Threading;

namespace Coast {
 internal static partial class Integrations {
  static volatile bool installing;
  public static bool Installing{get{return installing;}}
  public static string Backups{get{return Path.Combine(Sync.Root,"KMode","Launcher backups");}}
  static bool Shader(string name){
   return Regex.IsMatch(name,@"^shader-replace\\(?:nvidia-od\\)?[0-9a-f]{16}\.(?:compute|pixel)\.(?:dxil|views|interface|cbvs|srvs|tsrvs|tuavs)$");
  }
  internal static bool Allowed(int i,string name){
   if(i==1)return name=="AmericasLauncher.exe"||name==@"Data\runners.json";
   return i==0&&(Shader(name)||new[]{"vodka-launcher.exe","vodka.exe","CHANGELOG.md","README.md","LICENSE",
    @"linux\setup.sh",@"linux\run.sh",@"linux\common.sh",@"linux\README.md",@"scripts\get-runtimes.ps1",
    @"licenses\D3D12MA-LICENSE.txt",@"licenses\D3D12MA-NOTICES.txt",@"licenses\VI-Ultrawide-CREDITS.txt"}.Contains(name));
  }
  static Dictionary<string,string> Inventory(int i,string source,string version){
   var files=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   foreach(var file in Directory.GetFiles(source,"*",SearchOption.AllDirectories)){
    string rel=file.Substring(source.Length+1);
    if(!Allowed(i,rel)||new FileInfo(file).Length==0)throw new InvalidDataException("New package layout. Use the publisher’s updater.");
    files.Add(rel,file);
   }
   if(i==0){
    var shaders=files.Keys.Where(Shader).ToArray();
    if(!files.ContainsKey("vodka.exe")||shaders.Length==0||shaders.Any(s=>!files.ContainsKey(Path.ChangeExtension(s,"dxil"))))
     throw new InvalidDataException("Incomplete shader pack.");
   }else if(i!=1||!files.ContainsKey(@"Data\runners.json"))throw new InvalidDataException("Incomplete launcher package.");
   var meta=FileVersionInfo.GetVersionInfo(files[i==0?"vodka-launcher.exe":"AmericasLauncher.exe"]);
   if(Regex.Match(meta.ProductVersion??meta.FileVersion??"",@"^\d+\.\d+\.\d+").Value!=version)
    throw new InvalidDataException("Launcher version does not match the release.");
   return files;
  }
  static void CheckIdle(int i,string folder,string oldVersion){
   if(Playing()||Sync.Armed())throw new OperationCanceledException();
   if(Locations[i]!=folder||Current(i)!=oldVersion)throw new IOException("The launcher changed. Check again.");
   if(Sync.Running(Sync.Targets[i]))throw new IOException("Close "+Names[i]+" and retry.");
  }
  static void Patch(int i,string folder,string oldVersion){
   CheckIdle(i,folder,oldVersion);
   StageCore(i);
   Catalog c;
   lock(Gate){c=Known[i];Progress[i]="Checking package…";}
   if(!Eligible(i,c)||Verified[i]!=Mark(c)||!Upgrade(oldVersion,Number(c.Tag)))throw new InvalidDataException("No verified upgrade.");
   string scratch=Path.Combine(Store,"unpack-"+Guid.NewGuid().ToString("N").Substring(0,12));
   try{
    string fresh;
    using(var input=File.Open(Dest(i,c),FileMode.Open,FileAccess.Read,FileShare.Read))
    using(var hash=SHA256.Create()){
     if(input.Length!=c.Bytes||!String.Equals(BitConverter.ToString(hash.ComputeHash(input)).Replace("-",""),c.Digest,StringComparison.OrdinalIgnoreCase))
      throw new InvalidDataException("Checksum mismatch.");
     input.Position=0;fresh=Unpack(i,input,scratch);
    }
    var files=Inventory(i,fresh,Number(c.Tag));
    if(i==0){
     // Retire only recognized release shaders. Keep mods, caches and user data.
     foreach(var dir in new[]{"shader-replace",@"shader-replace\nvidia-od"}){
      string path=FileBatch.Local(folder,dir);
      if(Directory.Exists(path))foreach(string file in Directory.GetFiles(path)){
       string rel=dir+"\\"+Path.GetFileName(file);
       if((Shader(rel)||rel==@"shader-replace\.shader-pack-version")&&!files.ContainsKey(rel))files.Add(rel,null);
      }
     }
    }
    var backup=Path.Combine(Backups,KeysForFolder[i]+"-"+oldVersion+"-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff"));
    lock(Gate){Progress[i]="Installing "+Number(c.Tag)+"…";}
    CheckIdle(i,folder,oldVersion);
    using(var guard=i==0?File.Open(FileBatch.Local(folder,".vodka-install.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None):null){
     FileBatch.Apply(folder,backup,files,()=>CheckIdle(i,folder,oldVersion),()=>{
      if(Current(i)!=Number(c.Tag))throw new IOException("Installed version check failed.");
     });
    }
   }finally{try{if(Directory.Exists(scratch))Directory.Delete(scratch,true);}catch{}}
  }
  public static void InstallUpdate(int i,Action<string> finished){
   Validate(i);var e=Read(i);
   lock(Gate){
    if(installing||i==2||!e.Update||!e.CanStage||Fetching[i]||Staging[i])throw new IOException("Check for an eligible launcher update first.");
    installing=Staging[i]=true;Progress[i]="Verifying release…";
   }
   ThreadPool.QueueUserWorkItem(_=>{
    string result="";
    try{
     bool owner;
     using(var gate=new Mutex(true,@"Local\GTAKMode.LauncherUpdates",out owner)){
      if(!owner)throw new IOException("An update is running.");
      Patch(i,e.Folder,e.Installed);
     }
    }catch(OperationCanceledException){result="Paused for gameplay.";}
     catch(Exception ex){result="Update stopped. "+ex.Message;}
    finally{
     lock(Gate){installing=Staging[i]=false;Progress[i]=result==""?"Installed "+Current(i):result;}
     try{finished(result);}catch{}
    }
   });
  }
  public static int ApplyUpdates(){
   using(var refresh=new ManualResetEvent(false)){
    CheckAll(true,()=>refresh.Set());
    if(!refresh.WaitOne(65000))return 4;
   }
   var lines=new List<string>();int errors=0;
   for(int i=0;i<3;i++){
    var e=Read(i);string message=e.Status;
    if(i<2&&e.Update&&e.CanStage){
     using(var wait=new ManualResetEvent(false)){
      InstallUpdate(i,error=>{message=error==""?"Installed "+Current(i):error;if(error!="")errors++;wait.Set();});
      wait.WaitOne();
     }
    }
    lines.Add(e.Name+"  "+e.Installed+"  "+message);
   }
   File.WriteAllLines(Path.Combine(Sync.Root,@"KMode\QA\Install.txt"),lines);
   return errors==0?0:1;
  }
 }
}

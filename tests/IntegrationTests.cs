// Compiled in isolation with src/Integrations.cs by IntegrationTests.ps1.
// The doubles don't run any executable or use the user's launcher files.
using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Collections.Generic;
using System.Threading;
using System.Reflection;
using System.Web.Script.Serialization;
namespace Coast {
 internal static class Sync {
  public static string Root=AppDomain.CurrentDomain.BaseDirectory;
  public static string V,L,A,America;
  public static string[] Targets{get{return new[]{Path.Combine(V,"vodka-launcher.exe"),Path.Combine(A,"AmericasLauncher.exe"),Path.Combine(L,"bin","launch.ps1")};}}
  public static bool Game;
  public static bool Armed(){return false;}
  public static bool InGame(){return Game;}
  public static bool Running(string file){return false;}
  public static void Put(string file,byte[] bytes){
   string full=Path.GetFullPath(file);
   if(!full.StartsWith(Root,StringComparison.OrdinalIgnoreCase))throw new Exception("A write escaped the test folder.");
   File.WriteAllBytes(full,bytes);
  }
  public static byte[] Bytes(string s,bool bom){return new UTF8Encoding(bom).GetBytes(s);}
 }
 internal static class IntegrationTests {
  static void Assert(bool ok,string name){if(!ok)throw new Exception("Failed: "+name);Console.WriteLine("Passed "+name);}
  static void Touch(string dir,string f,string value=""){
   string path=Path.Combine(dir,f);Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,value);
  }
  static object Call(string name,params object[] args){
   return typeof(Integrations).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,args);
  }
  static void Check(bool force){
   using(var wait=new ManualResetEvent(false)){
    Integrations.CheckAll(force,()=>wait.Set());
    Assert(wait.WaitOne(40000),"completion callback");
   }
  }
  static int Main(string[] args){
   string root=Sync.Root,v=Path.Combine(root,"fixtures","V"),a=Path.Combine(root,"fixtures","A"),l=Path.Combine(root,"fixtures","Larp"),g=Path.Combine(root,"fixtures","Game folder");
   Touch(v,"vodka-launcher.exe");Touch(v,"vodka.exe");
   Touch(a,"AmericasLauncher.exe");Touch(a,@"Data\runners.json","[]");Touch(a,"portable.txt");Touch(a,@"LauncherData\AmericasLauncher\config.json","{\"AutoUpdate\":true}");
   Touch(l,@"bin\larp.exe");Touch(l,@"bin\launch.ps1");Touch(l,"BUILD.txt","LarpCity v1.3.1 - Windows");
   Touch(g,"game_scarlett_master.exe");Directory.CreateDirectory(Path.Combine(v,"saves-root"));
   var json=new JavaScriptSerializer();
   Touch(v,"launcher-config.json",json.Serialize(new{paths=new{gameDir=g,dataDir=Path.Combine(v,"saves-root")}}));
   Touch(root,"paths.json",json.Serialize(new{V=v,A=a,L=l}));
   Integrations.Init();
   Assert(Sync.V==v&&Sync.A==a&&Sync.L==l&&Integrations.GameDir==g,"configured roots and actual game directory");
   Assert(Integrations.VData==Path.Combine(v,"saves-root")&&Integrations.VLog==Path.Combine(v,@"logs\launcher.log"),"VODKA config and log");
   Assert(Integrations.Current(2)=="1.3.1"&&Integrations.Read(2).Found,"LarpCity BUILD version");
   Assert(Integrations.Read(1).ActiveAutoUpdate&&Sync.America==Path.Combine(a,@"LauncherData\AmericasLauncher\config.json"),"portable Americas preferences");
   bool failed=false;
   try{Integrations.SetFolder(0,g);}catch(IOException){failed=true;}
   Assert(failed&&Sync.V==v,"invalid connections are refused");
   Integrations.SetFolder(2,Path.Combine(l,"bin"));Assert(Sync.L==l,"LarpCity bin folder");
   Sync.Game=true;Check(true);
   Assert(Integrations.Read(0).Latest==""&&!Integrations.Read(0).Busy,"busy session skips checks");
   Sync.Game=false;
   string digest=new string('a',64);
   string host="https://github.com/isaac-btw/AmericasLauncher/releases/",tag="v3.4.4",name="AmericasLauncher-v3.4.4-win-x64.zip";
   string row=json.Serialize(new{draft=false,prerelease=false,tag_name=tag,html_url=host+"tag/"+tag,assets=new[]{new{name=name,digest="sha256:"+digest,state="uploaded",size=22917,browser_download_url=host+"download/"+tag+"/"+name}}});
   var package=Call("Parse",1,row);Assert((bool)Call("Eligible",1,package),"digest metadata");
   var tampered=Call("Parse",1,row.Replace("sha256:","sha1:"));Assert(!(bool)Call("Eligible",1,tampered),"changed digest rejected");
   var other=Call("Parse",1,row.Replace("releases/download","other/download"));Assert(!(bool)Call("Eligible",1,other),"changed download URL rejected");
   Assert((bool)Call("Upgrade","2.9.0","2.10.0")&&!(bool)Call("Upgrade","0.7.6","0.7.6"),"correct semantic ordering");
   bool rejected=false;try{Call("Parse",1,row.Replace(tag,"../../bad"));}catch(TargetInvocationException){rejected=true;}
   Assert(rejected,"unexpected release tag rejected");
   string testFile=Path.Combine(root,"test.bin");File.WriteAllBytes(testFile,new byte[0]);
   Assert((bool)Call("VerifyFile",testFile,0L,"e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855")&&!(bool)Call("VerifyFile",testFile,0L,digest),"SHA-256 file checks");
   Call("Publish",1,package);Integrations.Init();
   Assert(Integrations.Read(1).Latest=="3.4.4","cache round trip");
   string lr="https://github.com/larpcity/larp/releases/";
   var fresh=Call("Parse",2,json.Serialize(new{draft=false,prerelease=false,tag_name="v1.4.0",html_url=lr+"tag/v1.4.0"}));
   Call("Publish",2,fresh);
   Assert(Integrations.Read(2).RequiresUpdate&&!Integrations.Read(2).NeedsCheck,"new stable release blocks play");
   Assert(!Integrations.Read(0).RequiresUpdate,"other launchers still playable");
   Touch(l,"BUILD.txt","LarpCity v1.4.0 - Windows");
   Assert(!Integrations.Read(2).RequiresUpdate&&Integrations.Read(2).Confirmed,"installed update unlocks play");
   Touch(l,"BUILD.txt","LarpCity v1.4.0-rc.2 - Windows");
   Assert(Integrations.Read(2).RequiresUpdate,"stable upgrade from RC");
   fresh.GetType().GetField("At").SetValue(fresh,DateTime.UtcNow.AddMinutes(-8).Ticks);
   Assert(Integrations.Read(2).NeedsCheck,"recheck before play");
   fresh.GetType().GetField("At").SetValue(fresh,DateTime.UtcNow.AddHours(-2).Ticks);
   Assert(!Integrations.Read(2).RequiresUpdate&&!Integrations.Read(2).Confirmed,"stale cache cannot block play");
   Call("Publish",2,Call("Failed",fresh,new IOException()));
   Assert(!Integrations.Read(2).RequiresUpdate&&!Integrations.Read(2).Confirmed&&Integrations.Read(2).Latest=="1.4.0","failed feed keeps history without false alert");
   Touch(l,"BUILD.txt","LarpCity v1.3.1 - Windows");
   foreach(string entryName in new[]{"AmericasLauncher.exe","../outside.txt","Data/../../outside.txt","C:/escape","COM1.exe"}){
    using(var zip=new MemoryStream()){
     using(var archive=new ZipArchive(zip,ZipArchiveMode.Create,true)){
      archive.CreateEntry(entryName);
      archive.CreateEntry("Data/runners.json");
     }
     zip.Position=0;
     string dir=Path.Combine(root,"install-"+Guid.NewGuid().ToString("N"));
     bool ok=false;
     try{ok=(string)Call("Unpack",1,zip,dir)==dir;}
     catch(TargetInvocationException ex){if(!(ex.InnerException is InvalidDataException))throw;}
     Assert(ok==(entryName=="AmericasLauncher.exe")&&!File.Exists(Path.Combine(root,"outside.txt")),"archive check "+entryName);
    }
   }
   Assert(Integrations.Allowed(0,@"shader-replace\nvidia-od\0123456789abcdef.compute.dxil")&&
    !Integrations.Allowed(0,@"shader-replace\extra.exe")&&!Integrations.Allowed(0,@"data\save")&&
    !Integrations.Allowed(1,@"Data\config.json")&&!Integrations.Allowed(2,"larp.exe"),"strict update file list");
   var batch=new Dictionary<string,string>{{"old",Path.Combine(a,"AmericasLauncher.exe")},{"new",Path.Combine(a,@"Data\runners.json")},{"obsolete",null}};
   Touch(a,"old","prior");Touch(a,"obsolete","prior shader");
   bool rolled=false;
   try{FileBatch.Apply(a,Path.Combine(root,"backup-failed"),batch,()=>{},()=>{throw new IOException("test");});}
   catch(IOException ex){rolled=ex.Message=="test";}
   Assert(rolled&&!File.Exists(Path.Combine(a,"new"))&&File.ReadAllText(Path.Combine(a,"old"))=="prior"&&File.ReadAllText(Path.Combine(a,"obsolete"))=="prior shader","rollback on failed version verification");
   FileBatch.Apply(a,Path.Combine(root,"backup-ok"),batch,()=>{},()=>{});
   Assert(File.Exists(Path.Combine(a,"new"))&&!File.Exists(Path.Combine(a,"obsolete"))&&File.Exists(Path.Combine(root,@"backup-ok\complete.txt")),"verified file replacement and backup");
   bool escaped=false;try{FileBatch.Local(a,@"..\escape");}catch(IOException){escaped=true;}
   Assert(escaped,"reject installation outside launcher directory");
   if(args.Length==1&&args[0]=="--network"){
    Check(true);for(int i=0;i<3;i++){var info=Integrations.Read(i);Console.WriteLine(info.Name+" "+info.Status+" "+info.Latest+" "+info.ReleaseUrl);}
   }
   return 0;
  }
 }
}

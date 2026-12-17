using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace Coast {
 // Keep installation discovery separate from release metadata. A remote feed cannot
 // change an executable path, launch a program or switch the user's game folder.
 internal static partial class Integrations {
  public sealed class Entry {
   public string Name,Folder,Installed,Latest,Status,Hint,ActionLabel,ReleaseUrl,ReleaseSource,Checked;
   public bool Found,Update,Busy,CanStage,Staged,ActiveAutoUpdate,Confirmed,NeedsCheck;
   public bool RequiresUpdate {get{return Found&&Confirmed&&Update;}}
   public string StagePath,StageStatus;
  }
  private sealed class Catalog {
   public string Tag="",Digest="",Manifest="";
   public long Bytes=0,ManifestBytes=0,At=0;
   public string Error="";
  }
  static readonly string[] Names={"VODKA","Project Americas","LarpCity"};
  static readonly string[] Keys={"V","A","L"};
  static readonly string[] Repos={"skuza-oss/vodka","isaac-btw/AmericasLauncher","larpcity/larp"};
  static readonly string[] Buttons={"Open VODKA","Open Americas","Release page"};
  static readonly string[] Tips={
   "Quick Play uses your installed VODKA version. Quiet gameplay is under Graphics.",
   "Project Americas manages its own game runners and display settings.",
   "LarpCity publishes manual update packages. Check the publisher’s release notes before updating."
  };
  static readonly string[] KeysForFolder={"VODKA","AmericasLauncher","LarpCity"};
  static readonly object Gate=new object();
  static readonly bool[] Fetching=new bool[3],Staging=new bool[3];
  static readonly string[] Progress={"","",""};
  static readonly Catalog[] Known=new Catalog[3];
  static readonly string[] Verified={"","",""};
  static readonly Dictionary<int,string> Locations=new Dictionary<int,string>();
  static readonly string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  static string PathFile{get{return Path.Combine(Sync.Root,"paths.json");}}
  static string Store{get{return Path.Combine(Sync.Root,"KMode","Updates");}}
  static string Cache(int i){return Path.Combine(Store,Keys[i]+".json");}
  static string BaseUrl(int i){return "https://github.com/"+Repos[i]+"/releases/";}
  public static string VData{get;private set;}
  public static string VConfig{get;private set;}
  public static string GameDir{get;private set;}
  public static string VLog{get;private set;}
  static void Validate(int i){if(i<0||i>2)throw new ArgumentOutOfRangeException("i");}
  static Dictionary<string,object> LoadJson(string path){
   try{
    if(File.Exists(path)&&new FileInfo(path).Length<=2*1024*1024)
     return new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(path))??new Dictionary<string,object>();
   }catch{}
   return new Dictionary<string,object>();
  }
  static string Value(Dictionary<string,object> row,string key){
   object v;return row!=null&&row.TryGetValue(key,out v)?Convert.ToString(v,CultureInfo.InvariantCulture)??"":"";
  }
  static string RootedFolder(string raw){
   if(String.IsNullOrWhiteSpace(raw))return "";
   try{
    raw=raw.Trim().Trim('"');
    if(!Regex.IsMatch(raw,@"^[a-zA-Z]:[\\/]")||raw.IndexOf(':',2)>=0)return "";
    string p=Path.GetFullPath(raw);
    if(!Directory.Exists(p)||p.Length<=3)return "";
    return p.TrimEnd('\\','/');
   }catch{return "";}
  }
  static bool Present(string folder,string child){return !String.IsNullOrEmpty(folder)&&File.Exists(Path.Combine(folder,child));}
  static string ValidateFolder(int i,string input){
   string folder=RootedFolder(input);if(folder=="")return "";
   if(i==0)return Present(folder,"vodka-launcher.exe")&&Present(folder,"vodka.exe")?folder:"";
   if(i==1)return Present(folder,"AmericasLauncher.exe")&&Present(folder,@"Data\runners.json")?folder:"";
   if(folder.EndsWith(@"\bin",StringComparison.OrdinalIgnoreCase))folder=Path.GetDirectoryName(folder);
   if(Present(folder,@"Larp\bin\launch.ps1"))folder=Path.Combine(folder,"Larp");
   return Present(folder,@"bin\launch.ps1")&&Present(folder,@"bin\larp.exe")&&Present(folder,"BUILD.txt")?folder:"";
  }
  static IEnumerable<string> LocationsToCheck(int i){
   string near=Path.GetDirectoryName(Sync.Root.TrimEnd('\\'));
   var bases=new List<string>{Sync.Root,near,Path.Combine(Local,"Programs"),Local,
    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Games")};
   try{
    foreach(var drive in DriveInfo.GetDrives()){
     try{if(drive.DriveType==DriveType.Fixed&&drive.IsReady)bases.Add(Path.Combine(drive.RootDirectory.FullName,"Games"));}catch{}
    }
   }catch{}
   string[] sub=i==0?new[]{"VODKA","vodka-win64"}:i==1?new[]{"AmericasLauncher","Project Americas","Grand Theft Auto VI"}:new[]{@"LarpCity\Larp","LarpCity","Larp"};
   var lastV=LoadJson(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"app.skuza.vodka","launcher-config.json"));
   object paths;
   if(i==0&&lastV.TryGetValue("paths",out paths)){
    string exe=Value(paths as Dictionary<string,object>,"larpExe");
    if(exe.Length>0){string folder="";try{folder=Path.GetDirectoryName(exe);}catch{}yield return folder;}
   }
   foreach(string b in bases.Where(p=>!String.IsNullOrEmpty(p)).Distinct(StringComparer.OrdinalIgnoreCase)){
    if(b==Sync.Root||b==near)yield return b;
    foreach(string n in sub)yield return Path.Combine(b,n);
   }
  }
  public static void Init(){
   var existing=LoadJson(PathFile);
   for(int i=0;i<3;i++){
    Locations[i]=Value(existing,Keys[i]);
    Known[i]=ReadCache(i);
   }
   Scan();
  }
  public static void Scan(){
   lock(Gate){
    for(int i=0;i<3;i++){
     string old;Locations.TryGetValue(i,out old);
     string folder=ValidateFolder(i,old);
     if(folder=="")foreach(var candidate in LocationsToCheck(i)){
      folder=ValidateFolder(i,candidate);if(folder!="")break;
     }
     Locations[i]=folder;
    }
    ApplyPaths();
   }
  }
  public static void SetFolder(int i,string folder){
   Validate(i);
   var dir=ValidateFolder(i,folder);
   if(dir=="")throw new IOException("Select the "+Names[i]+" installation folder containing "+new[]{"vodka-launcher.exe and vodka.exe.","AmericasLauncher.exe and Data\\runners.json.","BUILD.txt and the bin folder."}[i]);
   if(Installing||Sync.Armed()||Sync.InGame())throw new IOException("Finish the current session before switching launcher folders.");
   lock(Gate){
    string previous=Locations[i];Locations[i]=dir;
    try{ApplyPaths();}catch{Locations[i]=previous;throw;}
   }
  }
  static string ResolveRoot(int i){
   // A local placeholder avoids drive-root-relative paths for unconfigured launchers.
   return Locations[i]!=""?Locations[i]:Path.Combine(Sync.Root,"KMode","Missing",Keys[i]);
  }
  static string TitleFolder(string path){
   string game=RootedFolder(path);return Present(game,"game_scarlett_master.exe")?game:"";
  }
  static void ApplyPaths(){
   string v=ResolveRoot(0),a=ResolveRoot(1),l=ResolveRoot(2);
   string home=(Locations[0]==""||Present(v,"vodka-portable.txt")||Present(v,"launcher-config.json"))?v:
    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"app.skuza.vodka");
   string cfg=Path.Combine(home,"launcher-config.json");
   string ac=Path.Combine((Present(a,"portable.txt")?Path.Combine(a,"LauncherData"):Local),"AmericasLauncher","config.json");
   object pathSettings;LoadJson(cfg).TryGetValue("paths",out pathSettings);
   var values=pathSettings as Dictionary<string,object>;
   string data=RootedFolder(Value(values,"dataDir"));
   if(data=="")data=Path.Combine(v,"data");
   string game=TitleFolder(Value(values,"gameDir"));
   if(game=="")game=TitleFolder(Value(LoadJson(ac),"GameFolder"));
   if(game==""&&Present(l,"game-dir.txt")){
    try{game=TitleFolder(File.ReadLines(Path.Combine(l,"game-dir.txt")).FirstOrDefault());}catch{}
   }
   if(game=="")game=TitleFolder(Path.Combine(a,"game"));
   if(game=="")game=Path.Combine(a,"game");
   string log=Path.Combine(home,"logs","launcher.log");
   var doc=new Dictionary<string,string>{{"V",Locations[0]},{"L",Locations[2]},{"A",Locations[1]},
    {"Game",game},{"VConfig",cfg},{"VData",data},{"VLog",log}};
   string json=new JavaScriptSerializer().Serialize(doc);
   if(!File.Exists(PathFile)||File.ReadAllText(PathFile)!=json)Sync.Put(PathFile,Sync.Bytes(json,false));
   Sync.V=v;Sync.L=l;Sync.A=a;Sync.America=ac;VConfig=cfg;VData=data;GameDir=game;VLog=log;
  }
  public static string Current(int i){
   Validate(i);
   try{
    if(i==2){
     string line=File.ReadLines(Path.Combine(Sync.L,"BUILD.txt")).FirstOrDefault()??"";
     return Regex.Match(line,@"^LarpCity\s+v?(\d+\.\d+\.\d+(?:-rc\.\d+)?)\b",RegexOptions.IgnoreCase).Groups[1].Value;
    }
    string file=Sync.Targets[i];if(!File.Exists(file))return "";
    var version=FileVersionInfo.GetVersionInfo(file);
    return Regex.Match(version.ProductVersion??version.FileVersion??"",@"\d+\.\d+\.\d+").Value;
   }catch{return "";}
  }
  static bool IsTag(string tag){return Regex.IsMatch(tag??"",@"^v?\d{1,5}\.\d{1,5}\.\d{1,5}$");}
  static bool IsDigest(string s){return Regex.IsMatch(s??"",@"^[a-fA-F0-9]{64}$");}
  static string Number(string tag){return IsTag(tag)?tag.TrimStart('v'):"";}
  static bool Upgrade(string current,string latest){
   Version a,b;
   if(!Version.TryParse((current??"").Split('-')[0],out a)||!Version.TryParse(latest,out b))return false;
   return b>a||(b==a&&current.Contains("-rc."));
  }
  static string Package(int i,string tag){return i==0?"vodka-win64.zip":"AmericasLauncher-"+tag+"-win-x64.zip";}
  static string Dest(int i,Catalog c){return Path.Combine(Store,KeysForFolder[i],Number(c.Tag),Package(i,c.Tag));}
  static bool Eligible(int i,Catalog c){
   return i<2&&IsTag(c.Tag)&&IsDigest(c.Digest)&&c.Bytes>0&&c.Bytes<512L*1024*1024&&
    (i==1||(IsDigest(c.Manifest)&&c.ManifestBytes>0&&c.ManifestBytes<=65536));
  }
  static bool Fresh(Catalog c){
   long delta=DateTime.UtcNow.Ticks-c.At;
   return c.At>0&&delta>=0&&delta<(c.Error=="limited"||c.Error=="blocked"?TimeSpan.FromHours(1):TimeSpan.FromMinutes(30)).Ticks;
  }
  static Catalog ReadCache(int i){
   try{
    string path=Cache(i);
    if(File.Exists(path)&&new FileInfo(path).Length<4096){
     var c=new JavaScriptSerializer().Deserialize<Catalog>(File.ReadAllText(path));
     if(c!=null&&(c.Tag==""||IsTag(c.Tag))&&c.At>=0&&c.At<=DateTime.MaxValue.Ticks&&
       new[]{"","blocked","offline","limited","missing","invalid"}.Contains(c.Error))return c;
    }
   }catch{}
   return new Catalog();
  }
  static string Mark(Catalog c){return c.Tag+"|"+c.Digest;}
  public static Entry Read(int i){
   Validate(i);
   Catalog c;bool busy;string folder,progress,verified;
   lock(Gate){
    c=Known[i]??new Catalog();busy=Fetching[i]||Staging[i];progress=Progress[i];verified=Verified[i];Locations.TryGetValue(i,out folder);
   }
   folder=ValidateFolder(i,folder);
   string installed=folder==""?"":Current(i), latest=Number(c.Tag);
   bool confirmed=Fresh(c)&&c.Error==""&&installed!=""&&latest!="";
   bool update=confirmed&&Upgrade(installed,latest);
   double minutes=(DateTime.UtcNow.Ticks-c.At)/(double)TimeSpan.TicksPerMinute;
   bool needsCheck=!Fresh(c)||minutes>=(c.Error==""?5:c.Error=="offline"?2:60);
   string status=busy?"Checking…":c.Error=="blocked"?"Feed blocked":c.Error=="limited"?"Rate limited":c.Error=="missing"?"No release found":
    c.Error!=""?"Feed unavailable":latest==""?"Not checked":folder==""?"Not connected":installed==""?"Version unknown":
    !confirmed?"Recheck needed":update?"Update available":installed==latest?"Up to date":"Ahead of release";
   bool eligible=(update||folder=="")&&Eligible(i,c)&&c.Error=="";
   string staged=eligible?Dest(i,c):"";
   bool complete=eligible&&Mark(c)==verified&&File.Exists(staged);
   if(busy&&progress!="")status=progress;
   string hint=Tips[i];
   if(c.Error=="blocked")hint="GitHub reports this official source is unavailable (451). Automatic updates are paused.";
   else if(c.Error!="")hint="Could not verify the latest release. Any version shown is from the last successful check.";
   else if(folder=="")hint="Choose the installed launcher folder. No games or launcher binaries are bundled.";
   bool auto=i==1&&folder!=""&&String.Equals(Value(LoadJson(Sync.America),"AutoUpdate"),"True",StringComparison.OrdinalIgnoreCase);
   return new Entry{Name=Names[i],Folder=folder,Found=folder!="",Installed=installed,Latest=latest,Update=update,Confirmed=confirmed,NeedsCheck=needsCheck,
    Hint=hint,Status=status,ActionLabel=i==2||folder==""?"Release page":Buttons[i],
    ReleaseSource=Repos[i],ReleaseUrl=BaseUrl(i)+(latest==""?"latest":"tag/"+c.Tag),
    Checked=c.At==0?"Never":new DateTime(c.At,DateTimeKind.Utc).ToLocalTime().ToString("g"),
    Busy=busy,ActiveAutoUpdate=auto,CanStage=eligible,Staged=complete,StagePath=complete?staged:"",
    StageStatus=progress!=""?progress:complete?"Verified ZIP saved":eligible?"Download ZIP":i==2?"Manual updates":"No package pending"};
  }

  // Metadata is retrieved from the publisher's GitHub feed. Asset URLs are
  // reconstructed from the fixed repository and filename, never from the feed.
  static HttpWebResponse Get(string url,bool asset){
   ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
   var next=new Uri(url);
   for(int n=0;n<4;n++){
    if(next.Scheme!="https"||!next.IsDefaultPort||!String.IsNullOrEmpty(next.UserInfo)||
       !(asset?new[]{"github.com","release-assets.githubusercontent.com","objects.githubusercontent.com"}.Contains(next.Host):next.Host=="api.github.com"))
      throw new InvalidDataException("Unknown release host.");
    var request=(HttpWebRequest)WebRequest.Create(next);
    request.UserAgent="GTA-K-Mode/3.2";request.Accept=asset?"application/octet-stream":"application/vnd.github+json";
    request.AllowAutoRedirect=false;request.Timeout=10000;request.ReadWriteTimeout=12000;request.KeepAlive=false;
    var response=(HttpWebResponse)request.GetResponse();
    if(response.StatusCode==HttpStatusCode.OK)return response;
    using(response){
     int code=(int)response.StatusCode;
     if(!asset||!(code==301||code==302||code==303||code==307||code==308)||String.IsNullOrEmpty(response.Headers["Location"]))
      throw new InvalidDataException("Unexpected release response.");
     next=new Uri(next,response.Headers["Location"]);
    }
   }
   throw new InvalidDataException("Too many redirects.");
  }
  static Catalog Parse(int i,string raw){
   var row=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(raw);
   string tag=Value(row,"tag_name");
   if(row==null||!IsTag(tag)||Value(row,"draft")!="False"||Value(row,"prerelease")!="False"||
      !String.Equals(Value(row,"html_url"),BaseUrl(i)+"tag/"+tag,StringComparison.OrdinalIgnoreCase))
    throw new InvalidDataException("Unexpected release.");
   var c=new Catalog{Tag=tag,At=DateTime.UtcNow.Ticks};
   object items;if(i==2||!row.TryGetValue("assets",out items)||!(items is System.Collections.IEnumerable))return c;
   foreach(object item in (System.Collections.IEnumerable)items){
    var asset=item as Dictionary<string,object>;
    string name=Value(asset,"name"),digest=Value(asset,"digest");
    long size;
    if((name!=Package(i,tag)&&!(i==0&&name=="SHA256SUMS.txt"))||
       Value(asset,"state")!="uploaded"||!digest.StartsWith("sha256:",StringComparison.Ordinal)||
       !IsDigest(digest.Substring(7))||!long.TryParse(Value(asset,"size"),out size)||size<=0)continue;
    if(!String.Equals(Value(asset,"browser_download_url"),BaseUrl(i)+"download/"+tag+"/"+name,StringComparison.OrdinalIgnoreCase))continue;
    if(name=="SHA256SUMS.txt"){c.Manifest=digest.Substring(7);c.ManifestBytes=size;}
    else{c.Digest=digest.Substring(7);c.Bytes=size;}
   }
   return c;
  }
  static Catalog Fetch(int i){
   using(var response=Get("https://api.github.com/repos/"+Repos[i]+"/releases/latest",false))
   using(var reader=new StreamReader(response.GetResponseStream())){
    var raw=new StringBuilder();var buffer=new char[4096];int n;
    while((n=reader.Read(buffer,0,buffer.Length))!=0){
     if(raw.Length+n>1024*1024)throw new InvalidDataException("Oversized release metadata.");
     raw.Append(buffer,0,n);
    }
    return Parse(i,raw.ToString());
   }
  }
  static bool Playing(){
   if(Sync.InGame()||Sync.Armed())return true;
   foreach(string name in new[]{"game_scarlett_master","victory","gta6rt","xcl","leila"}){
    var processes=Process.GetProcessesByName(name);
    foreach(var process in processes)process.Dispose();
    if(processes.Length!=0)return true;
   }
   return false;
  }
  static void Publish(int i,Catalog c){
   lock(Gate){Known[i]=c;}
   try{
    Directory.CreateDirectory(Store);
    Sync.Put(Cache(i),Sync.Bytes(new JavaScriptSerializer().Serialize(c),false));
    if(i==0&&c.Error==""&&IsTag(c.Tag))Sync.Put(Path.Combine(Sync.Root,"KMode","official-version.txt"),Sync.Bytes(Number(c.Tag),false));
   }catch{} // A read-only cache should not hide a valid response.
  }
  static Catalog Failed(Catalog old,Exception ex){
   string error="offline";
   var web=ex as WebException;
   if(web!=null&&web.Response is HttpWebResponse){
    using(var response=(HttpWebResponse)web.Response){
     int code=(int)response.StatusCode;
     if(code==451)error="blocked";else if(code==429||code==403)error="limited";else if(code==404)error="missing";
    }
   }else if(ex is InvalidDataException)error="invalid";
   return new Catalog{Tag=old.Tag,At=DateTime.UtcNow.Ticks,Error=error};
  }
  static bool VerifyFile(string path,long size,string digest){
   if(!IsDigest(digest)||!File.Exists(path)||new FileInfo(path).Length!=size)return false;
   using(var sha=SHA256.Create())using(var stream=File.OpenRead(path)){
    return String.Equals(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-",""),digest,StringComparison.OrdinalIgnoreCase);
   }
  }
  static void CheckOne(int i,bool force){
   Catalog c;bool refresh;
   lock(Gate){
    if(Fetching[i]||Staging[i])return;
    c=Known[i]??new Catalog();refresh=force||!Fresh(c);
    if(!refresh&&(!Eligible(i,c)||Verified[i]==Mark(c)||!File.Exists(Dest(i,c))))return;
    Fetching[i]=true;Progress[i]="";
   }
   try{
    if(Playing())return;
    if(refresh){
     try{c=Fetch(i);}catch(Exception e){c=Failed(c,e);}
     Publish(i,c);
    }
    if(Eligible(i,c)&&!Playing()&&VerifyFile(Dest(i,c),c.Bytes,c.Digest))lock(Gate){Verified[i]=Mark(c);}
   }finally{lock(Gate){Fetching[i]=false;}}
  }
  public static void CheckBeforePlay(int i,Action done){
   Validate(i);
   ThreadPool.QueueUserWorkItem(_=>{
    try{CheckOne(i,true);}catch{}finally{Notify(done);}
   });
  }
  static void Notify(Action done){if(done!=null)try{done();}catch{}}
  public static void CheckAll(bool force,Action done){
   int left=3;
   for(int n=0;n<3;n++){
    int i=n;
    ThreadPool.QueueUserWorkItem(_=>{
     try{CheckOne(i,force);}catch{}finally{if(Interlocked.Decrement(ref left)==0)Notify(done);}
    });
   }
  }
  static void Transfer(int i,Catalog c,string name,string dest,long bytes,string digest){
   if(Playing())throw new OperationCanceledException();
   using(var response=Get(BaseUrl(i)+"download/"+c.Tag+"/"+name,true))
   using(var source=response.GetResponseStream())
   using(var sink=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    if(response.ContentLength>0&&response.ContentLength!=bytes)throw new InvalidDataException("Unexpected download length.");
    long total=0;var buffer=new byte[65536];var check=Stopwatch.StartNew();int n;
    while((n=source.Read(buffer,0,buffer.Length))>0){
     total+=n;if(total>bytes)throw new InvalidDataException("Long download.");
     if(check.ElapsedMilliseconds>=1000){
      if(Playing())throw new OperationCanceledException();
      check.Restart();lock(Gate){Progress[i]="Downloading "+(total*100/bytes)+"%";}
     }
     sink.Write(buffer,0,n);
    }
    if(total!=bytes)throw new InvalidDataException("Incomplete download.");
   }
   if(!VerifyFile(dest,bytes,digest))throw new InvalidDataException("Hash mismatch.");
  }
  static void StageCore(int i){
   if(Playing())throw new OperationCanceledException();
   // Always re-fetch the digest over HTTPS. A local cache can only influence
   // display hints; it is never a trust anchor for a download.
   var c=Fetch(i);Publish(i,c);
   if((Locations[i]!=""&&!Upgrade(Current(i),Number(c.Tag)))||!Eligible(i,c))throw new InvalidDataException("No verified release package.");
   string path=Dest(i,c),temp=path+"."+Guid.NewGuid().ToString("N")+".part",sums=temp+".sha";
   Directory.CreateDirectory(Path.GetDirectoryName(path));
   try{
    if(i==0){
     Transfer(i,c,"SHA256SUMS.txt",sums,c.ManifestBytes,c.Manifest);
     var entries=Regex.Matches(File.ReadAllText(sums),@"(?im)^([a-f0-9]{64})[ \t]+\*?vodka-win64\.zip[ \t]*\r?$");
     if(entries.Count!=1||!String.Equals(c.Digest,entries[0].Groups[1].Value,StringComparison.OrdinalIgnoreCase))
      throw new InvalidDataException("Publisher and release digests differ.");
    }
    if(!VerifyFile(path,c.Bytes,c.Digest)){
     if(File.Exists(path))throw new IOException("A different package already exists.");
     Transfer(i,c,Package(i,c.Tag),temp,c.Bytes,c.Digest);
     File.Move(temp,path);
    }
    lock(Gate){Verified[i]=Mark(c);Progress[i]="";}
   }finally{
    foreach(string p in new[]{sums,temp})try{if(File.Exists(p))File.Delete(p);}catch{}
   }
  }
  public static void StageVerified(){
   var refresh=new System.Threading.ManualResetEvent(false);
   CheckAll(true,()=>refresh.Set());
   if(!refresh.WaitOne(65000))throw new TimeoutException("Release channels are not responding.");
   for(int i=0;i<3;i++){
    var e=Read(i);if(!e.Update||!e.CanStage||e.Staged)continue;
    var done=new System.Threading.ManualResetEvent(false);
    Stage(i,()=>done.Set());
    if(!done.WaitOne(300000))throw new TimeoutException("Timed out during download.");
   }
   File.WriteAllLines(Path.Combine(Sync.Root,@"KMode\QA\Stage.txt"),Enumerable.Range(0,3).Select(i=>{var e=Read(i);return e.Name+"  "+e.Status+"  "+e.StageStatus;}));
   if(Enumerable.Range(0,3).Any(i=>Read(i).Update&&Read(i).CanStage&&!Read(i).Staged))throw new IOException("A release could not be verified. See Stage.txt.");
  }
  public static void Stage(int i,Action done){
   Validate(i);bool go;
   lock(Gate){
    var c=Known[i]??new Catalog();
    go=!Staging[i]&&!Fetching[i]&&Eligible(i,c)&&c.Error==""&&(Locations[i]==""||Upgrade(Current(i),Number(c.Tag)));
    if(go){Staging[i]=true;Progress[i]="Preparing ZIP…";}
   }
   ThreadPool.QueueUserWorkItem(_=>{
    if(!go){Notify(done);return;}
    try{StageCore(i);}
    catch(OperationCanceledException){lock(Gate){Progress[i]="Paused for play";}}
    catch(InvalidDataException){lock(Gate){Progress[i]="Verification failed";}}
    catch(Exception){lock(Gate){Progress[i]="Download failed";}}
    finally{lock(Gate){Staging[i]=false;}Notify(done);}
   });
  }
  public static void Open(int i){
   Validate(i);if(Playing())throw new IOException("Finish gameplay and recovery before opening maintenance.");
   var entry=Read(i);
   if(i==2||!entry.Found){
    Process.Start(new ProcessStartInfo(entry.ReleaseUrl){UseShellExecute=true});return;
   }
   if(entry.Busy)throw new IOException("Wait for the current check or download to finish.");
   var exe=Sync.Targets[i];
   if(i==1&&Sync.Running(exe))throw new IOException("Americas is already open. Use its update page.");
   Process.Start(new ProcessStartInfo(exe){WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false});
  }
 }
}

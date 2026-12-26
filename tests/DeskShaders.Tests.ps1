# Standalone against the built app, using inert files and a fake runtime.
# The fixture has no real launcher locations, cache, credentials or game.
[CmdletBinding()]
param([string]$AssemblyPath)
$ErrorActionPreference='Stop'
if(!$AssemblyPath){$AssemblyPath=Join-Path (Split-Path -Parent $PSScriptRoot) 'build\GTA K Mode.exe'}
$fixture=Join-Path ([IO.Path]::GetTempPath()) ('gta-k-shaders-'+[guid]::NewGuid().ToString('N'))
foreach($folder in 'KMode','VODKA','Game Folder','Shared cache\shaders','Local data\7952987A'){
 $null=[IO.Directory]::CreateDirectory("$fixture\$folder")
}
Copy-Item -LiteralPath $AssemblyPath -Destination "$fixture\Desktop.exe"
$runtime="$fixture\VODKA\vodka.exe"
$game="$fixture\Game Folder"
$data="$fixture\Local data"
$cache="$fixture\Shared cache"
foreach($name in "$fixture\KMonitor.exe","$fixture\VODKA\vodka-launcher.exe","$game\game_scarlett_master.exe","$data\7952987A\settings.ini","$cache\shaders\existing"){
 [IO.File]::WriteAllText($name,'fixture')
}
$paths=@{larpExe=$runtime;gameDir=$game;dataDir=$data;cacheDir=$cache}
[IO.File]::WriteAllText("$fixture\launcher-config.json",(@{paths=$paths}|ConvertTo-Json))
$cs=@'
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
class Probe {
 static Type shaders;
 static string root=AppDomain.CurrentDomain.BaseDirectory;
 static string At(string relative){return Path.Combine(root,relative);}
 static void Check(bool ok,string test){if(!ok)throw new InvalidOperationException(test);}
 static object Call(string name,params object[] args){
  return shaders.GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,args);
 }
 static T Field<T>(object report,string key){return (T)report.GetType().GetField(key).GetValue(report);}
 static object Finish(object task){
  Check(((Task)task).Wait(14000),"task timed out");
  return task.GetType().GetProperty("Result").GetValue(task,null);
 }
 static void Set(Type type,string name,string value){
  type.GetProperty(name).GetSetMethod(true).Invoke(null,new object[]{value});
 }
 static int Main(string[] args){
  try{return Run(args);}catch(Exception ex){Console.Error.WriteLine(ex);return 9;}
 }
 static int Run(string[] args){
  // When copied as vodka.exe this process has no path back into the app.
  if(Path.GetFileName(Assembly.GetExecutingAssembly().Location)=="vodka.exe"){
   if(args.Length!=4||args[0]!="prepare-shaders"||args[1]!=Environment.GetEnvironmentVariable("LARP_GAME_DIR")||
      args[2]!="--prepare-mode"||args[3]!="balanced"&&args[3]!="full")return 4;
   Console.Error.WriteLine("WARN host pipeline workers: low Windows memory headroom, throttling bulk compile");
   Console.WriteLine("shader_hits=90 shader_misses=1 shader_store_failures=0 damaged=0 write_failed=0");
   Thread.Sleep(200);
   return args[3]=="balanced"?0:7;
  }
  var asm=Assembly.LoadFrom(At("Desktop.exe"));
  var sync=asm.GetType("Coast.Sync",true);var links=asm.GetType("Coast.Integrations",true);
  shaders=asm.GetType("Coast.DeskShaders",true);
  sync.GetField("V").SetValue(null,At("VODKA"));sync.GetField("L").SetValue(null,At("Other"));
  Set(links,"GameDir",At("Game Folder"));Set(links,"VData",At("Local data"));
  Set(links,"VConfig",At("launcher-config.json"));Set(links,"VLog",At("previous.log"));
  string log=At("previous.log"),direct=At(@"KMode\DeskRuntime.log");
  var folders=asm.GetType("Coast.GameFolder",true);
  var change=folders.GetMethod("Update",BindingFlags.Static|BindingFlags.NonPublic);
  string fixtureConfig="{\"paths\":{\"gameDir\":\"old\",\"cacheDir\":\"preserved\"},\"launch\":{\"console\":\"series-s\"}}";
  Directory.CreateDirectory(At(@"moved\game"));
  File.WriteAllText(At(@"moved\game\game_scarlett_master.exe"),"dummy");
  string changed=(string)change.Invoke(null,new object[]{fixtureConfig,At("moved")});
  Check(changed.Contains("preserved")&&changed.Contains("series-s")&&changed.Contains(@"moved\\game")&&
    (string)change.Invoke(null,new object[]{changed,At(@"moved\game")})==changed,"game folder selection");
  bool rejected=false;
  try{change.Invoke(null,new object[]{fixtureConfig,At("Other")});}catch(TargetInvocationException e){rejected=e.InnerException is IOException;}
  Check(rejected,"reject missing game folder");
  var missing=Call("ReadLogs",log,direct);
  Check(Field<long>(missing,"Hits")==0&&!Field<bool>(missing,"Warning"),"unknown counters");
  string old="[launcher] Play test\nshader_hits=4 shader_misses=3 damaged=2 write_failed=1\n";
  var point="shader_hits=24342 shader_misses=1 shader_store_failures=0 damaged=0 write_failed=0";
  File.WriteAllText(log,old+"[launcher] Play next\nWARN throttling bulk compile\n"+point+"\n"+point+"\n[launcher] Play finished\n");
  var current=Call("ReadLogs",log,direct);
  Check(Field<long>(current,"Hits")==24342&&Field<long>(current,"Misses")==1&&Field<long>(current,"Damaged")==0&&
   Field<bool>(current,"LowMemory")&&Field<bool>(current,"Warning"),"latest checkpoint only");
  File.WriteAllText(direct,"DLSS neural rendering: selected runtime route=OpenNrDirect\nDLSS frame generation: on, 1 generated to each frame of the title (2x)\n");
  File.SetLastWriteTimeUtc(log,DateTime.UtcNow.AddMinutes(-1));
  var probe=Call("ReadLogs",log,direct);
  Check(Field<string>(probe,"NeuralState")=="Unconfirmed"&&Field<string>(probe,"GenerationState").StartsWith("2"),"model selection is not evaluation");
  File.AppendAllText(direct,"DLSS frame generation: running status=0x0 presented_each=2 most_generated=1 hudless=true\n");
  Check(Field<string>(Call("ReadLogs",log,direct),"GenerationState").Contains("presented"),"measured presentation");
  File.AppendAllText(direct,"DLSS neural rendering: the first frame was evaluated\n");
  Check(Field<string>(Call("ReadLogs",log,direct),"NeuralState")=="Evaluated","first evaluated frame");
  File.AppendAllText(direct,"DLSS neural rendering: openNR paused to avoid a known GPU hang\n");
  Check(Field<string>(Call("ReadLogs",log,direct),"NeuralState").Contains("MFG"),"pause overrides success");
  File.AppendAllText(direct,"DLSS neural rendering: off for the rest of the run: Previous NR session was interrupted\nDLSS frame generation: running status=0x0 presented_each=1\n");
  Check(Field<string>(Call("ReadLogs",log,direct),"NeuralState").Contains("interruption"),"interrupted neural session");
  Check(Field<string>(Call("ReadLogs",log,direct),"GenerationState").StartsWith("1"),"newest presentation takes precedence");
  File.WriteAllText(direct,"");
  Check(Field<long>(Call("ReadLogs",log,direct),"Hits")==24342,"skip empty direct log");
  File.WriteAllText(direct,"shader_hits=52 shader_misses=2 shader_store_failures=1 damaged=1 write_failed=2");
  File.SetLastWriteTimeUtc(log,DateTime.UtcNow.AddMinutes(-1));
  current=Call("ReadLogs",log,direct);
  Check(Field<long>(current,"Hits")==52&&Field<long>(current,"Failures")==3&&Field<long>(current,"Damaged")==1&&
   Field<bool>(current,"Warning"),"fresh direct log and failures");
  File.WriteAllText(direct,"WARN retrying over-budget layout shaders=example\n"+point);
  Check(!Field<bool>(Call("ReadLogs",log,direct),"Warning"),"cache miss and retry are not failures");
  File.WriteAllText(direct,"ERROR larp_gpu::pipeline compiler failure\n");
  Check(Field<bool>(Call("ReadLogs",log,direct),"Warning"),"pipeline errors reported");
  var psi=(ProcessStartInfo)Call("BuildRequest",false);
  Check(psi.FileName==At(@"VODKA\vodka.exe")&&psi.WorkingDirectory==At("VODKA")&&psi.CreateNoWindow&&!psi.UseShellExecute&&
   psi.EnvironmentVariables["LARP_CACHE_DIR"]==At("Shared cache")&&psi.EnvironmentVariables["LARP_DATA_DIR"]==At("Local data")&&
   psi.Arguments=="prepare-shaders \""+At("Game Folder")+"\" --prepare-mode balanced","validated preparation request");
  Directory.CreateDirectory(At(@"Shared cache\pipelines"));
  File.WriteAllText(At(@"Shared cache\pipelines\drawn-pipelines.txt"),"garbage\n"+new string('a',32)+"\n"+new string('a',32)+"\n"+new string('b',32));
  var idle=Finish(Call("ReadAsync"));
  Check(Field<bool>(idle,"CanPrepare")&&Field<string>(idle,"Cache").Contains("2 pipeline records"),"idle and unique pipeline count");
  var first=Call("PrepareAsync",false);
  Check(!Field<bool>(Finish(Call("PrepareAsync",false)),"Success"),"duplicate blocked");
  var done=Finish(first);
  Check(Field<bool>(done,"Success")&&Field<bool>(done,"LowMemory")&&Field<long>(done,"Hits")==90,"inert preparation");
  Check(!Field<bool>(Finish(Call("PrepareAsync",true)),"Success"),"nonzero exit");
  Check(File.ReadAllText(At(@"Shared cache\shaders\existing"))=="fixture","existing cache preserved");
  File.WriteAllText(At("restore.json"),"{}");
  Check(!Field<bool>(Finish(Call("PrepareAsync",false)),"Success"),"recovery pending");
  File.Move(At("restore.json"),At("recovered.fixture"));
  Check(Field<bool>(Finish(Call("ReadAsync")),"CanPrepare"),"locks released");
  Set(links,"GameDir",At("Unrelated"));
  Check(!Field<bool>(Finish(Call("ReadAsync")),"CanPrepare"),"mismatched game rejected");
  Console.WriteLine("Passed shader diagnostics, isolated preparation, path checks, cache retention and duplicate prevention.");
  return 0;
 }
}
'@
[IO.File]::WriteAllText("$fixture\Probe.cs",$cs)
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /target:exe "/out:$fixture\Probe.exe" "$fixture\Probe.cs"
if($LASTEXITCODE){throw 'Shader fixture did not compile'}
Copy-Item -LiteralPath "$fixture\Probe.exe" -Destination $runtime
& "$fixture\Probe.exe"
if($LASTEXITCODE){throw "Shader checks failed in $fixture"}

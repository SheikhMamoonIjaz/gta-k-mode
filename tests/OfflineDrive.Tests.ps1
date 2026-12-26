# Private test monitor with a fake WLAN implementation and a dummy game.
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$dir=Join-Path ([IO.Path]::GetTempPath()) ('gkm-check-'+[guid]::NewGuid().ToString('N'))
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$null=[IO.Directory]::CreateDirectory("$dir\KMode")
$null=[IO.Directory]::CreateDirectory("$dir\Game")
[IO.File]::WriteAllText("$dir\Game\game_scarlett_master.exe","inert")
[IO.File]::WriteAllText("$dir\paths.json",(@{V=$dir;A=$dir;L=$dir;Game="$dir\Game"}|ConvertTo-Json))
[IO.File]::WriteAllText("$dir\KMode\desk.json",'{"Offline":false,"AutoClose":false,"Focus":false,"Selected":{}}')
$stub=@"
 internal static class Wifi {
  public class Saved {
   public string adapter="",profile="test";public bool connected=true;public int[] enabled=new int[0];
   public bool Valid(){return true;}
  }
  static string FileName=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"wifi.paused");
  public static Saved Legacy(string record){return null;}
  public static List<Saved> Capture(){return new List<Saved>{new Saved{connected=!File.Exists(FileName)}};}
  public static bool Resume(Saved item){File.Delete(FileName);return true;}
  public static string Pause(List<Saved> list){File.WriteAllText(FileName,"fake radio");return "Wi-Fi off";}
 }
"@
$source=[IO.File]::ReadAllText("$root\src\SessionHost.cs")
$head=$source.IndexOf('internal static class Wifi')
$end=$source.IndexOf('internal sealed class SessionHost')
if($head -lt 1 -or $end -le $head){throw 'Missing test seam'}
$source=$source.Substring(0,$head)+$stub+$source.Substring($end)
$source=$source.Replace('180000,Timeout.Infinite','5500,Timeout.Infinite').Replace('GTAKMode.NativeSession.v32','GTAKMode.Test.'+[guid]::NewGuid().ToString('N'))
if($source -match 'wlanapi|WlanSetInterface|WlanDisconnect' -or $source -notmatch 'fake radio'){throw 'Test must exclude the real network API'}
[IO.File]::WriteAllText("$dir\Trial.cs",$source)
$helper="$dir\KMonitor.exe"
& "$fx\csc.exe" /nologo /target:winexe /platform:x64 /main:KModeMonitor.SessionHost /r:System.Management.dll /r:System.Web.Extensions.dll "/out:$helper" "$dir\Trial.cs" "$root\src\Telemetry.cs" "$root\src\DeskMemory.cs" "$root\src\DeskApps.cs" "$root\src\Version.cs"
if($LASTEXITCODE){throw 'Test monitor did not compile'}
[IO.File]::WriteAllText("$dir\Stub.cs",'using System;using System.IO;class Stub{static void Main(){for(int i=0;i<150&&!File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"quit.fixture"));i++)System.Threading.Thread.Sleep(100);}}')
& "$fx\csc.exe" /nologo /target:winexe "/out:$dir\vodka.exe" "$dir\Stub.cs"
if($LASTEXITCODE){throw 'Test title did not compile'}
function Wait-TrialMode([string]$Expected){
 $limit=[DateTime]::UtcNow.AddSeconds(12)
 do{
  try{if([IO.File]::ReadAllText("$dir\KMode\desk-active.txt") -eq $Expected){return}}catch [IO.IOException]{}
  Start-Sleep -Milliseconds 100
 }while([DateTime]::UtcNow -lt $limit)
 throw "Missing $Expected in $dir"
}
$hostProcess=Start-Process -FilePath $helper -ArgumentList '--session offline-test' -PassThru -WindowStyle Hidden
try{
 Wait-TrialMode 'offline-test'
 if(!(Test-Path "$dir\wifi.paused") -or !(Test-Path "$dir\restore.json")){throw 'No test journal'}
 $fake=Start-Process -FilePath "$dir\vodka.exe" -ArgumentList ('run "'+$dir+'\Game\game_scarlett_master.exe" --execute --console series-s') -PassThru -WindowStyle Hidden
 [IO.File]::WriteAllText("$dir\KMode\activate.request","desk-$($fake.Id)")
 Wait-TrialMode 'active'
 if((Get-Content -Raw "$dir\KMode\cleanup-status.txt") -notmatch 'Apps left open'){throw 'Unexpected cleanup'}
 Wait-TrialMode 'normal'
 if((Test-Path "$dir\wifi.paused") -or (Test-Path "$dir\restore.json") -or $fake.HasExited){throw 'Timed recovery failed'}
}finally{
 [IO.File]::WriteAllText("$dir\quit.fixture",'done')
 if(!$hostProcess.WaitForExit(16000) -or $hostProcess.ExitCode){throw 'Trial did not finish'}
}
'Passed temporary offline test, verified handoff and automatic recovery with a dummy game and simulated Wi-Fi.'

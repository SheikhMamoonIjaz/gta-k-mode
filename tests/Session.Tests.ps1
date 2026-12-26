# Exercise actual session discovery with an idle fixture, no real game,
# app selection or network changes. Every helper reads its own temp root.
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$dir=Join-Path ([IO.Path]::GetTempPath()) ('k-mode-'+[guid]::NewGuid().ToString('N'))
$null=[IO.Directory]::CreateDirectory("$dir\Game Folder")
$null=[IO.Directory]::CreateDirectory("$dir\bin")
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$helper="$dir\KMonitor.exe"
Copy-Item -LiteralPath "$repo\build\KMonitor.exe" -Destination $helper
& $helper --session-test | Out-Null
if($LASTEXITCODE -ne 0){throw 'Session checks failed'}
Get-Content -LiteralPath "$dir\KMode\QA\session-test.txt"
$game="$dir\Game Folder"
[IO.File]::WriteAllText("$game\game_scarlett_master.exe",'fixture')
[IO.File]::WriteAllText("$dir\game-dir.txt",$game)
[IO.File]::WriteAllText("$dir\options.ini","frame_rate = 30"+[Environment]::NewLine+"stream_budget = default")
[IO.File]::WriteAllText("$dir\paths.json",(@{V=$dir;A=$dir;L=$dir;Game=$game}|ConvertTo-Json))
[IO.File]::WriteAllText("$dir\profiles.json",'{"Focus":false,"Offline":false,"Selected":{}}')
[IO.File]::WriteAllText("$dir\Idle.cs",'using System;using System.Threading;class Idle{static void Main(string[] args){Console.WriteLine("fixture "+Environment.GetEnvironmentVariable("LARP_FRAME_RATE"));Thread.Sleep(4300);}}')
& "$fx\csc.exe" /nologo /target:exe "/out:$dir\bin\larp.exe" "$dir\Idle.cs"
if($LASTEXITCODE){throw 'Idle fixture did not compile'}
foreach($test in 'direct','detect'){
 if($test -eq 'direct'){
  & $helper --session larp | Out-Null
  if($LASTEXITCODE -ne 0 -or (Get-Content "$dir\logs\play.log" -Raw) -notmatch 'fixture 30'){throw "Direct launch failed. See $dir"}
 }else{
  $idle=Start-Process -FilePath "$dir\bin\larp.exe" -ArgumentList ('run "'+$game+'\game_scarlett_master.exe" --execute') -WindowStyle Hidden -PassThru
  & $helper --session 0 | Out-Null
  if($LASTEXITCODE -ne 0){throw 'Discovery failed'}
  $idle.WaitForExit()
 }
 if((Test-Path "$dir\restore.json") -or !(Test-Path "$dir\KMode\last-run.json") -or !(Test-Path "$dir\Latest gameplay.txt")){throw "Lifecycle failed. See $dir"}
 $run=Get-Content -Raw "$dir\KMode\last-run.json"|ConvertFrom-Json
 if($run.runner -ne 'larp' -or $run.active){throw 'Wrong session'}
 Remove-Item -LiteralPath "$dir\KMode\last-run.json"
 "Passed $test session reporting and restore journal check"
}
& $helper --memory Ram | Out-Null
if($LASTEXITCODE -ne 0 -or (Test-Path "$dir\KMode\cleanup.json")){throw 'Empty list should not close anything'}
'Passed empty app list'

# A dashboard with no selected apps and Offline=false is an inert fixture.
# All requests are directed at a private monitor root, never the installation.
[IO.File]::WriteAllText("$dir\KMode\desk.json",'{"Focus":true,"Offline":false,"Selected":{},"Delay":0}')
& $helper --memory DeskRam | Out-Null
if($LASTEXITCODE -ne 0 -or (Test-Path "$dir\KMode\cleanup.json")){throw 'Empty dashboard selection should not close anything'}
& $helper --session desk-2147483647 | Out-Null
if($LASTEXITCODE -ne 4 -or (Test-Path "$dir\restore.json")){throw 'Missing title must never arm the session'}
'Passed empty DeskRam and missing VODKA process checks'

function Wait-DeskState([string]$Expected){
 $deadline=[DateTime]::UtcNow.AddSeconds(16)
 do{
  # The monitor can replace the state file while the test is reading it.
  # Retry transient missing-file and sharing errors until the same deadline.
  try{
   if([IO.File]::ReadAllText("$dir\KMode\desk-active.txt") -eq $Expected){return}
  }catch [IO.IOException]{}
  Start-Sleep -Milliseconds 100
 }while([DateTime]::UtcNow -lt $deadline)
 throw "Missing state $Expected in $dir"
}
function Start-TestHold {
 $waiter=Start-Process -FilePath $helper -ArgumentList '--memory Activate' -WindowStyle Hidden -PassThru
 try{Wait-DeskState 'waiting'}
 catch{
  # End only this fixture's empty hold if a test times out.
  & $helper --memory Restore | Out-Null
  throw
 }
 $saved=Get-Content "$dir\restore.json" -Raw | ConvertFrom-Json
 if($saved.gameId -ne 0 -or $saved.apps.Count -or $saved.radios.Count -or $saved.wifi){throw 'Test hold was not inert'}
 return $waiter
}
function Assert-TestRestored($Watcher) {
 if(!$Watcher.WaitForExit(20000) -or $Watcher.ExitCode -ne 0){throw "Session failed to exit in $dir"}
 Wait-DeskState 'normal'
 if((Test-Path "$dir\restore.json") -or (Test-Path "$dir\restore.request") -or (Test-Path "$dir\KMode\desk-owner.txt")){throw 'Recovery files left behind'}
}
# A stale zero-PID journal from a prior exit should never masquerade as a live hold.
[IO.File]::WriteAllText("$dir\restore.json",'{"gameId":0,"wifi":"","apps":[],"radios":[]}')
$waiting=Start-TestHold
& $helper --memory Restore | Out-Null
Assert-TestRestored $waiting
'Passed stale journal recovery and cancellation while waiting'

[IO.File]::WriteAllText("$dir\Dummy.cs",@'
using System;
using System.IO;
using System.Threading;
class Dummy {
 static void Main(){
  string stop=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"done.fixture");
  for(int i=0;i<480&&!File.Exists(stop);i++)Thread.Sleep(100);
 }
}
'@)
& "$fx\csc.exe" /nologo /target:winexe "/out:$dir\vodka.exe" "$dir\Dummy.cs"
if($LASTEXITCODE){throw 'Dummy VODKA build failed'}
foreach($flow in 'direct','handoff'){
 if([IO.File]::Exists("$dir\done.fixture")){[IO.File]::Delete("$dir\done.fixture")}
 if($flow -eq 'handoff'){$watcher=Start-TestHold}
 $title=Start-Process -FilePath "$dir\vodka.exe" -ArgumentList ('run "'+$game+'\game_scarlett_master.exe" --execute --console series-s') -WindowStyle Hidden -PassThru
 try{
  $attach=Start-Process -FilePath $helper -ArgumentList ("--session desk-"+$title.Id) -WindowStyle Hidden -PassThru
  if($flow -eq 'direct'){$watcher=$attach}
  elseif(!$attach.WaitForExit(12000) -or $attach.ExitCode -ne 0){throw 'Handoff failed'}
  Wait-DeskState 'active'
  $saved=Get-Content "$dir\restore.json" -Raw | ConvertFrom-Json
  if($saved.gameId -ne $title.Id -or $saved.apps.Count -or $saved.radios.Count -or $saved.wifi){throw 'Title mismatch or test was not inert'}
  if($flow -eq 'direct'){
   & $helper --memory Restore | Out-Null
   Wait-DeskState 'normal'
   if($watcher.HasExited -or $title.HasExited -or (Test-Path "$dir\restore.json")){throw 'Restore must leave title and telemetry running'}
   & $helper --memory Activate | Out-Null
   Wait-DeskState 'active'
   if($title.HasExited -or !(Test-Path "$dir\restore.json")){throw 'Could not re-enable during gameplay'}
  }
 }finally{[IO.File]::WriteAllText("$dir\done.fixture","stop")}
 Assert-TestRestored $watcher
 if(!$title.WaitForExit(3000)){throw 'Title did not finish'}
 $budget=Get-Content -Raw -LiteralPath "$dir\KMode\Last game memory.txt"
 if($budget -notmatch 'Outside game below 8 GiB' -or $budget -notmatch 'Lowest available RAM'){throw 'No RAM summary'}
 "Passed VODKA $flow fixture with gameplay, memory report and restoration"
}
# Simulate an interrupted session after its owner has gone away. No user
# app PID is targeted and the monitor never terminates the game itself.
$token=[guid]::NewGuid().ToString('N')
[IO.File]::WriteAllText("$dir\KMode\desk-owner.txt",$token)
[IO.File]::WriteAllText("$dir\restore.json",'{"gameId":0,"apps":[],"radios":[]}')
& $helper --guard 2147483647 1 $token | Out-Null
if($LASTEXITCODE -ne 0 -or (Test-Path "$dir\restore.json") -or (Test-Path "$dir\KMode\desk-owner.txt")){throw 'Interrupted owner was not restored'}
'Passed guard recovery from interrupted monitor'

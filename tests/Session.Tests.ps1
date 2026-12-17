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

# Isolated, read-only sensor and lifetime checks. No real launcher is started.
# Run on 64-bit Windows using Windows PowerShell 5.1.
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$fx=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$work=Join-Path ([IO.Path]::GetTempPath()) ('gta-k-monitor-test-'+[guid]::NewGuid().ToString('N'))
$null=[IO.Directory]::CreateDirectory($work)
$monitor=Join-Path $work 'KMonitor.exe'
$stats=Join-Path $work 'KMode'
$sim=Join-Path $work 'bin\larp.exe'
$null=[IO.Directory]::CreateDirectory("$work\bin")
$source=Join-Path $work 'IdleFixture.cs'
$testLogFolder=Join-Path $work 'logs'
$null=[IO.Directory]::CreateDirectory($testLogFolder)
$log=Join-Path $testLogFolder 'play.log'
function Assert-Check([bool]$ok,[string]$label){if(!$ok){throw "Failure in $label"};"Passed $label"}
function Read-MonitorSample([string]$file){
 $stream=[IO.File]::Open((Join-Path $stats $file),'Open','Read',([IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete))
 $reader=[IO.StreamReader]::new($stream)
 try{return ($reader.ReadToEnd()|ConvertFrom-Json)}finally{$reader.Dispose()}
}
& "$fx\csc.exe" /nologo /platform:x64 /target:winexe /optimize+ /main:KModeMonitor.SessionHost /r:System.Management.dll /r:System.dll /r:System.Core.dll /r:System.Web.Extensions.dll "/out:$monitor" "$repo\src\Telemetry.cs" "$repo\src\SessionHost.cs" "$repo\src\DeskApps.cs" "$repo\src\DeskMemory.cs"
if($LASTEXITCODE){throw 'Monitor build failed'}
& $monitor --verify|Out-Null
if($LASTEXITCODE -ne 0 -and (Test-Path "$stats\monitor-error.txt")){Get-Content "$stats\monitor-error.txt"}
Assert-Check ($LASTEXITCODE -eq 0) 'hardware and log parser fixtures'
$desktop=Get-ChildItem -LiteralPath "$stats\QA" -Directory -Filter 'Telemetry-*'|Select-Object -First 1
$summary=Get-Content -Raw -LiteralPath "$($desktop.FullName)\KMode\last-run.json"|ConvertFrom-Json
Assert-Check ($summary.screen -eq '2560x1440' -and $summary.samples -eq 25 -and $summary.fps -eq 22 -and !$summary.tune) 'desktop PID, screen and raw runtime log'
Assert-Check ($summary.pipelineHitches -eq 1 -and $summary.worstPipelineWaitMs -eq 21.7 -and $summary.compileThrottled -and !$summary.error) 'pipeline waits and low-memory throttling'
Assert-Check ((Get-Content -Raw -LiteralPath "$($desktop.FullName)\Latest gameplay.txt") -notmatch 'deliberately-stale|obsolete-message|private-text') 'no raw desktop lines in gameplay report'
& $monitor --sample|Out-Null
$sample=Read-MonitorSample 'idle.json'
Assert-Check ($LASTEXITCODE -eq 0 -and $sample.ramFree -ge 0 -and $sample.cpu -ge 0 -and !$sample.active -and $sample.runner -eq 'desktop') 'idle preview'
# A local fixture writes one diagnostic and exits with a failure code.
[IO.File]::WriteAllText($source,'using System;using System.Threading;class IdleFixture{static int Main(){Thread.Sleep(800);Console.Error.WriteLine("[stderr] "+DateTime.UtcNow.ToString("o")+" ERROR DXGI_ERROR_DEVICE_HUNG private-text");Thread.Sleep(5700);return 2;}}')
& "$fx\csc.exe" /nologo /platform:x64 /target:exe "/out:$sim" $source
if($LASTEXITCODE){throw 'Fixture build failed'}
[IO.File]::WriteAllText("$work\game_scarlett_master.exe",'fixture')
[IO.File]::WriteAllText("$work\game-dir.txt",$work)
[IO.File]::WriteAllText("$work\options.ini","frame_rate = 30"+[Environment]::NewLine+"stream_budget = default")
[IO.File]::WriteAllText("$work\paths.json",(@{V=$work;A=$work;L=$work;Game=$work}|ConvertTo-Json))
[IO.File]::WriteAllText("$work\profiles.json",'{"Focus":false,"Offline":false,"Selected":{}}')
[IO.File]::WriteAllText((Join-Path $stats 'benchmark.request'),'test')
$child=Start-Process -FilePath $monitor -WindowStyle Hidden -ArgumentList @('--session','larp') -PassThru
$current=$null
for($i=0;$i -lt 24 -and !$child.HasExited;$i++){
 Start-Sleep -Milliseconds 250
 if(Test-Path "$stats\live.json"){
  $current=Read-MonitorSample 'live.json'
  if($current.error -eq 'Graphics device lost'){break}
 }
}
Assert-Check ($current.active -and $current.runner -eq 'larp' -and $current.error -eq 'Graphics device lost' -and $current.bench -eq 60) 'session handoff and live diagnosis'
Assert-Check ($child.WaitForExit(12000) -and $child.ExitCode -eq 0) 'session helper stops after the runner'
$end=Read-MonitorSample 'last-run.json'
$short=Read-MonitorSample 'benchmark.json'
Assert-Check ($end.crash -and !$end.active -and !$short.complete -and !(Test-Path "$stats\last-good.json")) 'unexpected exit and incomplete benchmark'
Assert-Check ((Get-Content -Raw -LiteralPath "$stats\last-run.json") -notlike '*private-text*') 'no raw log text in report'
Assert-Check ((Read-MonitorSample 'live.json').active -eq $false -and !(Test-Path "$work\restore.json")) 'no stale live status or recovery journal'
"QA output is in $work"

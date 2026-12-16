# Isolated, read-only sensor and lifetime checks. No real launcher is started.
# Run on 64-bit Windows using Windows PowerShell 5.1.
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$fx=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$work=Join-Path ([IO.Path]::GetTempPath()) ('gta-k-monitor-test-'+[guid]::NewGuid().ToString('N'))
$null=[IO.Directory]::CreateDirectory($work)
$monitor=Join-Path $work 'KMonitor.exe'
$stats=Join-Path $work 'KMode'
$sim=Join-Path $work 'larp.exe'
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
& "$fx\csc.exe" /nologo /platform:x64 /target:winexe /optimize+ /r:System.dll /r:System.Core.dll /r:System.Web.Extensions.dll "/out:$monitor" "$repo\src\Telemetry.cs"
if($LASTEXITCODE){throw 'Monitor build failed'}
& $monitor --verify|Out-Null
Assert-Check ($LASTEXITCODE -eq 0) 'hardware and log parser fixtures'
& $monitor --sample|Out-Null
$sample=Read-MonitorSample 'idle.json'
Assert-Check ($LASTEXITCODE -eq 0 -and $sample.ramFree -ge 0 -and $sample.cpu -ge 0 -and !$sample.active -and $sample.runner -eq 'desktop') 'idle preview'
# The fixture is just a sleeping process with a known name. It has no run
# arguments, no user game path and cannot activate the user-session watcher.
[IO.File]::WriteAllText($source,'using System.Threading; class IdleFixture { static int Main(string[] a){ Thread.Sleep(int.Parse(a[0])); return int.Parse(a[1]); } }')
& "$fx\csc.exe" /nologo /platform:x64 /target:winexe "/out:$sim" $source
if($LASTEXITCODE){throw 'Fixture build failed'}
@{L=$work}|ConvertTo-Json |Set-Content -LiteralPath "$work\paths.json" -Encoding UTF8
. "$repo\src\GameMode.ps1" -Action Library
$HomeDir=$work
$MonitorLog=Join-Path $work 'qa-log.txt'
$null=[IO.File]::WriteAllText((Join-Path $stats 'benchmark.request'),'test')
$fixture=Start-Process -FilePath $sim -WindowStyle Hidden -ArgumentList @('6500','2') -PassThru
$stamp=$fixture.StartTime.ToUniversalTime()
Start-SessionMonitor $fixture
Start-Sleep -Milliseconds 850
$msg='[stderr] '+[DateTime]::UtcNow.ToString('o')+' ERROR DXGI_ERROR_DEVICE_HUNG private-text'
[IO.File]::WriteAllLines($log,@($msg))
Start-Sleep -Milliseconds 2600
$current=Read-MonitorSample 'live.json'
Assert-Check ($current.active -and $current.runner -eq 'larp' -and $current.error -eq 'Graphics device lost' -and $current.bench -eq 60) 'watcher handoff and live diagnosis'
if(!$fixture.WaitForExit(8000)){throw 'Simulated runner did not finish'}
Start-Sleep -Milliseconds 1400
$end=Read-MonitorSample 'last-run.json'
$short=Read-MonitorSample 'benchmark.json'
Assert-Check ($end.crash -and !$end.active -and !$short.complete -and !(Test-Path "$stats\last-good.json")) 'unexpected exit and incomplete benchmark'
Assert-Check ((Get-Content -Raw -LiteralPath "$stats\last-run.json") -notlike '*private-text*') 'no raw log text in report'
$fakeParent=Start-Process -FilePath $sim -WindowStyle Hidden -ArgumentList @('2500','0') -PassThru
$fixture=Start-Process -FilePath $sim -WindowStyle Hidden -ArgumentList @('6200','0') -PassThru
$child=Start-Process -FilePath $monitor -WindowStyle Hidden -ArgumentList @('--watch',$fixture.Id,$fixture.StartTime.ToUniversalTime().Ticks,$fakeParent.Id) -PassThru
Assert-Check ($child.WaitForExit(5900) -and $child.ExitCode -eq 0 -and !$fixture.HasExited) 'monitor stops when watcher exits'
Assert-Check ((Read-MonitorSample 'live.json').active -eq $false) 'no stale live status'
$fixture.WaitForExit()
"QA output is in $work"

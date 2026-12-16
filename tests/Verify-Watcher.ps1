$ErrorActionPreference='Stop'
. "$PSScriptRoot\..\src\GameMode.ps1" -Action Library
$HomeDir=Join-Path ([IO.Path]::GetTempPath()) ('k-test-'+[guid]::NewGuid().ToString('N'))
$null=New-Item -ItemType Directory -Path $HomeDir -Force
$Journal=Join-Path $HomeDir 'test-restore.json'
$MonitorLog=Join-Path $HomeDir 'test.log'
function Assert-Result([bool]$good,[string]$label){if(!$good){throw "Failed $label"}; "Passed $label"}
$paths=[ordered]@{V=(Join-Path $HomeDir 'Runner A');L=(Join-Path $HomeDir 'Runner B');A=(Join-Path $HomeDir 'Launcher');Game=(Join-Path $HomeDir 'Game files')}
$paths|ConvertTo-Json|Set-Content -LiteralPath "$HomeDir\paths.json" -Encoding UTF8
Read-RunnerPaths
Assert-Result ($TitleExe -eq (Join-Path $paths.Game 'game_scarlett_master.exe')) 'configured title folder'
$play=' run "'+$TitleExe+'" --execute --console series-x'
Assert-Result (Test-Title $LarpExe ('"'+$LarpExe+'"'+$play) $Session) 'LarpCity'
Assert-Result (Test-Title $GameExe ('"'+$GameExe+'"'+$play) $Session) 'VODKA'
Assert-Result (Test-Title (Join-Path $HomeDir 'victory.exe') ('victory.exe'+$play) $Session) 'Americas standard runner'
Assert-Result (Test-Title (Join-Path $HomeDir 'xcl.exe') ('xcl.exe run "'+$paths.Game+'"') $Session) 'Americas folder runner'
Assert-Result (!(Test-Title (Join-Path $HomeDir 'xcl.exe') ('xcl.exe run "'+$HomeDir+'\Unrelated"') $Session)) 'unrelated game stays online'
Assert-Result (!(Test-Title (Join-Path $HomeDir 'AmericasLauncher.exe') 'AmericasLauncher.exe' $Session)) 'launchers stay online'
Assert-Result (!(Test-Title $LarpExe ('larp.exe prepare-shaders "'+$paths.Game+'"') $Session)) 'preparation stays online'
$script:opened=@();$script:closed=@();$script:online=$true
function Get-AppWindows([string]$Key){[pscustomobject]@{Id=$Key.Length;MainWindowHandle=$Key;Name=$Key}}
function Request-NormalClose($Window){$script:closed+=$Window.Name;return $true}
function Open-PreviousApp([string]$Key){$script:opened+=$Key}
function Read-Wifi {[pscustomobject]@{status='Connected';profile='Simulated'}}
function Get-ConnectedWifi{if($script:online){'Connected'}else{'Offline'}}
function Disconnect-GameWifi{$script:online=$false;return $true}
function Connect-GameWifi($Name){if($Name -ne 'Simulated'){throw 'Wrong network'};$script:online=$true;return $true}
function Start-Sleep{}
$game=[pscustomobject]@{Id=555;StartTime=Get-Date}
foreach($set in @(@($true,$true,$true,5),@($false,$true,$false,2),@($false,$false,$true,3),@($false,$false,$false,0))){
 $script:opened=@();$script:closed=@()
 @{Offline=$set[0];CloseApps=$set[1];Extra=$set[2]}|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $HomeDir 'profiles.json') -Encoding ascii
 $s=New-PlayRecord $game
 $seen=@{};Update-GameMode $s $seen;Update-GameMode $s $seen
 Assert-Result ($script:online -ne $set[0] -and $script:closed.Count -eq $set[3]) "network switch and $($set[3]) app requests"
 Restore-Previous
 Assert-Result ($script:online -and $script:opened.Count -eq $set[3] -and ![IO.File]::Exists($Journal)) 'clean restore'
}

foreach($focus in @($false,$true)){
 $script:opened=@();$script:closed=@();$script:online=$true
 @{Focus=$focus;Offline=$true;Delay=10;CloseApps=$true;Extra=$true;Selected=@{Chrome=$true;Edge=$true;Firefox=$true;Slack=$true;Telegram=$true;Brave=$true;explorer=$true;ChatGPT=$false}}|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $HomeDir 'profiles.json') -Encoding ascii
 $s=New-PlayRecord $game
 $seen=@{};Update-GameMode $s $seen;Update-GameMode $s $seen
 $n=if($focus){6}else{0}
 Assert-Result ($script:online -ne $focus -and $script:closed.Count -eq $n -and $script:closed -notcontains 'ChatGPT' -and $script:closed -notcontains 'explorer' -and $s.delay -eq ([int]$focus*10)) "K Mode $focus and individual choices"
 Restore-Previous
 Assert-Result ($script:online -and $script:opened.Count -eq $n -and ![IO.File]::Exists($Journal)) "Restore K Mode $focus"
}
$script:opened=@()
$record=New-PlayRecord $game
$null=[IO.Directory]::CreateDirectory("$HomeDir\KMode")
[IO.File]::WriteAllText("$HomeDir\KMode\cleanup.json",'{"apps":["Firefox","Chrome","bad-key","Chrome"]}')
Restore-Previous
Assert-Result ($script:opened.Count -eq 2 -and $script:opened -contains 'Chrome' -and $script:opened -contains 'Firefox' -and ![IO.File]::Exists("$HomeDir\KMode\cleanup.json")) 'cleanup merge and allow-list'
Write-RunReport ([datetime]::UtcNow) 'xcl'
Assert-Result (Test-Path -LiteralPath "$HomeDir\Latest gameplay.txt") 'Session history'
$stamp=[datetimeoffset]::Parse('2026-11-12T05:27:10Z').UtcDateTime
$GameLog=Join-Path $HomeDir 'fixture.log'
@'
[launcher] Play • V:\vodka.exe
[stdout] resolution     the title's output size this run: 2560x1440 from LARP_RESOLUTION
[stderr] 2026-11-12T05:27:14Z INFO larp_gpu::host: 29.2 fps, tick, 5000 draws/frame
[stderr] 2026-11-12T05:27:19Z INFO larp_gpu::host: times between presents over 150 frames: shortest 26.0 ms, median 33.3, 95th percentile 37.1, 99th 43.9, longest 111.1; total interval 5000000 us
[stderr] 2026-11-12T05:27:19Z INFO larp_gpu::host: 30.0 fps, test, 5223 draws/frame
[launcher] Play finished
'@|Set-Content -LiteralPath $GameLog -Encoding UTF8
Write-RunReport $stamp 'vodka'
$summary=[IO.File]::ReadAllText((Join-Path $HomeDir 'Latest gameplay.txt'))
Assert-Result ($summary -match '30[.,]0 real FPS' -and $summary -match 'Output 2560x1440' -and $summary -match '100 ms frame in 1 of 1') 'Play finished retains frame samples'
$csv=Join-Path $HomeDir ('KMode\Sessions\'+$stamp.ToLocalTime().ToString('yyyyMMdd-HHmmss')+'.csv')
Assert-Result ((Import-Csv $csv).real_fps -eq '30.00') 'CSV timing export'

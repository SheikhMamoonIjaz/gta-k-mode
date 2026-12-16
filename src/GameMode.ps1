# Game Mode for the signed-in user. Windows PowerShell 5.1 (64-bit).
# No service changes, elevated rights, process termination, or global input changes.
[CmdletBinding()]
param([ValidateSet('Watch','Status','Restore','Disable','Library')][string]$Action='Status')
$ErrorActionPreference='Stop'
$HomeDir=$PSScriptRoot
# Paths are refreshed when a candidate runner appears. A broken setup never
# authorizes closing windows or disconnecting a network.
function Read-RunnerPaths {
 $script:GameExe=$null;$script:LarpExe=$null;$script:TitleExe=$null
 $script:GameLog='';$script:LarpLog=''
 try{
  $file=Join-Path $HomeDir 'paths.json'
  if(![IO.File]::Exists($file)){return}
  $paths=[IO.File]::ReadAllText($file)|ConvertFrom-Json
  if($paths.Game -match '^[A-Za-z]:[\\/]'){$script:TitleExe=Join-Path $paths.Game 'game_scarlett_master.exe'}
  elseif($paths.A -match '^[A-Za-z]:[\\/]'){$script:TitleExe=Join-Path $paths.A 'game\game_scarlett_master.exe'}
  if($paths.V -match '^[A-Za-z]:[\\/]'){
   $script:GameExe=Join-Path $paths.V 'vodka.exe'
   $script:GameLog=Join-Path $paths.V 'logs\launcher.log'
   if($paths.VLog -match '^[A-Za-z]:[\\/]'){$script:GameLog=$paths.VLog}
  }
  if($paths.L -match '^[A-Za-z]:[\\/]'){
   $script:LarpExe=Join-Path $paths.L 'bin\larp.exe'
   $script:LarpLog=Join-Path $paths.L 'logs\play.log'
  }
 }catch{$script:TitleExe=$null}
}
Read-RunnerPaths
$WifiName='Wi-Fi'
$Netsh=Join-Path $env:SystemRoot 'System32\netsh.exe'
$WatchLock='Local\VODKA_GameMode_Watcher_v1'
$Session=[Diagnostics.Process]::GetCurrentProcess().SessionId
$Journal=Join-Path $HomeDir 'restore.json'
$MonitorLog=Join-Path $HomeDir 'game-mode.log'
$Request=Join-Path $HomeDir 'restore.request'
$DisableFlag=Join-Path $HomeDir 'disabled.flag'
$Alive=Join-Path $HomeDir 'watcher.pid'
$Link=Join-Path ([Environment]::GetFolderPath('Startup')) 'VODKA Game Mode.lnk'
$Utf8=[Text.UTF8Encoding]::new($false)
$Chrome=Join-Path $env:ProgramFiles 'Google\Chrome\Application\chrome.exe'
$Apps=[ordered]@{
 Chrome=@{process='chrome'; path=$Chrome; kind='browser'}
 ChatGPT=@{process='ChatGPT'; path="$env:ProgramFiles\WindowsApps\OpenAI.Codex_*__2p2nqsd0c76g0\app\ChatGPT.exe"; kind='packaged'; id='OpenAI.Codex_2p2nqsd0c76g0!App'}
 Teams=@{process='ms-teams'; path="$env:ProgramFiles\WindowsApps\MSTeams_*__8wekyb3d8bbwe\ms-teams.exe";kind='packaged';id='MSTeams_8wekyb3d8bbwe!MSTeams'}
 Spotify=@{process='Spotify';path="$env:ProgramFiles\WindowsApps\SpotifyAB.SpotifyMusic_*__zpdnekdrzrea0\Spotify.exe";kind='packaged';id='SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify'}
 Edge=@{process='msedge';path=(Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft\Edge\Application\msedge.exe');kind='desktop'}
 Firefox=@{process='firefox';path="$env:ProgramFiles\Mozilla Firefox\firefox.exe";kind='desktop'}
 Brave=@{process='brave';path="$env:ProgramFiles\BraveSoftware\Brave-Browser\Application\brave.exe";kind='desktop'}
 Telegram=@{process='Telegram';path="$env:APPDATA\Telegram Desktop\Telegram.exe";kind='desktop'}
 Slack=@{process='slack';path="$env:LOCALAPPDATA\slack\app-*\slack.exe";kind='desktop'}
 Discord=@{process='Discord';path="$env:LOCALAPPDATA\Discord\app-*\Discord.exe";kind='discord'}
}
function Write-GameNote([string]$Message){
 try{[IO.File]::AppendAllText($MonitorLog,((Get-Date -Format 'yyyy-MM-dd HH:mm:ss')+'  '+$Message+[Environment]::NewLine),$Utf8)}catch{}
}
function Save-Progress($Record){
 $tmp=$Journal+'.writing'
 [IO.File]::WriteAllText($tmp,($Record|ConvertTo-Json -Compress -Depth 5),$Utf8)
 if([IO.File]::Exists($Journal)){[IO.File]::Replace($tmp,$Journal,($Journal+'.previous'));[IO.File]::Delete($Journal+'.previous')}else{[IO.File]::Move($tmp,$Journal)}
}
function Get-FreeMiB {
 try { $ctr=[Diagnostics.PerformanceCounter]::new('Memory','Available MBytes','',$true)
 try {return [int]$ctr.NextValue()}finally{$ctr.Dispose()} } catch {return -1}
}
function Test-Title([string]$File,[string]$ArgsText,[int]$UserSession){
 if(!$TitleExe -or !$File -or $Session -ne $UserSession){return $false}
 if($File -eq $TitleExe){return $true}
 if(!$ArgsText){return $false}
 $argline=$ArgsText.Replace('/','\').Replace('\\?\','')
 if($argline -match '\bprepare-shaders\b'){return $false}
 $name=[IO.Path]::GetFileName($File)
 if($File -notin @($GameExe,$LarpExe) -and $name -notin @('victory.exe','gta6rt.exe','leila.exe','xcl.exe')){return $false}
 if($name -eq 'xcl.exe'){
  $folder=[regex]::Escape([IO.Path]::GetDirectoryName($TitleExe))
  return ($argline -match ('(?i)(?:^|\s)"?run"?\s+"?'+$folder+'\\?"?(?=\s|$)'))
 }
 $pattern='(?i)(?:^|\s)"?run"?\s+"?'+[regex]::Escape($TitleExe)+'"?(?=\s|$)'
 return ($argline -match $pattern -and $argline -match '(?:^|\s)"?--execute"?(?:\s|$)')
}
function Find-Game {
 $refreshed=$false
 foreach($name in 'vodka','larp','victory','xcl','gta6rt','leila','game_scarlett_master'){
  foreach($g in [Diagnostics.Process]::GetProcessesByName($name)){
   try{
    if($g.SessionId -ne $Session){continue}
    if(!$refreshed){Read-RunnerPaths;$refreshed=$true}
    if(!$TitleExe){return}
    $row=Get-CimInstance -ClassName Win32_Process -Filter ("ProcessId = "+$g.Id) -Property CommandLine,ExecutablePath,SessionId -OperationTimeoutSec 4
    if((Test-Title $row.ExecutablePath $row.CommandLine $row.SessionId) -and !$g.HasExited){return $g}
   }catch{}
  }
 }
}
function Read-ModeOptions {
 $file=Join-Path $HomeDir 'profiles.json'
 if([IO.File]::Exists($file)){
  try{
   $o=[IO.File]::ReadAllText($file)|ConvertFrom-Json
   if($o.PSObject.Properties['Focus'] -and $o.Focus -isnot [bool]){throw 'Invalid mode'}
   if($o.CloseApps -is [bool] -and $o.Extra -is [bool] -and $o.Offline -is [bool]){return $o}
  }catch{}
  Write-GameNote 'Cannot read the mode options. Leaving apps and network unchanged.'
  return [pscustomobject]@{Offline=$false;CloseApps=$false;Extra=$false}
 }
 return [pscustomobject]@{Offline=$false;CloseApps=$false;Extra=$false}
}
function Get-AppWindows([string]$Key){
 $spec=$Apps[$Key]
 if(!$spec){return}
 foreach($proc in [Diagnostics.Process]::GetProcessesByName($spec.process)){
  try {
   if($proc.SessionId -ne $Session -or $proc.MainWindowHandle -eq [IntPtr]::Zero){continue}
   if($proc.MainModule.FileName -like $spec.path){$proc}
  }catch{}
 }
}
function Get-ConnectedWifi {
 # Only the original physical adapter, not Bluetooth, USB, VPN or virtual adapters.
 $iface=[Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces()|Where-Object {$_.Name -eq $WifiName -and $_.NetworkInterfaceType -eq 'Wireless80211'}|Select-Object -First 1
 if(!$iface){return 'Unavailable'}
 if($iface.OperationalStatus -eq 'Up'){return 'Connected'}
 return 'Offline'
}
function Read-Wifi {
 $connection=Get-ConnectedWifi
 if($connection -ne 'Connected'){return [pscustomobject]@{status=$connection;profile=''}}
 $info=(& $Netsh wlan show interfaces 2>$null |Out-String)
 $blocks=[regex]::Split($info,'(?m)(?=^[ \t]*Name[ \t]*:)')
 foreach($block in $blocks){
  if($block -match ('(?im)^[ \t]*Name[ \t]*:[ \t]*'+[regex]::Escape($WifiName)+'[ \t]*\r?$') -and $block -match '(?im)^[ \t]*Profile[ \t]*:[ \t]*(.+?)\s*$'){
   $name=$Matches[1].Trim()
   if($name -and $name -notmatch '["\x00-\x1f]' -and $name.Length -le 255){
    return [pscustomobject]@{status='Connected';profile=$name}
   }
  }
 }
 return [pscustomobject]@{status='Unknown';profile=''}
}
function Disconnect-GameWifi {
 $null=& $Netsh wlan disconnect "interface=$WifiName" 2>$null
 return ($LASTEXITCODE -eq 0)
}
function Connect-GameWifi([string]$Name){
 if(!$Name -or $Name.Length -gt 255 -or $Name -match '["\x00-\x1f]'){return $false}
 $null=& $Netsh wlan connect "name=$Name" "interface=$WifiName" 2>$null
 return ($LASTEXITCODE -eq 0)
}
function Open-PreviousApp([string]$Key){
 $spec=$Apps[$Key]
 if(!$spec){return}
 if(@(Get-AppWindows $Key).Count -gt 0){return}
 if($spec.kind -in 'discord','desktop'){
  $client=Get-ChildItem -Path $spec.path -File -ErrorAction SilentlyContinue|Sort-Object LastWriteTime -Descending|Select-Object -First 1
  if(!$client){throw "$Key unavailable"}
  Start-Process -FilePath $client.FullName -WindowStyle Normal
 }elseif($spec.kind -eq 'browser'){
  if(!(Test-Path -LiteralPath $Chrome -PathType Leaf)){throw 'Browser missing'}
  Start-Process -FilePath $Chrome -ArgumentList '--restore-last-session' -WindowStyle Normal
 }else{
  Start-Process -FilePath "$env:SystemRoot\explorer.exe" -ArgumentList ('shell:AppsFolder\'+$spec.id) -WindowStyle Normal
 }
}
function Request-NormalClose($Window){return $Window.CloseMainWindow()}
function Update-GameMode($State,$Seen){
 foreach($key in $Apps.Keys){
  if($State.allowed -notcontains $key){continue}
  foreach($window in @(Get-AppWindows $key)){
   try{
    $tag="$($window.Id):$($window.MainWindowHandle)"
    if($Seen.ContainsKey($tag)){continue}
    $Seen[$tag]=$true
    $new=($State.apps -notcontains $key)
    if($new){$State.apps=@($State.apps)+$key;Save-Progress $State}
    if(Request-NormalClose $window){Write-GameNote "Asked $key to close normally."}
    elseif($new){$State.apps=@($State.apps|Where-Object {$_ -ne $key}); Save-Progress $State}
   }catch{Write-GameNote "Could not request a normal close for $key."}
  }
 }
 if($State.wifiManaged -and (Get-ConnectedWifi) -eq 'Connected'){
  try{
   if(Disconnect-GameWifi){Write-GameNote 'Requested Wi-Fi disconnection.'}
   else{Write-GameNote 'Windows declined Wi-Fi disconnection.'}
  }catch{Write-GameNote 'Wi-Fi disconnection failed.'}
 }
}
function Restore-Previous {
 $gate=[Threading.Mutex]::new($false,'Local\GTA_K_Mode_Memory_v1')
 $held=$false
 try{
  try{$held=$gate.WaitOne(30000)}catch [Threading.AbandonedMutexException]{$held=$true}
  if($held){Restore-PreviousCore}else{Write-GameNote 'Memory tools busy. Retry Restore.'}
 }finally{if($held){$gate.ReleaseMutex()};$gate.Dispose()}
}
function Restore-PreviousCore {
 if(![IO.File]::Exists($Journal)){return}
 $s=[IO.File]::ReadAllText($Journal)|ConvertFrom-Json
 $failed=$false
 $cleanup=Join-Path $HomeDir 'KMode\cleanup.json'
 $merged=$false
 if([IO.File]::Exists($cleanup)){
  try{
   $prior=[IO.File]::ReadAllText($cleanup)|ConvertFrom-Json
   if($null -eq $prior.PSObject.Properties['apps']){throw 'No restore list'}
   foreach($key in $Apps.Keys){
    if($prior.apps -contains $key -and $s.apps -notcontains $key){$s.apps=@($s.apps)+$key}
   }
   Save-Progress $s
   $merged=$true
   try{[IO.File]::Delete($cleanup);$merged=$false}catch{}
  }catch{Write-GameNote 'Cleanup list unreadable. Use the memory page to restore apps.'}
 }
 if($s.wifiManaged -and $s.profile){
  try{
   if((Get-ConnectedWifi) -ne 'Connected'){
    for($r=0;$r -lt 3;$r++){
     $ok=Connect-GameWifi $s.profile
     if($ok){Start-Sleep -Milliseconds 1800}else{Start-Sleep -Milliseconds 600}
     if((Get-ConnectedWifi) -eq 'Connected'){break}
    }
   }
   if((Get-ConnectedWifi) -eq 'Connected'){
    Write-GameNote 'Wi-Fi connection is up.'
    $s.wifiManaged=$false
   }else{$failed=$true;Write-GameNote 'Hotspot not available. Use Restore Wi-Fi and Apps to retry.'}
  }catch{$failed=$true;Write-GameNote 'Wi-Fi restore pending.'}
 }
 foreach($key in @($s.apps)){
  try{
   if($Apps.Contains($key)){Open-PreviousApp $key; Write-GameNote "Restored or already open: $key."}
   $s.apps=@($s.apps|Where-Object {$_ -ne $key})
  }catch{$failed=$true;Write-GameNote "Restore pending for $key."}
 }
 if($merged -and !@($s.apps).Count){
  try{[IO.File]::Delete($cleanup)}catch{Write-GameNote 'Could not clear the restored cleanup list.'}
 }
 if($failed){Save-Progress $s}else{[IO.File]::Delete($Journal); Write-GameNote 'Restore complete.'}
}
function New-PlayRecord($Game) {
 $o=Read-ModeOptions
 $allowed=@()
 $focus=(!$o.PSObject.Properties['Focus'] -or $o.Focus -eq $true)
 $delay=0
 if($focus){
  if($o.Selected){
   foreach($key in $Apps.Keys){
    $item=$o.Selected.PSObject.Properties[$key]
    if($item -and $item.Value -is [bool] -and $item.Value){$allowed+=$key}
   }
  }else{
   if($o.CloseApps){$allowed+=@('Chrome','ChatGPT')}
   if($o.Extra){$allowed+=@('Teams','Spotify','Discord')}
  }
  if($o.Delay -in 0,5,10,20){$delay=[int]$o.Delay}
 }
 $w=if($focus -and $o.Offline){Read-Wifi}else{[pscustomobject]@{status='Off';profile=''}}
 if($w.status -eq 'Unknown'){Write-GameNote 'Could not read current Wi-Fi profile. Keeping connection available for recovery.'}
 $s=[pscustomobject]@{delay=$delay;focus=$focus;allowed=$allowed;gameId=$Game.Id;start=$Game.StartTime.ToUniversalTime().ToString('o');apps=@();wifiManaged=($w.status -eq 'Connected' -and [bool]$w.profile);profile=$w.profile}
 Save-Progress $s
 return $s
}
function Save-RunSummary([datetime]$StartUtc,[string[]]$Lines){
 $folder=Join-Path $HomeDir 'KMode\Sessions'
 $null=[IO.Directory]::CreateDirectory($folder)
 $file=Join-Path $folder ($StartUtc.ToLocalTime().ToString('yyyyMMdd-HHmmss')+'.txt')
 [IO.File]::WriteAllLines($file,$Lines,$Utf8)
 [IO.File]::WriteAllLines((Join-Path $HomeDir 'Latest gameplay.txt'),$Lines,$Utf8)
}
function Write-RunReport([datetime]$StartUtc,[string]$Runner='vodka'){
 $label='VODKA'
 if($Runner -eq 'larp'){
  $label='LarpCity'; $GameLog=$LarpLog
  Start-Sleep -Milliseconds 850
 }elseif($Runner -ne 'vodka'){
  Save-RunSummary $StartUtc @("Project Americas  /  $Runner","Started $($StartUtc.ToLocalTime())",'No compatible FPS log for this runner.')
  return
 }
 # Read only the recent part of this title's own log, and only after leaving game mode.
 if(![IO.File]::Exists($GameLog)){Save-RunSummary $StartUtc @("$label  /  $($StartUtc.ToLocalTime())","No gameplay log found.");return}
 $f=[IO.File]::Open($GameLog,'Open','Read',([IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete))
 try{
  $bytes=[Math]::Min([long](32MB),$f.Length)
  $null=$f.Seek(-$bytes,[IO.SeekOrigin]::End)
  $reader=[IO.StreamReader]::new($f)
  try{$text=$reader.ReadToEnd()}finally{$reader.Dispose()}
 }finally{$f.Dispose()}
 # Play finished is the end marker. Only a Play record naming the executable starts a run.
 $markers=[regex]::Matches($text,'(?im)^\[launcher\] Play [^\r\n]*\.exe[ \t]*\r?$')
 if($markers.Count){$text=$text.Substring($markers[$markers.Count-1].Index)}
 $size='';$picture=''
 if($text -match "output size this run: (\d+x\d+)"){$size=$Matches[1]}
 if($text -match '(?m)^\[stdout\] settings\s+.*?options set: ([^\r\n]+)'){
  $picture=([regex]::Matches($Matches[1],'\b(?:frame_rate|frame_generation|upscaler_mode|crowd_density|traffic_density|draw_scale|reflex)=[^,\r\n]+')|ForEach-Object {$_.Value}) -join ', '
 }
 $peakVram=0;$vramBudget=0;$low=0;$long=0;$worst=0.0;$p95=0.0;$p95s=[Collections.Generic.List[double]]::new()
 $under1=0;$ramCount=0;$logSamples=[Collections.Generic.List[string]]::new()
 $logSamples.Add('local_time,real_fps,p95_ms,max_ms,draws_per_frame,free_ram_mib')
 $currentMem=$null
 $n=0;$frames=0L;$us=0L;$near=0;$min=1e9;$max=0.0;$prev=0;$last=$null
 $count=0;$ticks=0;$t=$null;$minRam=[int]::MaxValue;$checks=0;$fg=0
 foreach($line in ($text -split "\r?\n")){
  if($line -notmatch '(?:times between presents over |host: [0-9.]+ fps,|pc_ram_free_mb=|DLSS frame generation: running)'){continue}
  if($line -notmatch '\b(\d{4}-\d\d-\d\dT[\d:.]+Z)'){continue}
  $utc=[datetimeoffset]::Parse($Matches[1],[cultureinfo]::InvariantCulture).UtcDateTime
  if($utc -lt $StartUtc){continue}
  if($line -match 'times between presents over (\d+) frames: .*total interval (\d+) us'){
    $count=[long]$Matches[1];$ticks=[long]$Matches[2];$t=$utc
    $peak=0.0;$p95=0.0
    if($line -match '95th percentile ([\d.]+), 99th [\d.]+, longest ([\d.]+)'){$p95=[double]$Matches[1];$peak=[double]$Matches[2]}
    continue
  }
  if($line -match 'pc_ram_free_mb=(\d+)'){
   $currentMem=[int]$Matches[1];$minRam=[Math]::Min($minRam,$currentMem);$ramCount++
   if($currentMem -lt 1024){$under1++}
   if($line -match 'card_mb=(\d+) budget_mb=(\d+)' -and [int]$Matches[1] -gt $peakVram){$peakVram=[int]$Matches[1];$vramBudget=[int]$Matches[2]}
   continue
  }
  if($line -match 'DLSS frame generation: running status=0x0 presented_each=(\d+)'){
    $checks++;if($Matches[1] -eq '2'){$fg++};continue
  }
  if($line -match 'host: [\d.]+ fps,.*? (\d+) draws/frame'){
   $draws=[int]$Matches[1]
   if($prev -ge 2000 -and $draws -ge 2000 -and $last -and ($utc-$last).TotalSeconds -le 8 -and $t -and [Math]::Abs(($utc-$t).TotalSeconds) -lt 1 -and $ticks -gt 0){
    $rate=1000000.0*$count/$ticks
    $frames+=$count;$us+=$ticks;$n++
    if($rate -ge 29.5){$near++}
    if($rate -lt 25){$low++}
    if($peak -ge 100){$long++}
    if($peak -gt $worst){$worst=$peak}
    if($p95 -gt 0){$p95s.Add($p95)}
    $logSamples.Add([string]::Format([cultureinfo]::InvariantCulture,'{0:yyyy-MM-dd HH:mm:ss},{1:F2},{2:F1},{3:F1},{4},{5}',[object[]]@($utc.ToLocalTime(),$rate,$p95,$peak,$draws,$currentMem)))
    if($rate -lt $min){$min=$rate};if($rate -gt $max){$max=$rate}
   }
   $last=$utc;$prev=$draws;$t=$null
  }
 }
 if($n -eq 0){Save-RunSummary $StartUtc @("$label  /  $($StartUtc.ToLocalTime())","Too little sustained gameplay to measure FPS.");return}
 $avg=1000000.0*$frames/$us
 $report=@("$label gameplay starting $($StartUtc.ToLocalTime().ToString('yyyy-MM-dd HH:mm:ss'))",
  ('{0:N1} real FPS over {1:N0} seconds. Measured from logged presentation intervals.' -f $avg,($us/1000000.0)),
  ('Five-second intervals ranged from {0:N1} to {1:N1} real FPS. {2} of {3} averaged at least 29.5 FPS.' -f $min,$max,$near,$n),
  $(if($checks){"DLSS reported 2x on $fg of $checks status checks."}else{'No DLSS status samples.'}),
  'Displayed FPS was not independently measured. A steady 60 at 2x needs a steady 30 real FPS.',
  'Includes intervals with at least 2,000 draw calls per frame twice in succession. Routes and cutscenes affect results.')
 if($minRam -ne [int]::MaxValue){$report+="Lowest free system RAM logged during the session was $minRam MiB."}
 if($size){$report+="Output $size."}
 if($picture){$report+="At launch $picture."}
 if($ramCount){$report+="Below 1 GiB free in $under1 of $ramCount system RAM samples."}
 if($peakVram){$report+="Peak logged card use $peakVram MiB. Budget at that sample was $vramBudget MiB."}
 $report+="Below 25 real FPS in $low of $n samples."
 if($p95s.Count){
  $p95s.Sort()
  $report+="At least one 100 ms frame in $long of $n samples. Worst observed frame $worst ms."
  $report+="Median of five-second p95 frame times $($p95s[[int][Math]::Floor($p95s.Count/2)]) ms."
 }
 Save-RunSummary $StartUtc $report
 $archive=Join-Path $HomeDir 'KMode\Sessions'
 [IO.File]::WriteAllLines((Join-Path $archive ($StartUtc.ToLocalTime().ToString('yyyyMMdd-HHmmss')+'.csv')),$logSamples.ToArray(),$Utf8)
 Write-GameNote $report[1]
}
function Clear-Request {
 if([IO.File]::Exists($Request)){[IO.File]::Delete($Request)}
}
function Test-ExitMode {
 return ([IO.File]::Exists($Request) -or [IO.File]::Exists($DisableFlag))
}
function Start-GameSession($Game){
 $seen=@{}
 $started=$Game.StartTime.ToUniversalTime()
 $timer=[Diagnostics.Stopwatch]::StartNew()
 $recorded=$false
 try{
  if([IO.File]::Exists($Journal)){
   $state=[IO.File]::ReadAllText($Journal)|ConvertFrom-Json
   if($state.gameId -ne $Game.Id -or $state.start -ne $started.ToString('o')){
    Restore-Previous
    if([IO.File]::Exists($Journal)){Write-GameNote 'Previous restore still pending. Skipping new changes.';return}
    $state=New-PlayRecord $Game
   }
  }else{$state=New-PlayRecord $Game}
  Write-GameNote "Game detected. K Mode: $($state.focus). Before play: $(Get-FreeMiB) MiB free."
  while(!$Game.HasExited -and !(Test-ExitMode)){
   $left=[int]$state.delay - $timer.Elapsed.TotalSeconds
   if($left -gt 0){$null=$Game.WaitForExit([int][math]::Min(1000,[math]::Ceiling($left*1000)));continue}
   if($state.focus -ne $false){Update-GameMode $state $seen}
   if(!$recorded -and $timer.Elapsed.TotalSeconds -ge 12){
    Write-GameNote "After 12 seconds with the game loading: $(Get-FreeMiB) MiB free. Wi-Fi: $(Get-ConnectedWifi)."
    $recorded=$true
   }
   for($i=0;$i -lt 6;$i++){if((Test-ExitMode) -or $Game.WaitForExit(1000)){break}}
  }
 }finally{
  if($Game.HasExited){Write-GameNote 'Game exited.'}else{Write-GameNote 'Leaving offline mode early.'}
  Restore-Previous
  Clear-Request
 }
}
function Start-SessionMonitor($Game) {
 # The child holds read-only process handles and exits with either parent.
 try{
  $monitor=Join-Path $HomeDir 'KMonitor.exe'
  if(![IO.File]::Exists($monitor)){Write-GameNote 'KMonitor missing. Gameplay reports will still be available.';return}
  $token=$Game.StartTime.ToUniversalTime().Ticks
  $null=Start-Process -FilePath $monitor -WorkingDirectory $HomeDir -WindowStyle Hidden -ArgumentList @('--watch',$Game.Id,$token,$PID)
 }catch{Write-GameNote 'Live monitor did not start.'}
}
function Start-Watcher {
 $lock=[Threading.Mutex]::new($false,$WatchLock)
 $owner=$false
 try{
  try{$owner=$lock.WaitOne(0)}catch [Threading.AbandonedMutexException]{$owner=$true}
  if(!$owner){return}
  if([IO.File]::Exists($DisableFlag)){Restore-Previous;return}
  if([IO.File]::Exists($MonitorLog) -and ([IO.FileInfo]$MonitorLog).Length -gt 1MB){
   [IO.File]::Copy($MonitorLog,$MonitorLog+'.old',$true);[IO.File]::WriteAllText($MonitorLog,'')
  }
  [IO.File]::WriteAllText($Alive,[string]$PID)
  Write-GameNote 'Watching for VODKA, LarpCity and Project Americas gameplay in this Windows session.'
  $first=$true
  while(![IO.File]::Exists($DisableFlag)){
   try{
    $g=Find-Game
    if($g){$runnerName=$g.ProcessName;$sessionStart=$g.StartTime.ToUniversalTime();Start-SessionMonitor $g}
    if([IO.File]::Exists($Request)){
      Restore-Previous;Clear-Request
    }elseif($g){
      try{Start-GameSession $g}catch{Write-GameNote ('Session ended with '+$_.Exception.GetType().Name);Restore-Previous}
    }elseif($first -and [IO.File]::Exists($Journal)){Restore-Previous}
    $first=$false
    if($g){
     # If the user requested an early restore, leave that process online.
     while(!$g.HasExited -and ![IO.File]::Exists($DisableFlag)){
      if([IO.File]::Exists($Request)){Restore-Previous;Clear-Request}
      $null=$g.WaitForExit(1800)
     }
     if($g.HasExited){
      try{Write-RunReport $sessionStart $runnerName}catch{Write-GameNote 'Session report could not be read.'}
     }
     $g.Dispose()
    }
   }catch{Write-GameNote ('Watcher retry: '+$_.Exception.GetType().Name);Start-Sleep -Seconds 5}
   Start-Sleep -Milliseconds 2200
  }
 }finally{
  if($owner){
    try{Restore-Previous;Clear-Request}finally{
      [IO.File]::Delete($Alive);$lock.ReleaseMutex()
    }
  }
  $lock.Dispose()
 }
}
function Test-Watching {
 try{$m=[Threading.Mutex]::OpenExisting($WatchLock);$m.Dispose();return $true}catch{return $false}
}
switch($Action){
 'Watch' {Start-Watcher}
 'Restore' {
  if(Test-Watching){[IO.File]::WriteAllText($Request,'Restore this session')}else{Restore-Previous}
 }
 'Disable' {
  [IO.File]::WriteAllText($DisableFlag,'Disabled by user')
  if([IO.File]::Exists($Link)){
   $entry=(New-Object -ComObject WScript.Shell).CreateShortcut($Link)
   if($entry.Arguments.Contains($PSCommandPath)){[IO.File]::Delete($Link)}
  }
  if(!(Test-Watching)){Restore-Previous}
 }
 'Status' {
  $w=Read-Wifi
  $open=@(foreach($key in $Apps.Keys){if(@(Get-AppWindows $key).Count){$key}})
  [pscustomobject]@{Watching=Test-Watching;AutomaticAtSignIn=[IO.File]::Exists($Link);GameActive=[bool](Find-Game);EligibleWindows=$open -join ', ';Wifi=$w.status;ProfileDetected=[bool]$w.profile;RestorePending=[IO.File]::Exists($Journal);FreeMiB=Get-FreeMiB}
 }
}

# Optional memory tools. Windows PowerShell 5.1 x64, current user only.
# Test loads the functions for the mock suite without making a cleanup request.
[CmdletBinding()]
param([ValidateSet('Ram','Vram','Restore','Test')][string]$Task='Test')
$ErrorActionPreference='Stop'
. "$PSScriptRoot\GameMode.ps1" -Action Library

$MemoryLock='Local\GTA_K_Mode_Memory_v1'

function Write-MemoryText([string]$File,[string]$Value){
 $tmp=$File+'.'+[guid]::NewGuid().ToString('N')+'.writing'
 try{
  [IO.File]::WriteAllText($tmp,$Value,$Utf8)
  # Live status may be open briefly in the dashboard.
  for($attempt=0;$attempt -lt 4;$attempt++){
   try{
    if([IO.File]::Exists($File)){
     # PowerShell 5.1 casts a plain null to an invalid empty backup path.
     [IO.File]::Replace($tmp,$File,[System.Management.Automation.Language.NullString]::Value)
    }else{[IO.File]::Move($tmp,$File)}
    break
   }catch [IO.IOException]{
    if($attempt -eq 3){throw}
    Start-Sleep -Milliseconds 40
   }
  }
 }finally{if([IO.File]::Exists($tmp)){[IO.File]::Delete($tmp)}}
}

function Read-CleanupApps([string]$File){
 if(![IO.File]::Exists($File)){return}
 $data=[IO.File]::ReadAllText($File)|ConvertFrom-Json
 if($data.apps -isnot [array]){throw 'Invalid restore list'}
 # Only canonical keys from the watcher. Never interpret a file path as an app.
 foreach($key in $Apps.Keys){if($data.apps -contains $key){$key}}
}

function Save-CleanupApps([string]$File,[string[]]$Keys){
 if(!$Keys.Count){[IO.File]::Delete($File);return}
 Write-MemoryText $File (@{apps=@($Keys)}|ConvertTo-Json -Compress)
}

function Get-CleanupSelection {
 $file=Join-Path $HomeDir 'profiles.json'
 if(![IO.File]::Exists($file)){return}
 $profile=[IO.File]::ReadAllText($file)|ConvertFrom-Json
 if($profile.Selected -isnot [pscustomobject]){return}
 foreach($key in $Apps.Keys){
  $choice=$profile.Selected.PSObject.Properties[$key]
  if($choice -and $choice.Value -is [bool] -and $choice.Value){$key}
 }
}

function Get-VideoCounters {
 Get-CimInstance -ClassName Win32_PerfFormattedData_GPUPerformanceCounters_GPUProcessMemory -Property Name,DedicatedUsage -OperationTimeoutSec 5 -ErrorAction Stop
}

function Get-VideoProcesses([string]$Name){
 Get-Process -Name $Name -ErrorAction SilentlyContinue
}

function Get-VideoPaths([string[]]$Keys){
 # Chromium and similar apps use separate renderer processes. Require the
 # same session and allow-listed executable as the visible app window.
 $pids=@{}
 $readable=$false
 foreach($row in @(Get-VideoCounters)){
  if($null -eq $row.DedicatedUsage -or $row.Name -notmatch '^pid_([0-9]+)_'){continue}
  $readable=$true
  if([uint64]$row.DedicatedUsage -gt 0){$pids[[int]$Matches[1]]=$true}
 }
 if(!$readable){throw 'No GPU counters'}
 $paths=@{}
 foreach($key in $Keys){
  $spec=$Apps[$key]
  foreach($proc in @(Get-VideoProcesses $spec.process)){
   try{
    if($proc.SessionId -ne $Session -or !$pids.ContainsKey([int]$proc.Id)){continue}
    $path=$proc.MainModule.FileName
    if($path -and $path -like $spec.path){$paths[$path]=$true}
   }catch{}
  }
 }
 return $paths
}

function Restore-CleanupApps([string]$File,[string[]]$Saved){
 if([IO.File]::Exists($Journal)){return 'Use Restore now to bring back apps and Wi-Fi together.'}
 if(Find-Game){return 'Finish your game before reopening these apps.'}
 if(!$Saved.Count){return 'No apps are waiting to reopen.'}
 $pending=@($Saved)
 foreach($key in $Saved){
  try{Open-PreviousApp $key}catch{continue}
  $pending=@($pending|Where-Object {$_ -ne $key})
  Save-CleanupApps $File $pending
 }
 if($pending.Count){return 'Could not reopen '+($pending -join ', ')+'. Try Restore again.'}
 return 'Sent reopen requests. Apps may reopen on their home screen.'
}

function Invoke-MemoryWork([string]$Kind,[string]$File){
 $saved=@(Read-CleanupApps $File)
 if($Kind -eq 'Restore'){return Restore-CleanupApps $File $saved}
 if($Kind -notin @('Ram','Vram')){return 'No cleanup requested.'}
 if([IO.File]::Exists($Request) -or ([IO.File]::Exists($Journal) -and !(Find-Game))){
  return 'An earlier session needs attention. Use Restore now first.'
 }
 $selected=@(Get-CleanupSelection)
 if(!$selected.Count){return 'Choose apps in K Mode and save your choices first.'}
 if($Kind -eq 'Vram'){
  try{$gpu=Get-VideoPaths $selected}
  catch{return 'VRAM counters unavailable. Apps were left open.'}
 }
 $asked=0
 $declined=0
 foreach($key in $selected){
  $added=$saved -notcontains $key
  $journaled=$false
  $accepted=$false
  foreach($window in @(Get-AppWindows $key)){
   if($Kind -eq 'Vram'){
    try{if(!$gpu.ContainsKey($window.MainModule.FileName)){continue}}catch{continue}
   }
   # Save first so an interrupted run can still restore the app.
   if($added -and !$journaled){
    $saved=@($saved)+$key
    Save-CleanupApps $File $saved
    $journaled=$true
   }
   try{
    if(Request-NormalClose $window){$accepted=$true}else{$declined++}
   }catch{$declined++}
  }
  if($accepted){$asked++}
  elseif($journaled){
   $saved=@($saved|Where-Object {$_ -ne $key})
   Save-CleanupApps $File $saved
  }
 }
 if($declined){return "Close requests accepted by $asked apps. $declined windows declined."}
 if($asked -eq 1){return 'Asked one app to close. Check for save prompts.'}
 if($asked -gt 1){return "Asked $asked apps to close. Check for save prompts."}
 if($Kind -eq 'Vram'){return 'No selected open app shows dedicated VRAM use.'}
 return 'No selected app has an eligible window open.'
}

function Invoke-MemoryTask([ValidateSet('Ram','Vram','Restore')][string]$Kind){
 $directory=Join-Path $HomeDir 'KMode'
 $null=[IO.Directory]::CreateDirectory($directory)
 $status=Join-Path $directory 'cleanup-status.txt'
 $file=Join-Path $directory 'cleanup.json'
 $guard=[Threading.Mutex]::new($false,$MemoryLock)
 $held=$false
 try{
  try{$held=$guard.WaitOne(0)}catch [Threading.AbandonedMutexException]{$held=$true}
  if(!$held){return 'An app restore or cleanup is already in progress.'}
  Write-MemoryText $status 'Checking saved apps...'
  try{$message=Invoke-MemoryWork $Kind $file}
  catch{
   Write-GameNote ('Memory tool could not finish. '+$_.Exception.GetType().Name)
   $message='Could not finish. Check saved settings and retry Restore.'
  }
  Write-MemoryText $status $message
  return $message
 }finally{
  if($held){$guard.ReleaseMutex()}
  $guard.Dispose()
 }
}

if($Task -ne 'Test'){Invoke-MemoryTask $Task}

# All process, GPU and window operations below use fixtures.
$ErrorActionPreference='Stop'
. "$PSScriptRoot\..\src\Cleanup.ps1" -Task Test
$HomeDir=Join-Path ([IO.Path]::GetTempPath()) ('k-cleanup-'+[guid]::NewGuid().ToString('N'))
$null=[IO.Directory]::CreateDirectory($HomeDir)
$MemoryLock='Local\GTA_K_Mode_Test_'+[guid]::NewGuid().ToString('N')
$Journal=Join-Path $HomeDir 'restore.json'
$Request=Join-Path $HomeDir 'restore.request'
$MonitorLog=Join-Path $HomeDir 'fixture.log'
$profileFile=Join-Path $HomeDir 'profiles.json'
$listFile=Join-Path $HomeDir 'KMode\cleanup.json'
$statusFile=Join-Path $HomeDir 'KMode\cleanup-status.txt'

$script:asked=@()
$script:opened=@()
$script:failClose=''
$script:failOpen=''
$script:game=$false
$script:gpu='normal'
$script:visible=$true
function Assert-Cleanup([bool]$Test,[string]$Name){
 if(!$Test){throw "Failed $Name"}
 "Passed $Name"
}
function Find-Game {return $script:game}
function Get-AppWindows([string]$Key){
 if(!$script:visible){return}
 [pscustomobject]@{Name=$Key;MainModule=@{FileName=$Apps[$Key].path}}
}
function Request-NormalClose($Window){
 if(@(Read-CleanupApps $listFile) -notcontains $Window.Name){$script:asked+='NotSaved'}
 $script:asked+=$Window.Name
 return ($Window.Name -ne $script:failClose)
}
function Open-PreviousApp([string]$Key){
 if($script:failOpen -eq $Key){throw 'Simulated unavailable app'}
 $script:opened+=$Key
}
function Get-VideoCounters {
 if($script:gpu -eq 'error'){throw 'Unavailable counter'}
 if($script:gpu -eq 'invalid'){return [pscustomobject]@{Name='unsupported';DedicatedUsage=150}}
 foreach($i in 31,32,33,34,35){
  $bytes=if($script:gpu -eq 'zero' -or $i -eq 32){0}else{512KB}
  [pscustomobject]@{Name="pid_$( $i )_luid_0xA_phys_0";DedicatedUsage=$bytes}
 }
}
function Get-VideoProcesses([string]$Name){
 switch($Name){
  'chrome' {
   [pscustomobject]@{Id=21;SessionId=$Session;MainModule=@{FileName=$Apps.Chrome.path}}
   [pscustomobject]@{Id=31;SessionId=$Session;MainModule=@{FileName=$Apps.Chrome.path}}
  }
  'msedge' {
   [pscustomobject]@{Id=32;SessionId=$Session;MainModule=@{FileName=$Apps.Edge.path}}
   [pscustomobject]@{Id=33;SessionId=($Session+1);MainModule=@{FileName=$Apps.Edge.path}}
   [pscustomobject]@{Id=34;SessionId=$Session;MainModule=@{FileName='C:\unrelated\msedge.exe'}}
  }
  'firefox' {
   [pscustomobject]@{Id=35;SessionId=$Session;MainModule=@{FileName=$Apps.Firefox.path}}
  }
 }
}

$msg=Invoke-MemoryTask Ram
Assert-Cleanup ($msg -match 'Choose apps' -and !$script:asked.Count) 'missing profile'
$choices=@{Focus=$false;Offline=$false;Extra=$false;CloseApps=$false;Selected=@{Chrome=$true;Edge=$true;Firefox=$false;Discord='true';explorer=$true;Spotify=1}}
[IO.File]::WriteAllText($profileFile,($choices|ConvertTo-Json))
$msg=Invoke-MemoryTask Ram
Assert-Cleanup ($script:asked -join ',' -eq 'Chrome,Edge' -and $msg -match 'Asked 2' -and [IO.File]::ReadAllText($statusFile) -eq $msg) 'explicit selected booleans only, normal mode and status'
Assert-Cleanup ((@(Read-CleanupApps $listFile) -join ',') -eq 'Chrome,Edge') 'restore keys persisted before request'
$script:asked=@()
$script:failClose='Edge'
$null=Invoke-MemoryTask Ram
Assert-Cleanup ((@(Read-CleanupApps $listFile) -join ',') -eq 'Chrome,Edge') 'repeated close preserves prior journal'
$script:game=$true
$msg=Invoke-MemoryTask Restore
Assert-Cleanup (!$script:opened.Count -and $msg -match 'Finish') 'no restore during gameplay'
$script:game=$false
$script:failOpen='Chrome'
$null=Invoke-MemoryTask Restore
Assert-Cleanup ($script:opened -join ',' -eq 'Edge' -and (@(Read-CleanupApps $listFile) -join ',') -eq 'Chrome') 'partial restore only keeps failures'
$script:failOpen=''
$null=Invoke-MemoryTask Restore
Assert-Cleanup ($script:opened -join ',' -eq 'Edge,Chrome' -and ![IO.File]::Exists($listFile)) 'restore retry'

$null=Invoke-MemoryTask Ram
Assert-Cleanup ((@(Read-CleanupApps $listFile) -join ',') -eq 'Chrome') 'declined fresh close is removed'
$null=Invoke-MemoryTask Restore
$script:failClose=''
$script:asked=@()
$script:gpu='error'
$msg=Invoke-MemoryTask Vram
Assert-Cleanup ($msg -match 'unavailable' -and !$script:asked.Count) 'missing GPU provider fails closed'
$script:gpu='invalid'
$msg=Invoke-MemoryTask Vram
Assert-Cleanup ($msg -match 'unavailable' -and !$script:asked.Count) 'unsupported counter format fails closed'
$script:gpu='zero'
$msg=Invoke-MemoryTask Vram
Assert-Cleanup ($msg -match 'No selected' -and !$script:asked.Count) 'zero dedicated usage'
$script:gpu='normal'
$msg=Invoke-MemoryTask Vram
Assert-Cleanup ($script:asked -join ',' -eq 'Chrome' -and $msg -match 'one app') 'GPU renderer, same session, approved path and visible window'
$script:asked=@()
$script:visible=$false
$msg=Invoke-MemoryTask Vram
Assert-Cleanup (!$script:asked.Count) 'no visible window'
$script:visible=$true
$script:opened=@()
[IO.File]::WriteAllText($Journal,'{"apps":["Chrome","Edge"],"wifiManaged":false}')
$msg=Invoke-MemoryTask Restore
Assert-Cleanup ($msg -match 'Restore now' -and !$script:opened.Count) 'watcher restore handoff'
$msg=Invoke-MemoryTask Ram
Assert-Cleanup (!$script:asked.Count) 'pending restore blocks fresh cleanup'
Restore-Previous
Assert-Cleanup ($script:opened -join ',' -eq 'Chrome,Edge' -and ![IO.File]::Exists($listFile)) 'watcher deduplicates and restores cleanup'
[IO.File]::WriteAllText($listFile,'{"apps":["Chrome","Chrome","explorer","C:\\strange.exe"]}')
$script:opened=@()
$null=Invoke-MemoryTask Restore
Assert-Cleanup ($script:opened -join ',' -eq 'Chrome') 'invalid and duplicate restore entries ignored'
[IO.File]::WriteAllText($listFile,'invalid')
$msg=Invoke-MemoryTask Ram
Assert-Cleanup (!$script:asked.Count -and $msg -match 'Could not finish' -and [IO.File]::ReadAllText($listFile) -eq 'invalid') 'unreadable restore list preserved'
foreach($file in @($listFile,$MonitorLog,$profileFile,$statusFile)){[IO.File]::Delete($file)}
[IO.Directory]::Delete((Join-Path $HomeDir 'KMode'),$false)
[IO.Directory]::Delete($HomeDir,$false)

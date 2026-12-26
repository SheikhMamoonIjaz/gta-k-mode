# Use Windows PowerShell 5.1 after Build.ps1. Does not start a microphone
# stream, open a window, change Windows settings or launch a game.
[CmdletBinding()]
param([string]$AssemblyPath)
$ErrorActionPreference='Stop'
if(!$AssemblyPath){
 $repo=Split-Path -Parent $PSScriptRoot
 $AssemblyPath=Join-Path $repo 'build\GTA K Mode.exe'
}
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $AssemblyPath).Path)
$devices=$assembly.GetType('Coast.DeskDevices',$true)
function Assert-DeskSnapshot($snapshot) {
 foreach($field in 'Mic','MicName','Output','OutputName','Controller','Bluetooth','Wifi'){
  if([string]::IsNullOrWhiteSpace($snapshot.$field)){throw "Missing device status for $field"}
 }
 foreach($field in 'MicVolume','OutputVolume'){
  $n=$snapshot.$field
  if($n -isnot [int] -or $n -lt -1 -or $n -gt 100){throw "Invalid volume in $field"}
 }
 foreach($field in 'MicMuted','OutputMuted','PadConnected'){
  if($snapshot.$field -isnot [bool]){throw "Invalid flag in $field"}
 }
}
$meter=[Activator]::CreateInstance($devices)
try{
 Assert-DeskSnapshot ($devices.GetMethod('Read').Invoke($null,@()))
 for($i=0;$i -lt 4;$i++){
  $task=$devices.GetMethod('ReadAsync').Invoke($null,@())
  if(!$task.Wait(15000)){throw 'Device check did not finish.'}
  Assert-DeskSnapshot ($task.GetAwaiter().GetResult())
 }
 $meter.StopMicTest()
 if($meter.Testing -or $meter.Level -ne 0 -or $meter.Peak -ne 0){throw 'A status check activated the mic meter.'}
}finally{
 $meter.Dispose()
}
$meter.Dispose()
'Passed read-only device and idle meter checks.'

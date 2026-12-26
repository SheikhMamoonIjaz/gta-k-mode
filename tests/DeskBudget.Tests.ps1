# Only builds arguments for inert ProcessStartInfo objects. Never starts a runtime.
[CmdletBinding()]
param([string]$AssemblyPath)
$ErrorActionPreference='Stop'
if($AssemblyPath){
 $assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $AssemblyPath).Path)
}else{
 $repo=Split-Path -Parent $PSScriptRoot
 Add-Type -WarningAction SilentlyContinue -Path (Join-Path $repo 'src\DeskBudget.cs')
 $assembly=[AppDomain]::CurrentDomain.GetAssemblies() | Where-Object {$_.GetType('Coast.DeskBudget',$false)} | Select-Object -First 1
}
$type=$assembly.GetType('Coast.DeskBudget',$true)
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$apply=$type.GetMethod('Apply',$flags)
$describe=$type.GetMethod('Describe',$flags)
$command='run "D:\Game Folder\game.exe" --execute --console series-s'
function New-BudgetFixture([string]$arguments){
 $start=New-Object System.Diagnostics.ProcessStartInfo
 $start.UseShellExecute=$false
 $start.FileName='inert.exe'
 $start.Arguments=$arguments
 $start.EnvironmentVariables['LARP_HOST_RAM_FLOOR_MB']='2048'
 $start.EnvironmentVariables['LARP_DLSS_KEEP_SR']='1'
 $start.EnvironmentVariables['LARP_RR_PREWARM_SR']='1'
 return $start
}
foreach($vram in -1,0,256,4096,8192,8193,10240,12288,15352,16384,24576,32768,49152,98304,[int]::MaxValue){
 $last=$vram
 foreach($mode in 0,1,2){
  $s=New-BudgetFixture $command
  $apply.Invoke($null,@($s.PSObject.BaseObject,$mode,$vram))
  $hint=$describe.Invoke($null,@($mode,$vram))
  if(!$hint -or $hint.Length -gt 80){throw "Bad UI hint for mode $mode, size $vram"}
  if($s.EnvironmentVariables['LARP_HOST_RAM_FLOOR_MB'] -ne '2048'){throw 'Host memory protection changed'}
  if($s.EnvironmentVariables['LARP_DLSS_KEEP_SR'] -ne [string][int]($mode -eq 0)){throw 'Incorrect idle DLSS policy'}
  if($s.EnvironmentVariables['LARP_RR_PREWARM_SR'] -ne [string][int]($mode -ne 2)){throw 'Incorrect fallback policy'}
  if($mode -eq 0 -or $vram -le 8192){
   if($s.Arguments -cne $command){throw 'Default, unknown or low-VRAM case changed the runtime budget'}
  }else{
   if(!$s.Arguments.StartsWith($command) -or $s.Arguments.Substring($command.Length) -notmatch '^ --card-budget (\d+)$'){throw 'Expected a single card budget'}
   $target=[int]$Matches[1]
   if($target -lt 8192 -or $target -gt $last -or $target -ge $vram -or ($target%256) -ne 0){throw "Invalid budget $target for $vram"}
   if($vram -eq 15352 -and $target -ne @(0,12288,10752)[$mode]){throw 'Unexpected 15 GiB target'}
   $last=$target
  }
  $once=$s.Arguments
  $apply.Invoke($null,@($s.PSObject.BaseObject,$mode,$vram))
  if($s.Arguments -cne $once){throw 'Applying twice duplicated a launch argument'}
 }
}
foreach($suffix in ' --card-budget 8704',' --card-budget=8192',' "--card-budget" 8704',' -- user-arguments'){
 $s=New-BudgetFixture ($command+$suffix)
 $apply.Invoke($null,@($s.PSObject.BaseObject,2,16384))
 if($s.Arguments -cne ($command+$suffix)){throw "Explicit arguments changed for $suffix"}
}
$s=New-BudgetFixture $command
$rejected=$false
try{$apply.Invoke($null,@($s.PSObject.BaseObject,3,16384))}catch{if($_.Exception.GetBaseException() -is [ArgumentOutOfRangeException]){$rejected=$true}else{throw}}
if(!$rejected -or $s.Arguments -cne $command){throw 'Unknown VRAM mode was accepted'}
'Passed VODKA budget, idle DLSS memory, unknown GPU, host RAM and existing-limit checks.'

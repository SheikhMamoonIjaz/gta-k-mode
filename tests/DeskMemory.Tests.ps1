# Read-only tests. No cleanup requests, game launches, or network changes.
[CmdletBinding()]
param([string]$AssemblyPath)
$ErrorActionPreference='Stop'
if($AssemblyPath){
 $assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $AssemblyPath).Path)
}else{
 $repo=Split-Path -Parent $PSScriptRoot
 Add-Type -Path @((Join-Path $repo 'src\DeskApps.cs'),(Join-Path $repo 'src\DeskMemory.cs')) -WarningAction SilentlyContinue
 $assembly=[AppDomain]::CurrentDomain.GetAssemblies() | Where-Object {$_.GetType('Coast.DeskMemory',$false)} | Select-Object -First 1
}
$memory=$assembly.GetType('Coast.DeskMemory',$true)
$app=$assembly.GetType('KModeMonitor.App',$true)
$static=[Reflection.BindingFlags]'Static,Public,NonPublic'
$instance=[Reflection.BindingFlags]'Instance,Public,NonPublic'
$apps=$app.GetField('Apps',$static).GetValue($null)
$keys=@{}
foreach($entry in $apps){
 $key=$app.GetField('key',$instance).GetValue($entry)
 if(!$key -or $keys.ContainsKey($key)){throw 'Missing or duplicate cleanup key.'}
 $keys[$key]=$true
 $name=$app.GetField('name',$instance).GetValue($entry)
 if($name -in 'vodka','vodka-launcher','game_scarlett_master','KMonitor','explorer','audiodg','MsMpEng','svchost','WavesSvc64','RtkAudUService64','System'){throw "Unsafe cleanup target $name"}
 $match=$app.GetMethod('Match',$instance)
 $exact=$app.GetField('file',$instance).GetValue($entry).Replace('*','123')
 if(!$match.Invoke($entry,@($exact))){throw "Expected path not matched for $key"}
 if($match.Invoke($entry,@("C:\unrelated\$name.exe")) -or $match.Invoke($entry,@($exact+'.bak'))){throw "Wrong path accepted for $key"}
}
$check=$memory.GetMethod('GameFile',$static)
foreach($path in 'D:\Vodka\vodka.exe','d:\vodka\vodka-launcher.exe','D:\Title\game\game_scarlett_master.exe'){
 if(!$check.Invoke($null,@($path,'D:\Vodka','D:\Title'))){throw "Expected game path rejected $path"}
}
foreach($path in 'D:\Other\vodka.exe','D:\Title\another\game_scarlett_master.exe','D:\Vodka2\vodka.exe','D:\Title\game\rogue.exe'){
 if($check.Invoke($null,@($path,'D:\Vodka','D:\Title'))){throw "Unrelated process counted as game $path"}
}
$read=$memory.GetMethod('Read',$static)
$fixture=[Activator]::CreateInstance($read.ReturnType)
if($fixture.UnderTarget){throw 'A missing sample cannot meet the target.'}
$fixture.Valid=$true
$fixture.BackgroundGiB=8.0
if($fixture.UnderTarget){throw 'Exactly 8 GiB is not under target.'}
$fixture.BackgroundGiB=7.99
if(!$fixture.UnderTarget){throw 'The target was not recognized.'}
foreach($attempt in 1..3){
 $s=$read.Invoke($null,@('',''))
 if(!$s.Valid -or $s.TotalGiB -le 0 -or $s.AvailableGiB -lt 0 -or $s.UsedGiB -lt 0){throw 'Physical memory unavailable.'}
 if([math]::Abs($s.TotalGiB-$s.AvailableGiB-$s.UsedGiB) -gt 0.000001){throw 'Physical memory does not balance.'}
 if($s.GameGiB -ne 0 -or $s.BackgroundGiB -ne $s.UsedGiB -or $s.UnderTarget -ne ($s.BackgroundGiB -lt 8)){throw 'Background accounting mismatch.'}
 $sum=0.0
 $max=[double]::PositiveInfinity
 foreach($group in $s.Optional){
  if(!$keys.ContainsKey($group.Key) -or $group.Count -lt 1 -or $group.MiB -lt 0 -or $group.MiB -gt $max){throw 'Invalid or unsorted cleanup group.'}
  $max=$group.MiB
  $sum+=$group.MiB
 }
 if([math]::Abs($sum/1024-$s.OptionalGiB) -gt 0.000001 -or $s.OtherGiB -lt 0){throw 'Optional app accounting mismatch.'}
}
'Passed memory accounting, cleanup catalog and game path checks.'

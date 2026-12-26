# The only process started here is a private test fixture compiled below.
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$dir=Join-Path ([IO.Path]::GetTempPath()) ('desk capture '+[guid]::NewGuid().ToString('N'))
$null=[IO.Directory]::CreateDirectory($dir)
$asm=[Reflection.Assembly]::LoadFrom("$repo\build\GTA K Mode.exe")
$start=$asm.GetType('Coast.DeskLaunch',$true).GetMethod('Start',[Reflection.BindingFlags]'Static,NonPublic')
$exe="$dir\Output fixture.exe"
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe "/out:$exe" "$PSScriptRoot\CaptureFixture.cs"
if($LASTEXITCODE){throw 'Fixture compile failed'}
$info=[Diagnostics.ProcessStartInfo]::new($exe,'"test path"')
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.WorkingDirectory=$dir
$info.EnvironmentVariables['LARP_RESOLUTION']='2560x1440'
foreach($capture in $true,$false,$true){
 [IO.File]::WriteAllText("$dir\DeskRuntime.log",'Previous session')
 $proc=$start.Invoke($null,@($info,[string]$dir,[bool]$capture))
 try{
  $null=$proc.Handle
  if(!$proc.WaitForExit(8000) -or $proc.ExitCode -ne 0){throw "Launch test failed for capture=$capture, exit=$($proc.ExitCode)"}
  $meta=Get-Content -LiteralPath "$dir\desk-run.json" -Raw | ConvertFrom-Json
  if($meta.pid -ne $proc.Id -or $meta.size -ne '2560x1440' -or $meta.logging -ne $capture){throw 'Session metadata mismatch'}
  $raw=[IO.File]::ReadAllText("$dir\DeskRuntime.log")
  if($capture -and ($raw -notmatch 'resolution test' -or $raw -notmatch 'shader_hits=42' -or $raw -match 'Previous')){throw 'Incomplete output'}
  if(!$capture -and $raw -ne 'Previous session'){throw 'Logging disabled but still writing'}
 }finally{$proc.Dispose()}
}
'Passed direct game handoff, output capture, rotation and opt-out.'

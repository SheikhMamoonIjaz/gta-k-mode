# Build an isolated catalog with a single test application, no installed apps.
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$dir=Join-Path ([IO.Path]::GetTempPath()) ('desk-close-'+[guid]::NewGuid().ToString('N'))
$null=[IO.Directory]::CreateDirectory("$dir\KMode")
$null=[IO.Directory]::CreateDirectory("$dir\game")
$helper="$dir\KMonitor.exe"
$fixture="$dir\DeskCloseFixture.exe"
$catalog=[IO.File]::ReadAllText("$repo\src\DeskApps.cs")
$idx=$catalog.IndexOf('internal static readonly App[] Apps=')
if($idx -lt 0){throw 'Catalog missing'}
$catalog=$catalog.Substring(0,$idx)+'internal static readonly App[] Apps={new App("Fixture","DeskCloseFixture",Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"DeskCloseFixture.exe"))};}}'
[IO.File]::WriteAllText("$dir\Catalog.cs",$catalog)
& "$fx\csc.exe" /nologo /target:winexe /main:KModeMonitor.SessionHost /platform:x64 /r:System.Management.dll /r:System.Web.Extensions.dll "/out:$helper" "$dir\Catalog.cs" "$repo\src\SessionHost.cs" "$repo\src\DeskMemory.cs" "$repo\src\Telemetry.cs"
if($LASTEXITCODE){throw 'Fixture helper build failed'}
& "$fx\csc.exe" /nologo /target:winexe /platform:x64 /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$fixture" "$PSScriptRoot\DeskCloseFixture.cs"
if($LASTEXITCODE){throw 'Fixture app build failed'}
function Wait-TestMark([string]$file,[int]$count){
 $end=[DateTime]::UtcNow.AddSeconds(13)
 do{
  if([IO.File]::Exists("$dir\$file") -and [IO.File]::ReadAllText("$dir\$file").Length -ge $count){return}
  Start-Sleep -Milliseconds 100
 }while([DateTime]::UtcNow -lt $end)
 throw "Missing $file mark $count in $dir"
}
[IO.File]::WriteAllText("$dir\game\game_scarlett_master.exe","inert")
[IO.File]::WriteAllText("$dir\paths.json",(@{V=$dir;L=$dir;A=$dir;Game="$dir\game"}|ConvertTo-Json))
[IO.File]::WriteAllText("$dir\KMode\desk.json",'{"Offline":false,"Focus":true,"Selected":{"Fixture":true}}')
$watcher=$null
try{
 $app=Start-Process -FilePath $fixture -WindowStyle Hidden -PassThru
 Wait-TestMark started 1
 & $helper --memory DeskRam | Out-Null
 Wait-TestMark asked 1
 if(!$app.WaitForExit(3000)){throw 'Window stayed open'}
 $journal=Get-Content -Raw "$dir\KMode\cleanup.json"|ConvertFrom-Json
 if($journal.apps.Count -ne 1 -or $journal.apps[0] -ne 'Fixture'){throw 'Incorrect close journal'}
 $restorer=Start-Process -FilePath $helper -WindowStyle Hidden -ArgumentList '--memory Restore' -PassThru
 if(!$restorer.WaitForExit(10000) -or $restorer.ExitCode -ne 0){throw 'Restore helper failed'}
 Wait-TestMark started 2
 if([IO.File]::Exists("$dir\KMode\cleanup.json")){throw 'Cleanup journal left open'}
 'Passed normal app close, journal and actual reopen'
 $watcher=Start-Process -FilePath $helper -WindowStyle Hidden -ArgumentList '--memory Activate' -PassThru
 Wait-TestMark asked 2
 [IO.File]::WriteAllText("$dir\decline","save prompt")
 $returned=Start-Process -FilePath $fixture -WindowStyle Hidden -PassThru
 Wait-TestMark started 3
 Wait-TestMark asked 3
 Start-Sleep -Milliseconds 900
 if($returned.HasExited){throw 'Declined close must be respected'}
 $restorer=Start-Process -FilePath $helper -WindowStyle Hidden -ArgumentList '--memory Restore' -PassThru
 if(!$restorer.WaitForExit(10000) -or $restorer.ExitCode -ne 0){throw 'Restore helper failed'}
 if(!$watcher.WaitForExit(12000) -or $watcher.ExitCode -ne 0){throw 'Active mode recovery failed'}
 if($returned.HasExited -or [IO.File]::ReadAllText("$dir\started").Length -ne 3){throw 'Duplicate restore or rejected close lost'}
 'Passed repeated cleanup and respect for declined close'
}finally{
 [IO.File]::WriteAllText("$dir\end","end")
 if($watcher -and !$watcher.HasExited){$restorer=Start-Process -FilePath $helper -WindowStyle Hidden -ArgumentList '--memory Restore' -PassThru
 if(!$restorer.WaitForExit(10000) -or $restorer.ExitCode -ne 0){throw 'Restore helper failed'}}
}

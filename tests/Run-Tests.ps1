# Execute from a source checkout on x64 Windows. No game is started.
[CmdletBinding()]
param([switch]$Network)
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$dist=Join-Path $repo 'build'
$ps=Join-Path $env:windir 'System32\WindowsPowerShell\v1.0\powershell.exe'
& "$repo\Build.ps1"
foreach($script in 'IntegrationTests','Startup.Tests','Session.Tests','Telemetry.Tests','DeskDevices.Tests','DeskMemory.Tests','DeskCleanup.Tests','DeskLaunch.Tests','DeskBudget.Tests','DeskShaders.Tests','OfflineDrive.Tests'){
 $more=@()
 if($Network -and $script -eq 'IntegrationTests'){$more=@('-Network')}
 & $ps -NoProfile -File "$PSScriptRoot\$script.ps1" @more
 if($LASTEXITCODE -ne 0){throw "Failed $script"}
}
foreach($flag in '--verify','--empty-preview','--preview','--desk-test','--desk-preview','--desk-gallery'){
 & "$dist\GTA K Mode.exe" $flag | Out-Null
 if($LASTEXITCODE -ne 0){throw "Failed $flag. See build\KMode\ui-error.log"}
 "Passed $flag"
}
foreach($file in 'Play','Windowed','Graphics','Launchers','Updates','UpdateNotice','AmericasRunner','Intro','Live','Memory','Recovery','Benchmark','Controller','NoSetup'){
 if(![IO.File]::Exists("$dist\KMode\$file.png")){throw "Missing rendering of $file"}
}
foreach($page in 'DeskPlay','DeskApps','DeskInput','DeskFiles','DeskGraphics','DeskShaders','DeskMemory','DeskNeural','DeskPicture','DeskAdvanced'){
 if(![IO.File]::Exists("$dist\KMode\QA\$page.png")){throw "Missing preview of $page"}
}
'All checks passed. Review build\KMode for page renders.'

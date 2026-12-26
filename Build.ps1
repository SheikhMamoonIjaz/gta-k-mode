[CmdletBinding()]
param([switch]$Package)
$ErrorActionPreference='Stop'
$fx=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$refs=@('System.dll','System.Core.dll','System.Web.Extensions.dll','System.Windows.Forms.dll','System.Drawing.dll','System.IO.Compression.dll','System.Xaml.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll')|ForEach-Object {"/r:$fx\$_"}
Push-Location -LiteralPath $PSScriptRoot
try{
 $out=Join-Path $PSScriptRoot 'build'
 $null=[IO.Directory]::CreateDirectory("$out\KMode")
 $images=@('K.ico','K.png','Moon.png','Sun.png')
 foreach($img in $images){Copy-Item -LiteralPath "assets\$img" -Destination "$out\KMode" -Force}
 $sources=@('Actions','Hub','Pages','Profiles','Displays','Integrations','Packages','Updates','FileBatch','Notifications','Machine','Vodka','PixelUI','Arcade','Controller','Live','Telemetry','DeskApps','DeskMemory','DeskDevices','DeskPlan','NeuralGraphics','DeskNeural','DeskSimple','DeskBudget','DeskLaunch','DeskShaders','GameDesk','DeskViews','DeskStudio','Version') | ForEach-Object {"src\$_.cs"}
 & "$fx\csc.exe" /nologo /target:winexe /main:Coast.Hub /platform:x64 /optimize+ /win32icon:assets\K.ico "/out:$out\GTA K Mode.exe" $refs $sources
 if($LASTEXITCODE -ne 0){throw 'GTA K Mode build failed.'}
 & "$fx\csc.exe" /nologo /target:winexe /platform:x64 /main:KModeMonitor.SessionHost /r:System.Management.dll /optimize+ "/out:$out\KMonitor.exe" /r:System.dll /r:System.Core.dll /r:System.Web.Extensions.dll src\Telemetry.cs src\SessionHost.cs src\DeskApps.cs src\DeskMemory.cs src\Version.cs
 if($LASTEXITCODE -ne 0){throw 'KMonitor build failed.'}
 & "$fx\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /win32icon:assets\K.ico "/out:$out\GTA K Mode Setup.exe" /r:System.dll /r:System.Core.dll /r:Microsoft.CSharp.dll /r:System.Windows.Forms.dll src\Setup.cs src\FileBatch.cs src\Version.cs
 if($LASTEXITCODE -ne 0){throw 'Setup build failed.'}
 $docs=@('Read me.txt','LICENSE','CREDITS.md')
 foreach($f in $docs){if(Test-Path -LiteralPath $f){Copy-Item -LiteralPath $f -Destination $out -Force}}
 if(Test-Path -LiteralPath 'Features.txt'){Copy-Item -LiteralPath 'Features.txt' -Destination "$out\KMode" -Force}
 "Built in $out"
 if($Package){
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  $release=Join-Path $PSScriptRoot 'release'
  $null=[IO.Directory]::CreateDirectory($release)
  $zip=Join-Path $release 'GTA-K-Mode-3.7.2-Windows-x64.zip'
  $tmp=Join-Path $out ('package-'+[guid]::NewGuid().ToString('N')+'.zip')
  $file=[IO.Compression.ZipFile]::Open($tmp,'Create')
  try{
   $payload=@('GTA K Mode Setup.exe','GTA K Mode.exe','KMonitor.exe','KMode\Features.txt')+$docs+@($images|ForEach-Object {"KMode\$_"})
   foreach($f in $payload){$null=[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($file,"$out\$f",$f.Replace('\','/'))}
  }finally{$file.Dispose()}
  Copy-Item -LiteralPath $tmp -Destination $zip -Force
  Remove-Item -LiteralPath $tmp
  Get-FileHash -Algorithm SHA256 -LiteralPath $zip
 }
}finally{Pop-Location}

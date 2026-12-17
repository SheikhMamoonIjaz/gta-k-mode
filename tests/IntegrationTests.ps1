param([switch]$Network)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$testFolder=Join-Path $root ('build\Integration-'+[Guid]::NewGuid().ToString('N'))
$null=New-Item -Path $testFolder -ItemType Directory
$exe=Join-Path $testFolder 'IntegrationTests.exe'
& "$fx\csc.exe" /nologo /target:exe /platform:x64 "/out:$exe" "/r:$fx\System.Web.Extensions.dll" "/r:$fx\System.IO.Compression.dll" (Join-Path $root 'src\Updates.cs') (Join-Path $root 'src\FileBatch.cs') (Join-Path $root 'src\Packages.cs') (Join-Path $root 'src\Integrations.cs') (Join-Path $PSScriptRoot 'IntegrationTests.cs')
if($LASTEXITCODE -ne 0){throw 'Test build failed.'}
if($Network){& $exe --network}else{& $exe}
if($LASTEXITCODE -ne 0){throw 'Integration tests failed.'}

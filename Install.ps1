#Requires -Version 5.1
<#
Install the extracted Windows package for this account only.
Use -WatchAtSignIn to add the optional Windows Startup shortcut.
No downloads, launcher edits, elevation or execution policy changes.
#>
[CmdletBinding()]
param([switch]$WatchAtSignIn)
$ErrorActionPreference = 'Stop'

if (-not [Environment]::Is64BitProcess -or $env:OS -ne 'Windows_NT') {
    throw 'Use the 64-bit Windows PowerShell host included with Windows.'
}
$files = @(
    'GTA K Mode.exe', 'KMonitor.exe', 'GameMode.ps1', 'Cleanup.ps1', 'Read me.txt', 'LICENSE', 'CREDITS.md',
    'KMode\K.ico', 'KMode\K.png', 'KMode\Sun.png', 'KMode\Moon.png', 'KMode\Features.txt'
)
foreach ($item in $files) {
    $source = Join-Path $PSScriptRoot $item
    if (-not [IO.File]::Exists($source) -or ([IO.FileInfo]$source).Length -eq 0) {
        throw "Missing $item. Extract the entire release zip to a new folder and run setup there."
    }
}

$local = [Environment]::GetFolderPath('LocalApplicationData')
$desktop = [Environment]::GetFolderPath('DesktopDirectory')
$startup = [Environment]::GetFolderPath('Startup')
$hostPath = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
$dest = Join-Path $local 'GTA-K-Mode'
$legacy = Join-Path $local 'VODKA-GameMode'
if (-not [IO.File]::Exists("$dest\GTA K Mode.exe") -and [IO.File]::Exists("$legacy\GTA K Mode.exe")) {
    $dest = $legacy
}
if ($dest -eq $PSScriptRoot) { throw 'Run setup from the extracted release folder, outside the installed app.' }
if ([IO.File]::Exists("$dest\restore.json")) {
    throw 'Finish the game and use Restore in GTA K Mode before updating.'
}
foreach ($process in Get-Process -Name 'GTA K Mode','KMonitor' -ErrorAction SilentlyContinue) {
    if ($process.Path -in @("$dest\GTA K Mode.exe", "$dest\KMonitor.exe")) {
        throw 'Finish the game and close GTA K Mode before updating.'
    }
}

# Decline unrelated shortcuts instead of taking over an existing desktop or Startup entry.
$shell = New-Object -ComObject WScript.Shell
$desktopPath = Join-Path $desktop 'GTA K Mode.lnk'
$desktopLink = $shell.CreateShortcut($desktopPath)
if ([IO.File]::Exists($desktopPath) -and $desktopLink.TargetPath -ne "$dest\GTA K Mode.exe") {
    throw "A different shortcut already uses $desktopPath. Rename it before installing."
}
$startupPath = Join-Path $startup 'VODKA Game Mode.lnk'
if ($WatchAtSignIn) {
    $startupLink = $shell.CreateShortcut($startupPath)
    if ([IO.File]::Exists($startupPath) -and $startupLink.Arguments.IndexOf("$dest\GameMode.ps1", [StringComparison]::OrdinalIgnoreCase) -lt 0) {
        throw 'A different gameplay watcher already has a sign-in shortcut. Review your Startup folder first.'
    }
}

# Stage beside each destination for an atomic replacement. Retain the previous
# files until every write succeeds. No profiles, saves, logs or paths are copied.
$null = [IO.Directory]::CreateDirectory("$dest\KMode")
$token = [Guid]::NewGuid().ToString('N')
$pending = @()
$complete = $false
try {
    foreach ($item in $files) {
        $target = Join-Path $dest $item
        $entry = [pscustomobject]@{Path=$target; New="$target.$token.tmp"; Old="$target.$token.old"; Applied=$false}
        $pending += $entry
        $source = Join-Path $PSScriptRoot $item
        [IO.File]::Copy($source, $entry.New)
        if ((Get-FileHash -LiteralPath $entry.New).Hash -ne (Get-FileHash -LiteralPath $source).Hash) {
            throw "Copy verification failed for $item."
        }
    }
    foreach ($entry in $pending) {
        if ([IO.File]::Exists($entry.Path)) {
            [IO.File]::Replace($entry.New, $entry.Path, $entry.Old)
        } else {
            [IO.File]::Move($entry.New, $entry.Path)
        }
        $entry.Applied = $true
    }
    $complete = $true
} finally {
    foreach ($entry in $pending) {
        try {
            if (-not $complete -and $entry.Applied) {
                if ([IO.File]::Exists($entry.Old)) {
                    [IO.File]::Replace($entry.Old, $entry.Path, $entry.New)
                } else {
                    [IO.File]::Delete($entry.Path)
                }
            }
            [IO.File]::Delete($entry.New)
            if ($complete) { [IO.File]::Delete($entry.Old) }
        } catch {
            Write-Warning "Review $($entry.Path) and its backup files. $($_.Exception.Message)"
        }
    }
}

$desktopLink.TargetPath = "$dest\GTA K Mode.exe"
$desktopLink.WorkingDirectory = $dest
$desktopLink.IconLocation = "$dest\KMode\K.ico,0"
$desktopLink.Arguments = ''
$desktopLink.WindowStyle = 1
$desktopLink.Description = 'Open GTA K Mode'
$desktopLink.Save()
if ($WatchAtSignIn) {
    $startupLink.TargetPath = $hostPath
    $startupLink.WorkingDirectory = $dest
    $startupLink.Arguments = '-NoLogo -NoProfile -NonInteractive -WindowStyle Hidden -File "' + $dest + '\GameMode.ps1" -Action Watch'
    $startupLink.WindowStyle = 7
    $startupLink.Description = 'Watch for game sessions after sign-in'
    $startupLink.Save()
    if ([IO.File]::Exists("$dest\disabled.flag")) {
        [IO.File]::Move("$dest\disabled.flag", "$dest\disabled.$token.old")
    }
}
Write-Host "  Installed in $dest"
Write-Host '  Open GTA K Mode from your desktop to choose launchers and profiles.'
if ([IO.File]::Exists("$dest\watcher.pid")) {
    Write-Host '  An existing watcher may be active. Sign out and back in when ready to load the new version.'
}
if ([IO.File]::Exists($startupPath)) {
    Write-Host '  A gameplay watcher shortcut is present in Windows Startup.'
}

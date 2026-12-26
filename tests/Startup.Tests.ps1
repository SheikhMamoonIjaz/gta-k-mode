# Check release compatibility against temporary settings and inert launcher fixtures.
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$work=Join-Path ([IO.Path]::GetTempPath()) ('k-start-'+[guid]::NewGuid().ToString('N'))
foreach($path in 'A\Data','L\bin','L\data\7952987A','game'){
 $null=[IO.Directory]::CreateDirectory((Join-Path $work $path))
}
$app=[Reflection.Assembly]::LoadFrom("$repo\build\GTA K Mode.exe")
$sync=$app.GetType('Coast.Sync',$true)
$options=$app.CreateInstance('Coast.Options')
$settings='{"launch":{"resolution":"1280x720","rt":"hardware","weatherFix":false,"rainFix":false,"dsTriggers":true,"dsHaptics":true,"skipIntro":true,"autoMinimize":true,"asyncCompute":true,"subrenderWorkers":8,"vsync":false,"allowTearing":true,"perfOverlay":true,"hidePipelineBanner":true,"prepareMode":"full","lazyPipelines":false},"rememberWindowState":true,"theme":{"preset":"chalk"},"profiles":{"Alt":{"launch":{"resolution":"800x600","prepareMode":"fast"}}}}'
$updated=$sync::Update($settings,0,$options)
$s=$updated|ConvertFrom-Json
if($s.launch.perfOverlay -or $s.launch.hidePipelineBanner -or !$s.launch.lazyPipelines -or $s.launch.prepareMode -ne 'balanced'){throw 'Startup defaults'}
if($s.profiles.Alt.launch.resolution -ne '800x600' -or $s.profiles.Alt.launch.prepareMode -ne 'fast'){throw 'Named profile changed'}
if($sync::Update($updated,0,$options) -cne $updated){throw 'Second sync was not stable'}
'Passed separate startup and gameplay controls, named profiles and repeat sync'
$modern=$settings.Replace('"perfOverlay":true,','')
$modernResult=$sync::Update($modern,0,$options)|ConvertFrom-Json
if($modernResult.launch.PSObject.Properties.Name -contains 'perfOverlay'){throw 'Recreated obsolete JSON overlay key'}
'Passed updated VODKA schema'
$sync::A="$work\A"
$sync::L="$work\L"
$app.GetType('Coast.Integrations').GetProperty('GameDir').GetSetMethod($true).Invoke($null,@("$work\game"))
foreach($leaf in 'L\bin\larp.exe','L\series-x.cmd','L\series-s.cmd','L\options.ini','L\data\7952987A\settings.ini','game\game_scarlett_master.exe'){
 [IO.File]::WriteAllText((Join-Path $work $leaf),'fixture')
}
[IO.File]::WriteAllText("$work\L\BUILD.txt",'LarpCity v1.3.1 - Windows NVIDIA (FULL)')
[IO.File]::WriteAllText("$work\L\game-dir.txt","$work\game")
[IO.File]::WriteAllText("$work\A\Data\runners.json",'[]')
[IO.File]::WriteAllText("$work\Stub.cs",'[assembly:System.Reflection.AssemblyVersion("3.4.7.0")] class Fixture { static void Main(){} }')
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$work\A\AmericasLauncher.exe" "$work\Stub.cs"
if($LASTEXITCODE){throw 'Fixture build failed'}
$options.Runner='cnf:community'
$options.Check()
$convert=$sync.GetMethod('Americas',[Reflection.BindingFlags]'NonPublic,Static')
$inputJson='{"SelectedRunnerId":"nvidia","OtherSetting":42}'
$newJson=$convert.Invoke($null,@($inputJson,$options))
$cfg=$newJson|ConvertFrom-Json
if($cfg.OneClickRunnerId -ne 'cnf:community' -or $cfg.CnfCommunityFolder -ne "$work\L" -or $cfg.OneClickCnfConsole -ne 'x' -or $cfg.CnfSelected -ne 'Community'){throw 'CNF target mismatch'}
if($cfg.OtherSetting -ne 42 -or $cfg.SelectedRunnerId -ne 'nvidia'){throw 'Unrelated launcher settings changed'}
$options.SeriesS=$true
if(($convert.Invoke($null,@($newJson,$options))|ConvertFrom-Json).OneClickCnfConsole -ne 's'){throw 'Series S mismatch'}
'Passed CNF folder link, both console choices and preservation of launcher settings'
[IO.File]::WriteAllText("$work\L\game-dir.txt","$work\other")
$blocked=$false
try{$null=$convert.Invoke($null,@($newJson,$options))}catch{$blocked=$_.Exception.ToString() -match 'another game directory'}
if(!$blocked){throw 'Mismatched game folder was accepted'}
'Passed mismatched game folder protection'

[CmdletBinding()]
param(
    [string]$OutputRoot = (Join-Path $env:LOCALAPPDATA 'GreedLabBuilds'),
    [string]$Editor = 'C:\Program Files\Unity\Hub\Editor\6000.4.3f1\Editor\Unity.exe',
    [switch]$PrepareOnly,
    [switch]$CaptureRun
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$rev = '9f99739b53755538f2f91c4d4e1fd7cfd741eb5a'
if ([io.path]::GetPathRoot([io.path]::GetFullPath($OutputRoot)) -ine 'C:\' -or
    (Get-PSDrive C).Free -lt 4GB) { throw 'Check free space and use a C: folder.' }
$id = [guid]::NewGuid().ToString('N')
$root = (New-Item -ItemType Directory -Path (Join-Path $OutputRoot $id)).FullName
$project = Join-Path $root 'Chamber'
Write-Output $root
$resources = 'Assets/Resources/GreedLast'
$paths = @('ProjectSettings/ProjectVersion.txt','ProjectSettings/ProjectSettings.asset',
    'Assets/Scripts/GreedLast/GreedLastRunCore.cs','Assets/Scripts/GreedLast/GreedLastCorridorRunner.cs')
foreach ($name in 'PyramidRunner.json','RunnerGroundShadow.shader','RunnerSurface.shader',
    'Fonts/NotoSansKR-Bold.otf','Fonts/NotoSansKR-Regular.otf',
    'RunAudio/EscapeGood.wav','RunAudio/EscapeExact.wav',
    'RunAudio/PyramidRunLoop.wav','RunAudio/TimingTap.wav','RunAudio/TrapHit.wav',
    'RunAudio/TrapLeft.wav','RunAudio/TrapCenter.wav','RunAudio/TrapRight.wav') {
    $paths += @("$resources/$name","$resources/$name.meta")
}
$zip = Join-Path $root 'inputs.zip'
git -C $repo archive --format=zip "--output=$zip" $rev -- $paths
if ($LASTEXITCODE) { throw 'Cannot export pinned gameplay files.' }
Expand-Archive -LiteralPath $zip -DestinationPath $project
# Extend only the isolated, pinned rig. Keep the original pose for matched replay.
$rig = Join-Path $project 'Assets/Scripts/GreedLast/GreedLastCorridorRunner.cs'
$code = [IO.File]::ReadAllText($rig)
foreach ($type in 'GreedLastCorridorRunner','Arm','Leg') {
    $decl = "sealed class $type"
    if (!$code.Contains($decl)) { throw "Unexpected runner declaration $type" }
    $code = $code.Replace($decl,"sealed partial class $type")
}
[IO.File]::WriteAllText($rig,$code)
$settings = Join-Path $project 'ProjectSettings/ProjectSettings.asset'
$yaml = [io.file]::ReadAllText($settings)
$yaml = $yaml -replace '(?m)^  productGUID: [^\r\n]*', "  productGUID: $id"
$yaml = $yaml -replace '(?m)^  companyName: [^\r\n]*', '  companyName: GreedLastPrototypeChecks'
$yaml = $yaml -replace '(?m)^  productName: [^\r\n]*', "  productName: GreedChamber-$id"
if (!$yaml.Contains("productName: GreedChamber-$id") -or !$yaml.Contains('companyName: GreedLastPrototypeChecks')) { throw 'Identity guard' }
[io.file]::WriteAllText($settings,$yaml)
New-Item -ItemType Directory -Path "$project\Packages" | Out-Null
[io.file]::WriteAllText("$project\Packages\manifest.json",'{"dependencies":{"com.unity.ugui":"2.0.0","com.unity.modules.audio":"1.0.0","com.unity.modules.imageconversion":"1.0.0","com.unity.modules.physics":"1.0.0","com.unity.modules.imgui":"1.0.0","com.unity.modules.jsonserialize":"1.0.0","com.unity.modules.animation":"1.0.0"}}')
Copy-Item -Recurse -LiteralPath (Join-Path $PSScriptRoot 'Source') -Destination "$project\Assets\Lab"
# The poster shader lives in the pinned export. Keep its original lighting and
# bind-space linen mask and add the wear treatment only to this lab copy.
$surface = Join-Path $project "$resources/RunnerSurface.shader"
$shader = [io.file]::ReadAllText($surface)
$shade = 'return fixed4(tint * lerp(shade, 1.0, light), 1.0);'
if (!$shader.Contains($shade) -or !$shader.Contains('CGPROGRAM')) { throw 'Runner shader has changed' }
$shader = $shader.Replace('CGPROGRAM', "CGPROGRAM`n            #include `"Assets/Lab/RunnerWear.cginc`"")
$shader = $shader.Replace($shade, "tint = WornLinen(tint, surface.outfit, linen);`n                $shade")
[io.file]::WriteAllText($surface,$shader)
Get-ChildItem -LiteralPath "$project\Assets\Lab" -Recurse -File | Get-FileHash | Select-Object Path,Hash | ConvertTo-Json | Set-Content "$root\source.json"
$method = if ($PrepareOnly) {'Prepare'} else {'Build'}
$editorLog = "$root\editor.log"
$p = Start-Process -FilePath $Editor -WindowStyle Hidden -PassThru -ArgumentList @('-disableaudio','-batchmode','-nographics','-quit','-projectPath',('"'+$project+'"'),'-executeMethod',('ChamberBuilder.'+$method),'-logFile',('"'+$editorLog+'"'))
$p.WaitForExit()
if ($p.ExitCode) {throw "Editor $($p.ExitCode) - $editorLog"}
if (Select-String -LiteralPath $editorLog -Pattern '^Shader error' -Quiet) { throw "Shader compilation failed - $editorLog" }
if ($PrepareOnly) {return}
$exe = "$root\Windows\GreedChamber.exe"
if (!(Test-Path -LiteralPath $exe)) {throw 'No standalone'}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'OPEN-MOTION.txt') -Destination "$root\Windows\OPEN-MOTION.txt"
foreach ($size in '1280x720','1024x768') {
    $out = (New-Item -ItemType Directory -Path "$root\$size").FullName
    $dim = $size.Split('x')
    $playerArgs = @('-batchmode','-disableaudio','-force-d3d11','-screen-fullscreen','0','-screen-width',$dim[0],'-screen-height',$dim[1],'-chamberCheck',('"'+$out+'"'),'-logFile',('"'+$out+'\player.log"'))
    $timeout = 120000
    if ($CaptureRun -and $size -eq '1280x720') {
        $playerArgs += '-chamberRunFrames'
        $timeout = 240000
    }
    $p = Start-Process -FilePath $exe -WindowStyle Hidden -PassThru -ArgumentList $playerArgs
    if (!$p.WaitForExit($timeout)) {throw "Isolated player timeout, process $($p.Id)"}
    if ($p.ExitCode -ne 0 -or !(Test-Path -LiteralPath "$out\passed.txt")) {throw "Check failed $out"}
    Get-Content "$out\passed.txt"
}
Compress-Archive -Path "$root\Windows\*" -DestinationPath "$root\GreedChamber.zip" -CompressionLevel Fastest
Get-FileHash "$root\GreedChamber.zip" | Select-Object Hash
try { & (Join-Path $PSScriptRoot '..\..\tools\complete-greed-check.ps1') -Kind Lab -RunRoot $root -Id $id }
catch { Write-Warning "Greed cleanup skipped: $_" }

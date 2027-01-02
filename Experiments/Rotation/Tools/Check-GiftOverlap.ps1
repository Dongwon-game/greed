# Run with pwsh 7 using a trusted isolated GreedChamber build. This compiles
# rules in memory only. All comparisons use the same pinned device models.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Game,[Parameter(Mandatory)][string]$Output,
      [ValidateRange(1,128)][int]$Seeds=8,
      [ValidateRange(0,100000)][int]$FirstSeed=4)
$ErrorActionPreference='Stop'
$folder=[IO.Path]::GetFullPath($Output)
if([IO.Path]::GetPathRoot($folder) -ine 'C:\' -or (Test-Path -LiteralPath $folder)){throw 'Use a fresh C: output folder'}
$src=Join-Path $PSScriptRoot '../Source'
$managed=Join-Path $Game 'GreedChamber_Data/Managed'
$core=Join-Path $managed 'UnityEngine.CoreModule.dll'
$gameDll=Join-Path $managed 'Assembly-CSharp.dll'
[void][System.Reflection.Assembly]::LoadFrom($core)
[void][System.Reflection.Assembly]::LoadFrom($gameDll)
$base='e3669cbd2f9e84e0d31f54f644af0cf3770f6129'
$units=foreach($name in 'Expedition','ExpeditionGifts','ExpeditionLinks','ExpeditionArts','ChamberSeason','Course','Trial'){
    $code=Get-Content -LiteralPath "$src/$name.cs" -Encoding UTF8 -Raw
    $code=$code.Replace('p.AuthoredChannel','BalanceAudit.Authored(p)')
    if($name -eq 'Trial'){$code=$code.Substring(0,$code.IndexOf('    internal sealed class Judge'))+"}"}
    "namespace GreedChamber {`n"+($code -replace 'namespace GreedChamber\s*\{','')
    if($name -notin 'Course','Trial'){
        $old=git -C $PSScriptRoot show "${base}:Experiments/Rotation/Source/$name.cs"
        if($LASTEXITCODE -or !$old){throw "Missing $name from $base"}
        "namespace GreedChamber.Prior {`n"+(($old -join "`n") -replace 'namespace GreedChamber\s*\{','')
    }
}
$raw=git -C $PSScriptRoot show "9f99739b53755538f2f91c4d4e1fd7cfd741eb5a:Assets/Scripts/GreedLast/GreedLastRunCore.cs"
$notes=@($raw | Where-Object {$_ -match '^\s*new GreedLastPatternModel\("'} |Select-Object -First 4)
if($LASTEXITCODE -or $notes.Count -ne 4){throw 'Missing pinned deck'}
$audit=Get-Content -LiteralPath "$PSScriptRoot/BalanceAudit.cs" -Encoding UTF8 -Raw
$audit=$audit.Replace('/*DECK*/',($notes -join "`n")).Replace('public static class BalanceAudit','public static partial class BalanceAudit')
$audit=$audit.Replace('internal int Fired;','internal int Fired=0;')
$checks=Get-Content -LiteralPath "$PSScriptRoot/GiftOverlap.cs" -Encoding UTF8 -Raw
$refs=@('netstandard','System.Collections','System.Runtime','System.Runtime.Extensions','System.Console','System.IO.FileSystem','System.Text.Encoding.Extensions',$core,$gameDll)
Add-Type -TypeDefinition (($units -join "`n")+$audit+$checks) -ReferencedAssemblies $refs -CompilerOptions /optimize
New-Item -ItemType Directory -Path $folder | Out-Null
[GreedChamber.BalanceAudit]::Overlap($folder,$Seeds,$FirstSeed)
Get-Content -LiteralPath "$folder/overlap.txt"

# Run in a new pwsh 7 process against the trusted GreedChamber build.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Game,[Parameter(Mandatory)][string]$Output,
      [ValidateRange(1,512)][int]$Seeds=256,
      [ValidateSet(0,1)][int]$Period,
      [switch]$Finalists,[switch]$Actions)
$ErrorActionPreference='Stop'
if($Finalists -and $PSBoundParameters.ContainsKey('Period')){throw 'Finalists covers all periods'}
if($Finalists -and $Actions){throw 'Choose either Finalists or Actions'}
$folder=[IO.Path]::GetFullPath($Output)
if([IO.Path]::GetPathRoot($folder) -ine 'C:\' -or (Test-Path -LiteralPath $folder)){throw 'Use a fresh C: output folder'}
$src=Join-Path $PSScriptRoot '../Source'
$managed=Join-Path $Game 'GreedChamber_Data/Managed'
$core=Join-Path $managed 'UnityEngine.CoreModule.dll'
$gameDll=Join-Path $managed 'Assembly-CSharp.dll'
[void][System.Reflection.Assembly]::LoadFrom($core)
[void][System.Reflection.Assembly]::LoadFrom($gameDll)
# Compile the same classes in memory. Access the pinned model's internal property
# through reflection because this audit runs in a separate assembly.
$units=foreach($name in 'Expedition','ExpeditionGifts','ExpeditionLinks','ExpeditionArts','ChamberSeason','Course','Trial'){
    $code=Get-Content -LiteralPath "$src/$name.cs" -Encoding UTF8 -Raw
    $code=$code.Replace('p.AuthoredChannel','BalanceAudit.Authored(p)')
    if($name -eq 'ExpeditionGifts'){
        $trigger='GiftBonus\s*\+=\s*award\s*;'
        if([regex]::Matches($code,$trigger).Count -ne 1){throw 'Check gift trigger hook'}
        $code=$code -replace $trigger,'GiftBonus+=award; Fired|=1<<id;'
    }
    if($name -eq 'Trial'){$code=$code.Substring(0,$code.IndexOf('    internal sealed class Judge'))+"}"}
    "namespace GreedChamber {`n"+($code -replace 'namespace GreedChamber\s*\{','')
}
# Read the four original patterns without constructing a PlayerPrefs-backed core.
$raw=git -C $PSScriptRoot show "9f99739b53755538f2f91c4d4e1fd7cfd741eb5a:Assets/Scripts/GreedLast/GreedLastRunCore.cs"
$notes=@($raw | Where-Object {$_ -match '^\s*new GreedLastPatternModel\("'} |Select-Object -First 4)
if($LASTEXITCODE -or $notes.Count -ne 4){throw 'Missing pinned deck'}
$audit=Get-Content -LiteralPath "$PSScriptRoot/BalanceAudit.cs" -Encoding UTF8 -Raw
$audit=$audit.Replace('/*DECK*/',($notes -join "`n"))
if($Actions){
    # The fixed 5e9407 build receives only the original dodge inputs. Use
    # the same Gate and Trial definitions and exactly the same input stream.
    $baseline='9e39ebdaa5bf6a988a0403f1a5bf4ad5d402a26b'
    $reference=foreach($name in 'Expedition','ExpeditionGifts','ExpeditionLinks','ExpeditionArts','ChamberSeason'){
        $old=git -C $PSScriptRoot show "${baseline}:Experiments/Rotation/Source/$name.cs"
        if($LASTEXITCODE -or !$old){throw "Missing passive reference $name from $baseline"}
        "namespace GreedChamber.Passive {`n"+(($old -join "`n") -replace 'namespace GreedChamber\s*\{','')
    }
    $units=@("#define ACTIONS_AUDIT")+$units+$reference
}
$refs=@('netstandard','System.Collections','System.Runtime','System.Runtime.Extensions','System.Console','System.IO.FileSystem','System.Text.Encoding.Extensions',$core,$gameDll)
Add-Type -TypeDefinition (($units -join "`n")+$audit) -ReferencedAssemblies $refs -CompilerOptions /optimize
New-Item -ItemType Directory -Path $folder | Out-Null
$phase=if($PSBoundParameters.ContainsKey('Period')){$Period}else{-1}
if($Actions){
    [GreedChamber.BalanceAudit]::Actions($folder,$Seeds,$phase)
    Get-Content -LiteralPath "$folder/actions-summary.txt" -Encoding UTF8
    return
}
if($Finalists){
    [GreedChamber.BalanceAudit]::Finalists($folder,$Seeds)
    return
}
[GreedChamber.BalanceAudit]::Run($folder,$Seeds,$phase)
Get-Content -LiteralPath "$folder/seed72.txt"

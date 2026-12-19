# Called only after a runner has closed its processes and sealed its success report.
# Retain two verified runs per kind. Only directories registered by this hook participate.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Engine','Player','Lab','Startup')][string]$Kind,
    [Parameter(Mandatory)][string]$RunRoot,
    [Parameter(Mandatory)][string]$Id,
    [switch]$Preview
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest

function Test-GreedPlainPath([string]$Path) {
    if (![IO.Path]::IsPathRooted($Path) -or [IO.Path]::GetPathRoot($Path) -ine 'C:\' -or
        [IO.Path]::GetFullPath($Path) -ine $Path -or $Path.Substring(3).Contains(':')) {return $false}
    $part=Get-Item -LiteralPath $Path -Force
    while ($null -ne $part) {
        if ($part.Attributes -band [IO.FileAttributes]::ReparsePoint) {return $false}
        if ($part -is [IO.FileInfo]) {$part=$part.Directory} else {$part=$part.Parent}
    }
    return $true
}

function Get-GreedEvidence([string]$Path,[string]$Key) {
    if (!(Test-GreedPlainPath $Path)) {throw 'Not a local verification directory'}
    if ($Kind -eq 'Lab') {
        foreach ($size in '1280x720','1024x768') {
            $passed=Join-Path $Path "$size\passed.txt"
            if (!(Test-GreedPlainPath $passed) -or !(Get-Content -LiteralPath $passed -Raw).StartsWith("$size ")) {throw 'Missing player result'}
        }
        $proof=Join-Path $Path 'GreedChamber.zip'
        $settings='Chamber\ProjectSettings\ProjectSettings.asset'
        $product='GreedChamber-'+$Key
        $group='Lab'
    } else {
        $proof=if ($Kind -eq 'Startup') {Join-Path $parent "report-startup-$Key.json"} else {Join-Path $Path 'report.json'}
        if (!(Test-GreedPlainPath $proof)) {throw 'Untrusted report'}
        $result=Get-Content -LiteralPath $proof -Raw | ConvertFrom-Json
        if ($result.Succeeded -ne $true -or !$result.CompletedUtc) {throw 'Incomplete verification'}
        if ($Kind -eq 'Startup') {
            if (!$result.OwnProcessStopped -or !$result.ArchiveSHA256 -or !(Test-Path -LiteralPath "$Path\GreedLastPrototype.exe")) {throw 'Not an extracted candidate'}
            return @{Group='Startup';Proof=(Get-FileHash -LiteralPath $proof).Hash}
        }
        if ($result.Id -cne $Key -or $result.SourceHead -cnotmatch '^[0-9a-f]{40}$') {throw 'Wrong report'}
        $group=if($Kind -eq 'Engine'){'Engine-'+$result.Kind}else{'Player'}
        $settings='Project\ProjectSettings\ProjectSettings.asset'
        $product=if($Kind -eq 'Engine'){"EngineLoop-$Key"}else{"Persistence-$Key"}
    }
    $config=Join-Path $Path $settings
    if (!(Test-GreedPlainPath $config) -or !(Test-GreedPlainPath $proof)) {throw 'Invalid verification paths'}
    $yaml=Get-Content -LiteralPath $config -Raw
    if ($yaml -notmatch '(?m)^  companyName: GreedLastPrototypeChecks\r?$' -or
        $yaml -notmatch ('(?m)^  productName: '+[regex]::Escape($product)+'\r?$')) {throw 'Not a Greed isolated product'}
    return @{Group=$group;Proof=(Get-FileHash -LiteralPath $proof).Hash}
}

function Get-GreedTargets([string]$Path) {
    if ($Kind -eq 'Startup') {return @('.')}
    if ($Kind -eq 'Lab') {return @('Chamber\Library','Chamber\Temp','Windows')}
    $items=@('Project\Library','Project\Temp','Project\Assets','Project\Docs')
    if ($Kind -eq 'Player') {$items+='Player'}
    # The export remains reproducible from the checked-in commit. Keep the zip when
    # no remote tracking history contains the commit, including offline work.
    $report=Get-Content -LiteralPath "$Path\report.json" -Raw | ConvertFrom-Json
    if ($Kind -eq 'Engine' -and $report.Kind -eq 'candidate') {
        # Do not discard the expanded build unless its packaged copy still verifies.
        $packages=@(Get-ChildItem -LiteralPath $Path -Filter 'PCReview-candidate-*.json' -File)
        if ($packages.Count -eq 1 -and (Test-GreedPlainPath $packages[0].FullName)) {
            $pkg=Get-Content -LiteralPath $packages[0].FullName -Raw | ConvertFrom-Json
            $expanded=Join-Path $Path 'Project\Builds\GreedLastPrototype'
            if ($pkg.CandidateOnly -and $pkg.Folder -ieq $expanded -and $pkg.SourceHead -ceq $report.SourceHead -and
                [IO.Path]::GetDirectoryName($pkg.Zip) -ieq $Path -and (Test-Path -LiteralPath $pkg.Zip -PathType Leaf) -and
                (Test-GreedPlainPath $pkg.Zip) -and (Get-FileHash -LiteralPath $pkg.Zip).Hash -eq $pkg.ZipSHA256) {
                $items+='Project\Builds\GreedLastPrototype'
            }
        }
    }
    $known=git -C $PSScriptRoot branch -r --contains $report.SourceHead --list 'origin/*' 2>$null
    if ($LASTEXITCODE -eq 0 -and $known -and (Test-Path -LiteralPath "$Path\source.zip" -PathType Leaf)) {
        $items+='source.zip'
    }
    return $items
}

function Get-GreedSignature([string]$Path) {
    if (!(Test-GreedPlainPath $Path)) {throw 'Unsafe target'}
    $node=Get-Item -LiteralPath $Path -Force
    if ($node -is [IO.FileInfo]) {return (Get-FileHash -LiteralPath $Path).Hash}
    $queue=New-Object 'System.Collections.Generic.Stack[IO.DirectoryInfo]'
    $queue.Push($node)
    $lines=New-Object 'System.Collections.Generic.List[string]'
    while($queue.Count) {
        foreach($f in $queue.Pop().EnumerateFileSystemInfos()) {
            if (($f.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $f.Name -in '.git','_Recovery','_Recoveries') {throw 'Linked directory or recovery data'}
            if ($Kind -eq 'Startup' -and $f.FullName -ieq "$Path\.greed-retention-v1.json" -and $f -is [IO.FileInfo]) {continue}
            if ($f -is [IO.DirectoryInfo]) {$queue.Push($f);$lines.Add("D $($f.FullName)")}
            else {$lines.Add("F $($f.FullName) $($f.Length) $($f.LastWriteTimeUtc.Ticks)")}
        }
    }
    $lines.Sort([StringComparer]::Ordinal)
    $digest=[Security.Cryptography.SHA256]::Create()
    try {return [BitConverter]::ToString($digest.ComputeHash([Text.Encoding]::UTF8.GetBytes(($lines -join [char]0))))}
    finally {$digest.Dispose()}
}

$parent=[IO.Path]::GetDirectoryName($RunRoot)
$leaf=[IO.Path]::GetFileName($RunRoot)
$pattern=if($Kind -eq 'Startup'){'^extracted-\d{8}-\d{6}-\d{7}$'}else{'^[a-f0-9]{32}$'}
$expected=if($Kind -eq 'Startup'){"extracted-$Id"}else{$Id}
$locations=@{Engine='EngineLoopChecks';Player='PlayerPersistenceChecks';Startup='StandaloneChecks'}
if ($leaf -cnotmatch $pattern -or $leaf -cne $expected -or
    ($Kind -ne 'Lab' -and ([IO.Path]::GetFileName($parent) -ne $locations[$Kind] -or
    [IO.Path]::GetFileName([IO.Path]::GetDirectoryName($parent)) -ne 'Logs'))) {throw 'Unexpected check root'}
$seal=Get-GreedEvidence $RunRoot $Id
$receipt='.greed-retention-v1.json'
$mark=Join-Path $RunRoot $receipt
if (!$Preview -and (Test-Path -LiteralPath $mark)) {return}
if (!(Test-Path -LiteralPath $mark)) {
    $fingerprints=@{}
    foreach($rel in (Get-GreedTargets $RunRoot)) {
        $target=if($rel -eq '.'){$RunRoot}else{Join-Path $RunRoot $rel}
        if(Test-Path -LiteralPath $target){$fingerprints[$rel]=Get-GreedSignature $target}
    }
    if ($Preview) {return}
    # For startup the receipt lives inside the extraction, outside the signed file list.
    $data=@{Id=$Id;Kind=$Kind;Group=$seal.Group;Proof=$seal.Proof;Files=$fingerprints;Completed=[DateTime]::UtcNow.Ticks}
    $json=$data|ConvertTo-Json -Depth 5
    $stream=[IO.File]::Open($mark,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
    try {$bytes=[Text.Encoding]::UTF8.GetBytes($json);$stream.Write($bytes,0,$bytes.Length)} finally {$stream.Dispose()}
}
if(Get-Process -Name Unity,GreedChamber,GreedLastPrototype,GreedLastPersistenceProbe -ErrorAction SilentlyContinue){return}
$older=foreach($dir in (Get-ChildItem -LiteralPath $parent -Directory)) {
    if($dir.Name -cnotmatch $pattern -or $dir.Name -eq $leaf -or ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)){continue}
    $ticket=Join-Path $dir.FullName $receipt
    if (!(Test-Path -LiteralPath $ticket -PathType Leaf) -or !(Test-GreedPlainPath $ticket)){continue}
    $record=Get-Content -LiteralPath $ticket -Raw | ConvertFrom-Json
    if($record.Kind -ne $Kind -or $record.Group -ne $seal.Group -or $record.Id -cne ($dir.Name -replace '^extracted-','')){continue}
    [pscustomobject]@{Root=$dir.FullName;Ticket=$record;Stamp=[long]$record.Completed}
}
foreach($entry in ($older|Sort-Object Stamp -Descending|Select-Object -Skip 1)) {
    $previous=$entry.Root
    $ticket=$entry.Ticket
    if ([IO.Path]::GetDirectoryName($previous) -ine $parent -or $previous -ieq $RunRoot) {throw 'Outside check parent'}
    try {
        $verified=Get-GreedEvidence $previous $ticket.Id
        if ($verified.Proof -ne $ticket.Proof -or $verified.Group -ne $seal.Group) {continue}
        $targets=Get-GreedTargets $previous
    } catch {Write-Warning "Retained $previous. $_"; continue}
    foreach($rel in $targets) {
        if (!$ticket.Files.PSObject.Properties[$rel]) {continue}
        $target=if($rel -eq '.'){$previous}else{Join-Path $previous $rel}
        if (!(Test-Path -LiteralPath $target)) {continue}
        if (!(($target+'\').StartsWith(($previous+'\'),[StringComparison]::OrdinalIgnoreCase))) {throw 'Outside isolated run'}
        try {if ((Get-GreedSignature $target) -ne $ticket.Files.$rel) {continue}}
        catch {Write-Warning "Retained $target. $_"; continue}
        if ($Preview) {Write-Output $target;continue}
        if ((Resolve-Path -LiteralPath $target).ProviderPath -ine $target) {throw 'Unexpected resolved target'}
        Remove-Item -LiteralPath $target -Force -Recurse -ErrorAction Stop
    }
}

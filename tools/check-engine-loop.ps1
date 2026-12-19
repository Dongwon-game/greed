[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$ProjectPath = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path,
    [string]$UnityEditorPath = 'C:\Program Files\Unity\Hub\Editor\6000.4.3f1\Editor\Unity.exe',
    [switch]$CueOnly,
    [switch]$MenuOnly,
    [switch]$SmokeOnly,
    [switch]$BuildCandidate,
    [string]$ArtifactsDirectory
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if (@(@($CueOnly,$MenuOnly,$SmokeOnly,$BuildCandidate) | Where-Object {$_}).Count -gt 1) { throw 'Choose only one focused engine check.' }
if ($env:OS -ne 'Windows_NT') { throw 'This isolated editor runner supports Windows only.' }
$project = (Resolve-Path -LiteralPath $ProjectPath).Path
if ([IO.Path]::GetPathRoot($project) -ine 'C:\') { throw 'Run Greed checks from a project on the C drive.' }
$artifactBase = if ($ArtifactsDirectory) {
    $directory = Get-Item -LiteralPath $ArtifactsDirectory
    if ($directory -isnot [IO.DirectoryInfo]) { throw 'ArtifactsDirectory must be an existing filesystem directory.' }
    $directory.FullName
} else { $project }
if ([IO.Path]::GetPathRoot($artifactBase) -ine 'C:\') { throw 'Keep Greed check artifacts on the C drive.' }
$unity = (Resolve-Path -LiteralPath $UnityEditorPath).Path
$inputs = @('Assets','Packages','ProjectSettings')
$dirty = @(git -C $project status --porcelain --untracked-files=all -- $inputs)
if ($LASTEXITCODE -ne 0 -or $dirty.Count) { throw 'Review and commit changed game/editor inputs before exporting a check.' }
$head = (git -C $project rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0) { throw 'A committed source identity is required.' }
$mode = if ($BuildCandidate) { 'candidate' } elseif ($SmokeOnly) { 'smoke' } elseif ($MenuOnly) { 'menu' } elseif ($CueOnly) { 'cue' } else { 'full' }
if (!$PSCmdlet.ShouldProcess($project, ('Export a private test product, seed its asset index and run the '+$mode+' engine check'))) { return }
$projectArgument = '(?i)(?:^|\s)-projectPath\s+(?:"'+[regex]::Escape($project.Replace('\','/'))+'"|'+[regex]::Escape($project.Replace('\','/'))+'(?=\s|$))'
$existing = @(Get-CimInstance Win32_Process | Where-Object {
    $_.Name -eq 'GreedLastPrototype.exe' -or ($_.Name -eq 'Unity.exe' -and $_.CommandLine -and $_.CommandLine.Replace('\','/') -match $projectArgument)
})
if ($existing.Count) { throw 'Leave an existing personal Greed editor/player untouched.' }
if ((Get-PSDrive -Name ([IO.Path]::GetPathRoot($artifactBase).Substring(0,1))).Free -lt 2GB) { throw 'Keep at least 2 GB free for the isolated editor.' }

function Read-PersonalPreferences {
    $snapshot = [ordered]@{}
    foreach ($path in @('HKCU:\Software\DefaultCompany\greed last','HKCU:\Software\Unity\UnityEditor\DefaultCompany\greed last')) {
        $values = [ordered]@{}
        if (Test-Path -LiteralPath $path) {
            $key = Get-Item -LiteralPath $path
            try {
                foreach ($name in @($key.GetValueNames() | Sort-Object)) {
                    if ($name.StartsWith('GreedLast.', [StringComparison]::OrdinalIgnoreCase)) {
                        $values[$name] = @{Kind=$key.GetValueKind($name).ToString();Value=$key.GetValue($name)}
                    }
                }
            }
            finally { $key.Dispose() }
        }
        $snapshot[$path] = $values
    }
    return ($snapshot | ConvertTo-Json -Depth 8 -Compress)
}

$before = Read-PersonalPreferences
$settings = Join-Path $project 'ProjectSettings\ProjectSettings.asset'
$settingsHash = (Get-FileHash -LiteralPath $settings -Algorithm SHA256).Hash
$id = [Guid]::NewGuid().ToString('N')
$parent = [IO.Path]::GetFullPath((Join-Path $artifactBase 'Logs\EngineLoopChecks'))
$root = [IO.Path]::GetFullPath((Join-Path $parent $id))
if ([IO.Path]::GetDirectoryName($root) -cne $parent -or (Test-Path -LiteralPath $root)) { throw 'A fresh owned engine export is required.' }
$product = 'EngineLoop-' + $id
if (Test-Path -LiteralPath ('HKCU:\Software\Unity\UnityEditor\GreedLastPrototypeChecks\'+$product)) { throw 'The isolated product must be new.' }
[void][IO.Directory]::CreateDirectory($root)
$processes = [Collections.Generic.List[object]]::new()
$report = [ordered]@{Id=$id;SourceHead=$head;RunnerSHA256=(Get-FileHash -LiteralPath $PSCommandPath).Hash;Kind=$mode;
    StartedUtc=[DateTime]::UtcNow.ToString('O');CompletedUtc='';Succeeded=$false;Error='';
    Scope='Fresh exported editor product; seeded asset-index definition, engine frames and synthetic input in two reload modes. Not native OS input, new screen captures, audible output or device performance.';
    Product=$product;Processes=$processes;EngineReport='';EngineReportSHA256='';IndexSHA256='';SourceArchiveSHA256='';
    SmokeOnly=[bool]$SmokeOnly;SmokePassed=$false;SmokeLogSHA256='';
    BuildCandidate=[bool]$BuildCandidate;CandidateBuildPath='';CandidateBuildInfoSHA256='';CandidateVerificationSHA256='';
    PersonalPreferencesUnchanged=$false;ProjectSettingsUnchanged=$false;OwnTestPreferencesRetained=$true}
if ($SmokeOnly) {
    $report.Scope = 'Fresh exported private editor product, headless Edit-mode smoke assertions only. No Play-mode engine cycles, native desktop input, screen captures or player build.'
}
if ($BuildCandidate) {
    $report.Scope = 'Fresh private editor product, headless smoke and nondevelopment Windows candidate build with static artifact/IL verification. Does not replace the user release or verify native input, screen layout, sound or Play-mode engine cycles.'
}

function Write-EngineProgress([string]$Phase, [string]$Event, [Diagnostics.Process]$Child = $null, [bool]$TimedOut = $false) {
    $pending = $null
    try {
        $path = Join-Path $root 'progress.json'
        $pending = $path + '.pending'
        $owned = if ($null -ne $Child) {
            $startedUtc = $null
            try { $startedUtc = $Child.StartTime.ToUniversalTime().ToString('O') } catch { }
            $exited = $Child.HasExited
            [ordered]@{PID=$Child.Id; StartedUtc=$startedUtc; ExitObserved=$exited;
                ExitCode=$(if ($exited) { $Child.ExitCode }); TimedOut=$TimedOut}
        }
        $snapshot = [ordered]@{Id=$id; SourceHead=$head; Kind=$mode; Phase=$Phase; Event=$Event;
            ObservedUtc=[DateTime]::UtcNow.ToString('O'); OwnedEditor=$owned}
        [IO.File]::WriteAllText($pending,($snapshot|ConvertTo-Json -Depth 4))
        if ([IO.File]::Exists($path)) { [IO.File]::Replace($pending,$path,[NullString]::Value) }
        else { [IO.File]::Move($pending,$path) }
    }
    catch {
        # Diagnostics must not interrupt the owned editor's wait or cleanup.
        if ($pending) { try { [IO.File]::Delete($pending) } catch { } }
    }
}

function Invoke-OwnedEditor([string[]]$Arguments, [int]$Timeout, [string]$Kind) {
    Write-EngineProgress $Kind 'launching'
    $p = Start-Process -FilePath $unity -ArgumentList (@('-disableaudio') + $Arguments) -WindowStyle Hidden -PassThru
    $entry = [pscustomobject]@{Kind=$Kind;PID=$p.Id;ExitCode=$null;Stopped=$false;TimedOut=$false}
    $processes.Add($entry)
    try {
        Write-EngineProgress $Kind 'started' $p
        if (!$p.WaitForExit($Timeout)) {
            $entry.TimedOut=$true; $p.Kill(); [void]$p.WaitForExit(10000)
            throw ($Kind+' timed out; only its owned editor was stopped.')
        }
        $p.Refresh(); $entry.ExitCode=$p.ExitCode
        if ($p.ExitCode -ne 0) { throw ($Kind+' failed; inspect its preserved log/report.') }
    }
    finally {
        try {
            $p.Refresh(); $entry.Stopped=$p.HasExited
            Write-EngineProgress $Kind 'exit-check' $p $entry.TimedOut
        }
        finally { $p.Dispose() }
    }
}

function Read-OwnedEngineReport([string]$Copy) {
    $directory = Join-Path $Copy 'Logs\PlayModeChecks'
    $latest = Join-Path $directory 'latest-report.json'
    if (!(Test-Path -LiteralPath $latest)) { return $null }
    $latestText = [IO.File]::ReadAllText($latest)
    $engine = $latestText | ConvertFrom-Json
    if ([string]::IsNullOrEmpty($engine.archivedReport) -or [IO.Path]::GetFileName($engine.archivedReport) -cne $engine.archivedReport) {
        throw 'Unsafe archived report path.'
    }
    if ([string]::Equals($engine.archivedReport,'latest-report.json',[StringComparison]::OrdinalIgnoreCase)) { throw 'The archived engine report must be distinct from its latest alias.' }
    $path = Join-Path $directory $engine.archivedReport
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw 'The archived engine report is missing.' }
    $bytes = [IO.File]::ReadAllBytes($path)
    $reader = [IO.StreamReader]::new([IO.MemoryStream]::new($bytes,$false),[Text.Encoding]::UTF8,$true)
    try { $archivedText = $reader.ReadToEnd() } finally { $reader.Dispose() }
    if (![string]::Equals($latestText,$archivedText,[StringComparison]::Ordinal)) { throw 'The latest engine report must match its archived report.' }
    $archived = $archivedText | ConvertFrom-Json
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $digest = [BitConverter]::ToString($sha.ComputeHash($bytes)).Replace('-','') } finally { $sha.Dispose() }
    return [pscustomobject]@{Data=$archived;Path=$path;SHA256=$digest}
}

try {
    [IO.File]::Copy($PSCommandPath,(Join-Path $root 'runner.ps1'),$false)
    [IO.File]::WriteAllText((Join-Path $root 'prepared.json'),($report|ConvertTo-Json -Depth 8))
    Write-EngineProgress 'source-export' 'starting'
    $archive = Join-Path $root 'source.zip'
    git -C $project archive --format=zip ('--output='+$archive) $head
    if ($LASTEXITCODE -ne 0) { throw 'Source export failed.' }
    $report.SourceArchiveSHA256=(Get-FileHash -LiteralPath $archive).Hash
    $copy = Join-Path $root 'Project'
    Expand-Archive -LiteralPath $archive -DestinationPath $copy
    $userSettings = Join-Path $copy 'UserSettings'
    [void][IO.Directory]::CreateDirectory($userSettings)
    $index = Join-Path $userSettings 'Search.index'
    if (Test-Path -LiteralPath $index) { throw 'Do not replace an exported user index.' }
    $definition = [ordered]@{name='Assets';roots=@('Assets');includes=@();excludes=@('Assets/Temp/','Assets/External/');
        options=[ordered]@{types=$true;properties=$true;extended=$false;dependencies=$true};baseScore=999}
    [IO.File]::WriteAllText($index,($definition|ConvertTo-Json -Depth 5),[Text.UTF8Encoding]::new($false))
    $report.IndexSHA256=(Get-FileHash -LiteralPath $index).Hash
    Invoke-OwnedEditor @('-batchmode','-nographics','-quit','-projectPath',('"'+$copy+'"'),
        '-executeMethod','GreedLast.Editor.GreedLastEngineLoopBootstrap.Prepare','-greed-engine-id',$id,
        '-logFile',('"'+(Join-Path $root 'prepare.log')+'"')) 600000 'prepare'
    $prepared = Get-Content -LiteralPath (Join-Path $root 'prepared-engine-project.json') -Raw | ConvertFrom-Json
    if ($prepared.id -cne $id -or $prepared.company -cne 'GreedLastPrototypeChecks' -or $prepared.product -cne $product) {
        throw 'Prepared identity mismatch.'
    }
    if ($SmokeOnly) {
        $smokeLog = Join-Path $root 'smoke.log'
        Invoke-OwnedEditor @('-batchmode','-nographics','-quit','-projectPath',('"'+$copy+'"'),
            '-executeMethod','GreedLast.Editor.GreedLastEngineLoopBootstrap.RunSmoke','-greed-engine-id',$id,
            '-logFile',('"'+$smokeLog+'"')) 600000 'smoke'
        $report.SmokePassed = [bool](Select-String -LiteralPath $smokeLog -SimpleMatch 'Greed Last prototype smoke check passed:')
        $report.SmokeLogSHA256 = (Get-FileHash -LiteralPath $smokeLog).Hash
        if (!$report.SmokePassed) { throw 'The isolated editor exited without a completed smoke check.' }
        $report.Succeeded=$true
    } elseif ($BuildCandidate) {
        $buildLog = Join-Path $root 'candidate-build.log'
        Invoke-OwnedEditor @('-batchmode','-nographics','-quit','-projectPath',('"'+$copy+'"'),
            '-executeMethod','GreedLast.Editor.GreedLastEngineLoopBootstrap.BuildReviewCandidate','-greed-engine-id',$id,
            '-logFile',('"'+$buildLog+'"')) 900000 'candidate-build'
        $report.SmokePassed = [bool](Select-String -LiteralPath $buildLog -SimpleMatch 'Greed Last prototype smoke check passed:')
        $report.SmokeLogSHA256 = (Get-FileHash -LiteralPath $buildLog).Hash
        if (!$report.SmokePassed) { throw 'The candidate build did not complete its smoke check.' }
        $report.CandidateBuildPath = Join-Path $copy 'Builds/GreedLastPrototype'
        $report.CandidateBuildInfoSHA256 = (Get-FileHash -LiteralPath (Join-Path $report.CandidateBuildPath 'VerifiedBuildInfo.json')).Hash
        $verification = & (Join-Path $project 'tools/verify-prototype-build.ps1') -ProjectPath $copy -UnityEditorPath $unity
        $verificationPath = Join-Path $root 'candidate-verification.json'
        [IO.File]::WriteAllText($verificationPath,[string]$verification)
        $report.CandidateVerificationSHA256 = (Get-FileHash -LiteralPath $verificationPath).Hash
        $report.Succeeded=$true
    } else {
    # Two full 630-second cycles plus editor startup and report publication.
    $timeout = if ($CueOnly -or $MenuOnly) { 600000 } else { 1380000 }
    Invoke-OwnedEditor @('-batchmode','-force-d3d11','-projectPath',('"'+$copy+'"'),
        '-executeMethod','GreedLast.Editor.GreedLastEngineLoopBootstrap.Run','-greed-engine-id',$id,'-greed-engine-kind',$mode,
        '-logFile',('"'+(Join-Path $root 'engine.log')+'"')) $timeout 'engine'
    $read = Read-OwnedEngineReport $copy
    if ($null -eq $read) { throw 'The engine did not publish its report.' }
    $engine = $read.Data
    $report.EngineReport=$read.Path
    $report.EngineReportSHA256=$read.SHA256
    if (!$engine.succeeded -or !$engine.personalPreferencesUnchanged -or $engine.practicePreferenceRestorationPending -or
        @($engine.cycles).Count -ne 2 -or $engine.trapCueOnly -ne [bool]$CueOnly -or
        $engine.menuComparisonOnly -ne [bool]$MenuOnly -or $engine.fullLoopIncluded -ne (!$CueOnly -and !$MenuOnly)) {
        throw 'Required engine coverage or fixture preference restoration did not complete.'
    }
    $report.Succeeded=$true
    }
}
catch {
    $report.Error=$_.Exception.ToString()
    try {
        $failure = Read-OwnedEngineReport (Join-Path $root 'Project')
        if ($null -ne $failure) {
            $report.EngineReport=$failure.Path
            $report.EngineReportSHA256=$failure.SHA256
            if (![string]::IsNullOrEmpty($failure.Data.error)) { $report.Error += ' Engine: '+$failure.Data.error }
        }
    }
    catch { $report.Error += ' Engine report read failed: '+$_.Exception.Message }
}
finally {
    $report.PersonalPreferencesUnchanged=$before -ceq (Read-PersonalPreferences)
    $report.ProjectSettingsUnchanged=$settingsHash -ceq (Get-FileHash -LiteralPath $settings).Hash
    $report.Succeeded=$report.Succeeded -and $report.PersonalPreferencesUnchanged -and $report.ProjectSettingsUnchanged -and
        @($processes|Where-Object{!$_.Stopped -or $_.TimedOut -or $_.ExitCode -ne 0}).Count -eq 0
    $report.CompletedUtc=[DateTime]::UtcNow.ToString('O')
    [IO.File]::WriteAllText((Join-Path $root 'report.json'),($report|ConvertTo-Json -Depth 9))
}
[ordered]@{Report=(Join-Path $root 'report.json');SHA256=(Get-FileHash -LiteralPath (Join-Path $root 'report.json')).Hash;
    Succeeded=$report.Succeeded;Kind=$mode;PersonalPreferencesUnchanged=$report.PersonalPreferencesUnchanged;
    ProjectSettingsUnchanged=$report.ProjectSettingsUnchanged;Error=$report.Error}|ConvertTo-Json -Depth 4
if (!$report.Succeeded) { throw 'Isolated engine check did not complete. Preserve its reports; no personal preferences were reset.' }
try { & (Join-Path $PSScriptRoot 'complete-greed-check.ps1') -Kind Engine -RunRoot $root -Id $id }
catch { Write-Warning "Greed cleanup skipped: $_" }

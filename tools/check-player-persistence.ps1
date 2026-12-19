[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$ProjectPath = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path,
    [string]$UnityEditorPath = 'C:\Program Files\Unity\Hub\Editor\6000.4.3f1\Editor\Unity.exe',
    [string]$VerifiedReleasePath,
    [switch]$CaptureFrames,
    [switch]$CaptureStraightRunClip,
    [switch]$CaptureCorridorCourseClip,
    [switch]$CaptureNormalRunClip,
    [switch]$CheckTwoMinuteInfinite,
    [switch]$MotionComfortOff,
    [switch]$InteractiveWindow,
    [switch]$InteractiveChoiceKeys,
    [switch]$InteractiveLoadout,
    [switch]$InteractiveMenus,
    [ValidateRange(1, 60)]
    [int]$MenuWaitMinutes = 10,
    [switch]$InteractiveBoards,
    [switch]$BackgroundResults,
    [switch]$UnreadableSave,
    [switch]$PracticeQuit,
    [switch]$ScopedGoals,
    [switch]$GiftHistory,
    [switch]$SameSetupRetry,
    [switch]$NormalFailureFrames,
    [switch]$AudioBoundaries,
    [ValidateSet('1280x720','960x540','1024x768')]
    [string]$FrameSize = '1280x720',
    [string]$ArtifactsDirectory
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if ($CheckTwoMinuteInfinite -and ($GiftHistory -or $SameSetupRetry -or $NormalFailureFrames -or
    $AudioBoundaries -or $PracticeQuit -or $UnreadableSave -or $InteractiveLoadout -or
    $InteractiveMenus -or $InteractiveBoards -or $InteractiveChoiceKeys -or $InteractiveWindow)) {
    throw 'Two-minute infinite verification requires the standard hidden save-to-infinite sequence.'
}
if ($PSBoundParameters.ContainsKey('MenuWaitMinutes') -and !$InteractiveMenus) {
    throw 'MenuWaitMinutes requires InteractiveMenus.'
}
if ($PSBoundParameters.ContainsKey('FrameSize') -and !$CaptureFrames -and !$CaptureNormalRunClip -and !$SameSetupRetry -and !$NormalFailureFrames) {
    throw 'FrameSize requires CaptureFrames, CaptureNormalRunClip, SameSetupRetry or NormalFailureFrames.'
}
if ($MotionComfortOff -and !$CaptureFrames) {
    throw 'MotionComfortOff requires CaptureFrames.'
}
if (($CaptureStraightRunClip -or $CaptureCorridorCourseClip) -and (!$CaptureFrames -or $MotionComfortOff -or $FrameSize -ne '960x540')) {
    throw 'Run clips require CaptureFrames, FrameSize 960x540 and the default motion settings.'
}
if ($CaptureNormalRunClip -and ($FrameSize -ne '960x540' -or $MotionComfortOff -or $InteractiveWindow -or
    $InteractiveChoiceKeys -or $InteractiveLoadout -or $InteractiveMenus -or $InteractiveBoards -or
    $ScopedGoals -or $GiftHistory -or $UnreadableSave -or $PracticeQuit -or $BackgroundResults)) {
    throw 'The complete normal-run clip requires FrameSize 960x540 and the standard offscreen sequence.'
}
$frameWidth, $frameHeight = $FrameSize -split 'x'
if ($InteractiveChoiceKeys -and ($CaptureFrames -or $InteractiveWindow -or $InteractiveLoadout -or $InteractiveMenus -or
    $InteractiveBoards -or $BackgroundResults -or $UnreadableSave -or $PracticeQuit -or $ScopedGoals -or $GiftHistory)) {
    throw 'Choose native consecutive choice keys separately from every other mode.'
}
if ($InteractiveBoards -and ($CaptureFrames -or $InteractiveWindow -or $InteractiveLoadout -or $InteractiveMenus -or $BackgroundResults -or $UnreadableSave -or $PracticeQuit -or $ScopedGoals -or $GiftHistory)) {
    throw 'Choose native profile/record inspection separately from every other mode.'
}
if ($GiftHistory -and ($ScopedGoals -or $PracticeQuit -or $UnreadableSave -or $CaptureFrames -or $InteractiveWindow -or $InteractiveLoadout -or $InteractiveMenus -or $BackgroundResults)) {
    throw 'Choose the private gift-history check separately from all other modes.'
}
if ($SameSetupRetry -and ($ScopedGoals -or $GiftHistory -or $PracticeQuit -or $UnreadableSave -or $CaptureFrames -or
    $CaptureNormalRunClip -or $InteractiveWindow -or $InteractiveLoadout -or $InteractiveMenus -or $InteractiveBoards -or
    $InteractiveChoiceKeys -or $BackgroundResults)) {
    throw 'Choose the hidden same-setup retry check separately from all other modes.'
}
if ($NormalFailureFrames -and ($SameSetupRetry -or $ScopedGoals -or $GiftHistory -or $PracticeQuit -or $UnreadableSave -or
    $CaptureFrames -or $CaptureNormalRunClip -or $InteractiveWindow -or $InteractiveLoadout -or $InteractiveMenus -or
    $InteractiveBoards -or $InteractiveChoiceKeys -or $BackgroundResults)) {
    throw 'Choose the hidden normal failure frame check separately from all other modes.'
}
if ($AudioBoundaries -and ($NormalFailureFrames -or $SameSetupRetry -or $ScopedGoals -or $GiftHistory -or $PracticeQuit -or
    $UnreadableSave -or $CaptureFrames -or $CaptureNormalRunClip -or $InteractiveWindow -or $InteractiveLoadout -or
    $InteractiveMenus -or $InteractiveBoards -or $InteractiveChoiceKeys -or $BackgroundResults)) {
    throw 'Choose the muted audio controls check separately from all other modes.'
}
if ($ScopedGoals -and ($PracticeQuit -or $UnreadableSave -or $CaptureFrames -or $InteractiveWindow -or $InteractiveLoadout -or $InteractiveMenus)) {
    throw 'Choose scoped goals with only the optional background callback mode.'
}
if ($PracticeQuit -and ($CaptureFrames -or $InteractiveWindow -or $InteractiveLoadout -or $InteractiveMenus -or $BackgroundResults -or $UnreadableSave)) {
    throw 'Choose the private practice-quit check separately from all other modes.'
}
if ($UnreadableSave -and ($CaptureFrames -or $InteractiveWindow -or $InteractiveLoadout -or $InteractiveMenus -or $BackgroundResults)) {
    throw 'Choose the private unreadable-save check separately from all other modes.'
}
if ($env:OS -ne 'Windows_NT') { throw 'This cross-process probe supports Windows only.' }
if ($CaptureFrames -and $InteractiveWindow) { throw 'Choose offscreen capture or interactive window checks, not both.' }
if ($BackgroundResults -and $InteractiveWindow) { throw 'Choose background callback checks or interactive window input, not both.' }
if ($InteractiveLoadout -and ($CaptureFrames -or $InteractiveWindow -or $BackgroundResults -or $InteractiveMenus)) {
    throw 'Choose the native loadout loop separately from capture, close-only and background modes.'
}
if ($InteractiveMenus -and ($CaptureFrames -or $InteractiveWindow -or $BackgroundResults)) {
    throw 'Choose native menu gestures separately from capture, close-only and background modes.'
}
$project = (Resolve-Path -LiteralPath $ProjectPath).Path
if ([IO.Path]::GetPathRoot($project) -ine 'C:\') { throw 'Run Greed checks from a project on the C drive.' }
$artifactBase = if ($ArtifactsDirectory) {
    $directory = Get-Item -LiteralPath $ArtifactsDirectory
    if ($directory -isnot [IO.DirectoryInfo]) { throw 'ArtifactsDirectory must be an existing filesystem directory.' }
    $directory.FullName
} else { $project }
if ([IO.Path]::GetPathRoot($artifactBase) -ine 'C:\') { throw 'Keep Greed check artifacts on the C drive.' }
$unity = (Resolve-Path -LiteralPath $UnityEditorPath).Path
$settings = Join-Path $project 'ProjectSettings\ProjectSettings.asset'
$settingsHash = (Get-FileHash -LiteralPath $settings -Algorithm SHA256).Hash
$runtimeInputs = @('Assets', 'Packages', 'ProjectSettings')
$dirty = @(git -C $project status --porcelain --untracked-files=all -- $runtimeInputs)
if ($LASTEXITCODE -ne 0 -or $dirty.Count) { throw 'Commit or review changed game inputs before exporting a probe.' }
$head = (git -C $project rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0) { throw 'A committed source identity is required.' }
$existing = @(Get-CimInstance Win32_Process | Where-Object {
    $_.Name -eq 'GreedLastPrototype.exe' -or
        ($_.Name -eq 'Unity.exe' -and $_.CommandLine -like ('*' + $project + '*'))
})
if ($existing.Count) { throw 'Leave the existing personal Greed editor/player untouched.' }

function Read-PersonalPreferences {
    $snapshot = [ordered]@{}
    foreach ($path in @('HKCU:\Software\DefaultCompany\greed last',
        'HKCU:\Software\Unity\UnityEditor\DefaultCompany\greed last')) {
        $values = [ordered]@{}
        if (Test-Path -LiteralPath $path) {
            $key = Get-Item -LiteralPath $path
            try {
                foreach ($name in @($key.GetValueNames() | Sort-Object)) {
                    if ($name.StartsWith('GreedLast.', [StringComparison]::OrdinalIgnoreCase)) {
                        $values[$name] = @{Kind=$key.GetValueKind($name).ToString(); Value=$key.GetValue($name)}
                    }
                }
            }
            finally { $key.Dispose() }
        }
        $snapshot[$path] = $values
    }
    return ($snapshot | ConvertTo-Json -Depth 8 -Compress)
}

$operation = if ($GiftHistory) { 'Seed three synthetic gift histories in a unique product, then verify metadata and two uses/auto-empty across five normal-exit Windows processes with transient synthetic core checks' }
    elseif ($SameSetupRetry) { 'Retry the same infinite setup, verify both slot paths, and open the real records and review in hidden Windows' }
    elseif ($NormalFailureFrames) { 'Render two natural normal-run failures before and after the core and verify their separate stored attempts in three hidden Windows processes' }
    elseif ($AudioBoundaries) { 'Check the private muted player audio settings, pause, focus loss, cue cancellation and music clock' }
    elseif ($PracticeQuit) { 'Verify incomplete, short review and completed first practice across normal quit and five fresh private player processes, without advancing gameplay records' }
    elseif ($UnreadableSave) { 'Seed unreadable data only in a new private test product, then verify real blocked boots, locked commands, retries and preservation across three normal-exit processes' }
    elseif ($InteractiveLoadout) { 'Build a private native S3 save/cancel/two-start/auto-empty loop; await external menu input and closure, then verify fresh processes' }
    elseif ($InteractiveMenus) { 'Prepare two private normal courses and one S3 save; await native comparison gestures without overwriting, then verify the slot and candidate in fresh processes' }
    elseif ($InteractiveBoards) { 'Prepare one private normal clear, await external profile/record inspection without saving or consuming, then verify two fresh processes' }
    elseif ($InteractiveChoiceKeys) { 'Open one private legacy card run for two native hold/release/fresh-arrow choice transitions, then verify the clear across two fresh processes' }
    elseif ($InteractiveWindow) { 'Build an isolated interactive test player; await external practice/pause/resume and window closure, then verify fresh-process persistence' }
    else { 'Export an isolated test project, build its unique product and run ten normal-exit/relaunch phases' }
if (!$PSCmdlet.ShouldProcess($project, $operation)) { return }
$release = if ($VerifiedReleasePath) { (Resolve-Path -LiteralPath $VerifiedReleasePath).Path }
    else { Join-Path $project 'Builds\GreedLastPrototype' }
if (!(Test-Path -LiteralPath (Join-Path $release 'VerifiedBuildInfo.json') -PathType Leaf)) {
    throw 'Provide -VerifiedReleasePath for an existing verified Windows build before exporting or launching a probe.'
}
# Preserve dirty-source and -WhatIf precedence; then validate before any export
# or Unity launch, including metadata, file digests and fixture exclusion.
$releaseVerification = & (Join-Path $project 'tools/verify-prototype-build.ps1') -ProjectPath $project -BuildPath $release -UnityEditorPath $unity | ConvertFrom-Json
$releaseInfoSHA256 = (Get-FileHash -LiteralPath (Join-Path $release 'VerifiedBuildInfo.json')).Hash
$personalPreferencesBefore = Read-PersonalPreferences
$id = [Guid]::NewGuid().ToString('N')
$expectedParent = [IO.Path]::GetFullPath((Join-Path $artifactBase 'Logs\PlayerPersistenceChecks'))
$root = [IO.Path]::GetFullPath((Join-Path $expectedParent $id))
if ([IO.Path]::GetDirectoryName($root) -cne $expectedParent -or (Test-Path -LiteralPath $root)) {
    throw 'A new isolated directory inside the probe root is required.'
}
if ((Get-PSDrive -Name ([IO.Path]::GetPathRoot($root).Substring(0,1))).Free -lt 2GB) {
    throw 'Keep at least 2 GB free before creating the isolated source/build cache.'
}
$registryPath = 'HKCU:\Software\GreedLastPrototypeChecks\Persistence-' + $id
if (Test-Path -LiteralPath $registryPath) { throw 'The unique test product must not already have preferences.' }
[void][IO.Directory]::CreateDirectory($root)
$processes = [Collections.Generic.List[object]]::new()
$report = [ordered]@{Id=$id; SourceHead=$head; RunnerSHA256=(Get-FileHash -LiteralPath $PSCommandPath -Algorithm SHA256).Hash;
    VerifiedReleasePath=$release;VerifiedReleaseInfoSHA256=$releaseInfoSHA256;VerifiedReleaseRuntimeSHA256=$releaseVerification.RuntimeAssemblySha256;
    ProbeExecutableSHA256=''; ProbeRuntimeSHA256='';
    StartedUtc=[DateTime]::UtcNow.ToString('O'); CompletedUtc='';
    Succeeded=$false; Error=''; FailedPhase=''; PersonalPreferencesUnchanged=$false; ProjectSettingsUnchanged=$false;
    Scope='Isolated copied-source Windows player. Actual Application.Quit and fresh processes, real frames and app commands; not OS window-close input, forced-kill recovery, audible output, physical touch or device performance.';
    RegistryPath=$registryPath; Processes=$processes; Phases=@(); Inputs=@(); SafetyControls=@();
    OffscreenCaptureRequested=[bool]$CaptureFrames; MotionComfortOffRequested=[bool]$MotionComfortOff; InteractiveWindowRequested=[bool]$InteractiveWindow;
    PlayerLogChecks=@(); OwnTestPreferencesRetained=$true}
$report.BackgroundResultsRequested = [bool]$BackgroundResults
$report.StraightRunClipRequested = [bool]$CaptureStraightRunClip
$report.CorridorCourseClipRequested = [bool]$CaptureCorridorCourseClip
$report.NormalRunClipRequested = [bool]$CaptureNormalRunClip
$report.TwoMinuteInfiniteRequested = [bool]$CheckTwoMinuteInfinite
$report.InteractiveLoadoutRequested = [bool]$InteractiveLoadout
$report.InteractiveMenusRequested = [bool]$InteractiveMenus
$report.MenuWaitMinutes = if ($InteractiveMenus) { $MenuWaitMinutes } else { 0 }
$report.InteractiveBoardsRequested = [bool]$InteractiveBoards
$report.InteractiveChoiceKeysRequested = [bool]$InteractiveChoiceKeys
$report.UnreadableSaveRequested = [bool]$UnreadableSave
$report.PracticeQuitRequested = [bool]$PracticeQuit
$report.ScopedGoalsRequested = [bool]$ScopedGoals
$report.GiftHistoryRequested = [bool]$GiftHistory
$report.PrivateEditorIdentityVerified = $false
$report.PrivateEditorIdentityReportSHA256 = ''
if ($GiftHistory) {
    $report.Scope = 'Five fresh private Windows processes: three seeded authoritative gift-history records, metadata/two uses/automatic emptying and repeated third-use rejection across normal Application.Quit/relaunch. Transient public-core synthetic clocks verify prepared stacks/bonuses and six first judgements; not actual normal clears, real-time infinite runs, native input/capture, personal recovery, audible output or phone testing.'
}
if ($PracticeQuit) {
    $report.Scope = 'Six fresh private players: pause menu lobby return and normal quit, two-action review, full first-practice completion before result action, repeated completion/entry restoration and actual lobby exit through the Escape route. Synthetic app commands without desktop input.'
}
if ($UnreadableSave) {
    $report.Scope = 'Intentionally unreadable data only in a fresh isolated product; real blocked boot, locked UI/app commands, retry and normal-exit/relaunch preservation. Not desktop input/capture, personal data reset/recovery, forced kill, audio or phone testing.'
}
if ($BackgroundResults) {
    $report.Scope = 'Isolated real-frame Windows player with explicit app pause/focus callbacks before quit and ten fresh processes. Not actual OS suspension, forced kill, native window input, audible output or physical mobile testing.'
}
if ($ScopedGoals) { $report.Scope += ' Private synthetic lobby notices seed scoped goals; actual chapter/section judgements, normal quit and fresh-process records verify their outcomes.' }
if ($InteractiveWindow) {
    $report.Scope = 'Interactive isolated player window phases and fresh-process persistence. External UI actions must be separately observed and recorded; this script does not identify the close trigger or claim physical timing, audible output or device performance.'
}
if ($InteractiveLoadout) {
    $report.Scope = 'Private SDK-driven practice/normal setup, then external native S3 save, preparation cancel, two infinite starts/natural ends and OS close; fresh processes verify persistence. External UI evidence is required. Not manual rhythm timing, audible output or phone performance.'
}
if ($InteractiveMenus) {
    $report.Scope = 'Private SDK practice/two normal courses and one S3 save, then native comparison body/handle drags and post-focus fresh handle recovery without overwriting; original slot and new candidate remain across normal close and fresh processes. External input evidence required. Not physical rhythm, audio or phone testing.'
}
if ($InteractiveBoards) {
    $report.Scope = 'Private SDK practice/normal clear in an offscreen process, then external native profile pages/record board and normal close. Optional focused record chord receipts identify input edges in the same Unity frame. Two fresh processes verify the untouched candidate/record. No personal state reset, audible output or physical rhythm assessment.'
}
if ($InteractiveChoiceKeys) {
    $report.Scope = 'Private native window with the legacy consecutive-card flow enabled for two observed arrow-key holds/releases/fresh presses. Normal closure and two fresh processes verify the unsaved clear candidate.'
}

function Assert-CleanPlayerLog([string]$path) {
    $content = [IO.File]::ReadAllText($path)
    $count = [regex]::Matches($content, '(?m)^[^\r\n]*(?:Exception(?=:|[\s(])|error CS\d+)[^\r\n]*$').Count
    if ($count -ne 0) { throw ('Unexpected runtime exception lines in player log: ' + $count) }
    return @{Name=[IO.Path]::GetFileName($path); ExceptionLines=$count;
        SHA256=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash}
}

function Invoke-OwnedProcess([string]$file, [string[]]$arguments, [int]$timeout, [string]$kind, [int]$expectedExit = 0, [bool]$interactive = $false) {
    $style = if ($interactive) { 'Normal' } else { 'Hidden' }
    # The offline mix phase needs the engine; its probe owns the listener and capture mute.
    if ($kind -ne 'audio-boundaries') { $arguments = @('-disableaudio') + $arguments }
    $p = Start-Process -FilePath $file -ArgumentList $arguments -WindowStyle $style -PassThru
    $entry = [pscustomobject]@{Kind=$kind; ProcessId=$p.Id; ExitCode=$null; ExpectedExitCode=$expectedExit; Stopped=$false; TimedOut=$false}
    $processes.Add($entry)
    try {
        if (!$p.WaitForExit($timeout)) {
            $entry.TimedOut = $true
            $p.Kill()
            [void]$p.WaitForExit(10000)
            throw ($kind + ' timed out; only its own isolated process was stopped.')
        }
        $p.Refresh()
        $entry.ExitCode = $p.ExitCode
        if ($entry.ExitCode -ne $expectedExit) { throw ($kind + ' failed with exit code ' + $entry.ExitCode) }
    }
    finally {
        $p.Refresh()
        $entry.Stopped = $p.HasExited
        $p.Dispose()
    }
}

try {
    [IO.File]::Copy($PSCommandPath, (Join-Path $root 'runner.ps1'), $false)
    if ((Get-FileHash -LiteralPath (Join-Path $root 'runner.ps1') -Algorithm SHA256).Hash -cne $report.RunnerSHA256) {
        throw 'The preserved runner must match its report identity.'
    }
    $archive = Join-Path $root 'source.zip'
    git -C $project archive --format=zip ('--output=' + $archive) $head
    if ($LASTEXITCODE -ne 0) { throw 'Committed source export failed.' }
    $copy = Join-Path $root 'Project'
    Expand-Archive -LiteralPath $archive -DestinationPath $copy
    foreach ($asset in @(
        @{Source='Assets\Editor\GreedLastPlayerPersistenceBuilder.cs'; Destination='Assets\Editor\GreedLastPlayerPersistenceBuilder.cs'},
        @{Source='Assets\Editor\GreedLastPlayerPersistenceProbe.cs.txt'; Destination='Assets\Scripts\GreedLastPlayerPersistenceProbe.cs'}
    )) {
        $source = Join-Path $copy $asset.Source
        $destination = Join-Path $copy $asset.Destination
        if (!(Test-Path -LiteralPath $source -PathType Leaf)) { throw 'Exported committed probe source is missing.' }
        $relativePath = $asset.Source.Replace('\','/')
        $canonicalBlob = (git -C $project rev-parse ($head+':'+$relativePath)).Trim()
        if ($LASTEXITCODE -ne 0) { throw 'Committed probe blob missing.' }
        $exportedBlob = (git -C $project hash-object ('--path='+$relativePath) -- $source).Trim()
        if ($LASTEXITCODE -ne 0 -or $exportedBlob -cne $canonicalBlob) {
            throw 'Exported probe source differs from its committed blob.'
        }
        if (![string]::Equals($source,$destination,[StringComparison]::OrdinalIgnoreCase)) {
            [IO.File]::Copy($source, $destination, $true)
        }
        $digest = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash
        if ((Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash -cne $digest) { throw 'Probe source copy mismatch.' }
        $report.Inputs += @{Path=$asset.Source; SHA256=$digest; CanonicalBlob=$canonicalBlob}
    }
    [IO.File]::WriteAllText((Join-Path $root 'prepared.json'), ($report | ConvertTo-Json -Depth 8))
    $buildLog = Join-Path $root 'build.log'
    Write-Verbose ('Building isolated persistence product: ' + $root)
    Invoke-OwnedProcess $unity @('-batchmode','-nographics','-quit','-projectPath',('"'+$copy+'"'),
        '-executeMethod','GreedLast.Editor.GreedLastPlayerPersistenceBuilder.Build','-greed-probe-id',$id,
        '-logFile',('"'+$buildLog+'"')) 900000 'isolated-build'
    $info = Get-Content -LiteralPath (Join-Path $root 'build.json') -Raw | ConvertFrom-Json
    if ($info.id -cne $id -or $info.company -cne 'GreedLastPrototypeChecks' -or $info.product -cne ('Persistence-' + $id) -or
        !$info.privateEditorIdentityRetained -or $info.editorCompany -cne $info.company -or $info.editorProduct -cne $info.product) {
        throw 'Isolated build identity mismatch.'
    }
    $identityLog = Join-Path $root 'editor-identity.log'
    Invoke-OwnedProcess $unity @('-batchmode','-nographics','-quit','-projectPath',('"'+$copy+'"'),
        '-executeMethod','GreedLast.Editor.GreedLastPlayerPersistenceBuilder.VerifyEditorIdentity','-greed-probe-id',$id,
        '-logFile',('"'+$identityLog+'"')) 180000 'private-editor-identity'
    $identityPath = Join-Path $root 'editor-identity.json'
    $identity = Get-Content -LiteralPath $identityPath -Raw | ConvertFrom-Json
    if (!$identity.privateIdentity -or $identity.id -cne $id -or $identity.company -cne $info.company -or
        $identity.product -cne $info.product -or $identity.settingsCompany -cne $info.company -or $identity.settingsProduct -cne $info.product) {
        throw 'Reopened private Editor identity did not match the isolated player.'
    }
    $report.PrivateEditorIdentityVerified = $true
    $report.PrivateEditorIdentityReportSHA256 = (Get-FileHash -LiteralPath $identityPath).Hash
    $exe = Join-Path $root 'Player\GreedLastPersistenceProbe.exe'
    if ((Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash -cne $info.executableSha256) { throw 'Isolated executable digest mismatch.' }
    $probeDll = Join-Path $root 'Player\GreedLastPersistenceProbe_Data\Managed\Assembly-CSharp.dll'
    if ((Get-FileHash -LiteralPath $probeDll -Algorithm SHA256).Hash -cne $info.runtimeSha256) { throw 'Isolated runtime digest mismatch.' }
    $report.ProbeExecutableSHA256 = $info.executableSha256
    $report.ProbeRuntimeSHA256 = $info.runtimeSha256

    Write-Verbose 'Checking isolated builder and player output-path rejection.'
    $buildInfoHash = (Get-FileHash -LiteralPath (Join-Path $root 'build.json') -Algorithm SHA256).Hash
    $guardLog = Join-Path $root 'guard-builder.log'
    Invoke-OwnedProcess $unity @('-batchmode','-nographics','-quit','-projectPath',('"'+$copy+'"'),
        '-executeMethod','GreedLast.Editor.GreedLastPlayerPersistenceBuilder.Build',
        '-greed-probe-id','00000000000000000000000000000000','-logFile',('"'+$guardLog+'"')) 180000 'guard-builder' 1
    if (!(Select-String -LiteralPath $guardLog -SimpleMatch 'Refuse to change settings or build outside an isolated probe export.') -or
        (Get-FileHash -LiteralPath (Join-Path $root 'build.json') -Algorithm SHA256).Hash -cne $buildInfoHash) {
        throw 'The isolated builder must reject a mismatched identity before replacing its build.'
    }
    $report.SafetyControls += @{Name='builder-root'; Passed=$true; ExpectedExitCode=1}
    foreach ($guard in @('phase-path','output-root')) {
        $guardLog = Join-Path $root ('guard-' + $guard + '.log')
        $guardPhase = if ($guard -eq 'phase-path') { '../probe-escape-' + $id } else { 'clear' }
        $guardRoot = if ($guard -eq 'output-root') { Join-Path $root 'RejectedOutput' } else { $root }
        Invoke-OwnedProcess $exe @('-batchmode','-nographics','-logFile',('"'+$guardLog+'"'),
            '-greed-probe-id',$id,'-greed-probe-phase',$guardPhase,'-greed-probe-root',('"'+$guardRoot+'"')) 30000 ('guard-'+$guard) 1
        $message = if ($guard -eq 'phase-path') { 'The output phase must be a fixed safe filename.' }
            else { 'The probe must run inside its own build and isolated product, never the personal product.' }
        if (!(Select-String -LiteralPath $guardLog -SimpleMatch $message) -or
            (Test-Path -LiteralPath (Join-Path $root 'clear.json')) -or
            (Test-Path -LiteralPath (Join-Path $root 'RejectedOutput')) -or
            (Test-Path -LiteralPath (Join-Path $expectedParent ('probe-escape-'+$id+'.json')))) {
            throw ('The player must reject unsafe output arguments without creating output: '+$guard)
        }
        $report.SafetyControls += @{Name=$guard; Passed=$true; ExpectedExitCode=1}
    }

    # Deliberately mixed hashes reach the fixture exclusion gate; this artifact is never executed.
    $negativeProject = Join-Path $root 'FixtureLeakControl'
    $negativeBuild = Join-Path $negativeProject 'Builds\GreedLastPrototype'
    [void][IO.Directory]::CreateDirectory((Join-Path $negativeBuild 'GreedLastPrototype_Data\Managed'))
    [void][IO.Directory]::CreateDirectory((Join-Path $negativeProject 'ProjectSettings'))
    [IO.File]::Copy((Join-Path $project 'ProjectSettings\ProjectVersion.txt'), (Join-Path $negativeProject 'ProjectSettings\ProjectVersion.txt'))
    if ((Get-FileHash -LiteralPath (Join-Path $release 'VerifiedBuildInfo.json')).Hash -cne $releaseInfoSHA256) {
        throw 'The verified baseline metadata changed during the probe build.'
    }
    foreach ($name in @('GreedLastPrototype.exe','NotoSansKR-OFL.txt','NotoSansSymbols2-OFL.txt','NotoSansKR-NOTICE.txt')) {
        [IO.File]::Copy((Join-Path $release $name), (Join-Path $negativeBuild $name))
    }
    [IO.File]::Copy($probeDll, (Join-Path $negativeBuild 'GreedLastPrototype_Data\Managed\Assembly-CSharp.dll'))
    $negativeInfo = Get-Content -LiteralPath (Join-Path $release 'VerifiedBuildInfo.json') -Raw | ConvertFrom-Json
    $negativeInfo.runtimeAssemblySha256 = $info.runtimeSha256
    [IO.File]::WriteAllText((Join-Path $negativeBuild 'VerifiedBuildInfo.json'), ($negativeInfo | ConvertTo-Json -Depth 6))
    $rejected = $false
    try { $null = & (Join-Path $project 'tools\verify-prototype-build.ps1') -ProjectPath $negativeProject -UnityEditorPath $unity }
    catch {
        if ($_.Exception.Message -cne 'The isolated player-persistence fixture must never ship in the user release.') { throw }
        $rejected = $true
    }
    if (!$rejected) { throw 'A mixed artifact containing the persistence fixture must be rejected.' }
    $report.SafetyControls += @{Name='release-fixture-exclusion'; Passed=$true; Scope='Fabricated mixed artifact, static verification only; never executed.'}
    if ($report.SafetyControls.Count -ne 4) { throw 'Required probe safety controls are incomplete.' }

    $clipModes = @()
    if ($CaptureStraightRunClip) {
        $clipModes += @{Name='straight-run'; ReportField='StraightRunClip'; FrameField='straightRunFrames'; Frames=144; Seconds=12}
    }
    if ($CaptureCorridorCourseClip) {
        $clipModes += @{Name='corridor-course'; ReportField='CorridorCourseClip'; FrameField='corridorCourseFrames'; Frames=204; Seconds=17}
    }
    foreach ($clipMode in $clipModes) {
        $clipPhase = $clipMode.Name
        $report.FailedPhase = $clipPhase
        $clipLog = Join-Path $root ($clipPhase + '.log')
        Invoke-OwnedProcess $exe @('-batchmode','-screen-fullscreen','0','-screen-width',$frameWidth,'-screen-height',$frameHeight,
            '-logFile',('"'+$clipLog+'"'),'-greed-probe-id',$id,'-greed-probe-phase',$clipPhase,
            '-greed-probe-root',('"'+$root+'"')) 180000 $clipPhase
        $report.PlayerLogChecks += Assert-CleanPlayerLog $clipLog
        $clipReport = Join-Path $root ($clipPhase + '.json')
        $clip = Get-Content -LiteralPath $clipReport -Raw | ConvertFrom-Json
        if (!$clip.succeeded -or $clip.phase -cne $clipPhase -or $clip.product -cne $info.product -or
            !$clip.audioOutputMuted -or @($clip.($clipMode.FrameField)).Count -ne $clipMode.Frames -or
            $clip.onboardingComplete -or
            $clip.candidate -or $clip.clears -ne 0 -or $clip.failures -ne 0 -or $clip.abandons -ne 0 -or
            $clip.infiniteRuns -ne 0 -or $clip.growthPoints -ne 0 -or @($clip.uses | Where-Object { $_ -ne 0 }).Count) {
            throw ('The isolated clip must stay muted and produce no gameplay progression: ' + $clipPhase)
        }
        if ($clipPhase -eq 'corridor-course') {
            if (($clip.corridorCourseResponses -join ',') -cne 'Center,Left,Right' -or $clip.corridorCourseResumedTurns -ne 2) {
                throw 'The film must use the three real judgements and resume both turns.'
            }
        }
        $clipFile = Join-Path $root ($clipPhase + '.avi')
        $report[$clipMode.ReportField] = @{Path=$clipFile; SHA256=(Get-FileHash -LiteralPath $clipFile -Algorithm SHA256).Hash;
            FrameRate=12; Frames=$clipMode.Frames; Seconds=$clipMode.Seconds; SamplesSHA256=(Get-FileHash -LiteralPath $clipReport -Algorithm SHA256).Hash}
    }

    if ($CaptureFrames) {
        Write-Verbose 'Capturing practice and normal trap offscreen renders in the isolated player.'
        $report.FailedPhase = 'render'
        $renderLog = Join-Path $root 'render.log'
        Invoke-OwnedProcess $exe @('-batchmode','-screen-fullscreen','0','-screen-width',$frameWidth,'-screen-height',$frameHeight,
            '-logFile',('"'+$renderLog+'"'),'-greed-probe-id',$id,'-greed-probe-phase','render',
            '-greed-probe-root',('"'+$root+'"')) 180000 'render'
        $report.PlayerLogChecks += Assert-CleanPlayerLog $renderLog
        $renderPath = Join-Path $root 'render.json'
        $render = Get-Content -LiteralPath $renderPath -Raw | ConvertFrom-Json
        $expectedFrames = @('boot','connect','lobby-loading','lobby','lobby-after-aborted-practice','opening','trap','paused','resume-countdown','resumed-trap','practice-good-feedback',
            'practice-between-traps','practice-center','practice-exact-feedback','practice-right','practice-result',
            'normal-start-gift','normal-trap-far','normal-trap-approach-1','normal-trap-approach-2','normal-trap-approach-3',
            'normal-trap-approach-4','normal-trap-approach-5','normal-trap-near','normal-trap-contact',
            'normal-overhead-trap-far','normal-overhead-trap-near','normal-overhead-trap-contact',
            'normal-twist-trap-far','normal-twist-trap-near','normal-twist-trap-contact')
        if (!$render.succeeded -or $render.phase -cne 'render' -or $render.product -cne $info.product -or
            ($render.frames.name -join ',') -cne ($expectedFrames -join ',') -or
            $render.candidate -or $render.clears -ne 0 -or $render.infiniteRuns -ne 0 -or $render.growthPoints -ne 0) {
            throw 'Practice and normal trap renders must pass without creating normal/infinite progression.'
        }
        if (!$render.audioOutputMuted) { throw 'The offscreen persistence player must keep its audio output muted.' }
        $practiceSamples = @($render.practiceRunFrames)
        $practicePatterns = @($practiceSamples | Where-Object pattern | Group-Object pattern)
        $practiceOrder = @($practiceSamples | Where-Object pattern | Select-Object -ExpandProperty pattern -Unique)
        $expectedPractice = @('left_floor_perfect*','center_gate_clutch*','right_blade_offbeat*')
        if ($practiceSamples.Count -lt 60 -or $practiceSamples[-1].successes -ne 3 -or
            $practiceSamples[-1].misses -ne 0 -or $practiceOrder.Count -ne $expectedPractice.Count) {
            throw 'The practice film must cover all three real obstacles through the exact result.'
        }
        for ($i = 0; $i -lt $expectedPractice.Count; $i++) {
            if ($practiceOrder[$i] -cnotlike $expectedPractice[$i]) {
                throw ('Unexpected practice obstacle order: ' + ($practiceOrder -join ', '))
            }
        }
        foreach ($trap in $practicePatterns) {
            $world = @($trap.Group | Where-Object { $_.worldTrapVisible -and !$_.timingBoardVisible })
            if ($world.Count -lt 3 -or $world[-1].worldTrapViewport.z -ge $world[0].worldTrapViewport.z) {
                throw ('The practice film must show the world hazard approaching without a timing board: ' + $trap.Name)
            }
            if (!($world | Where-Object { $_.coreDeltaSeconds -lt -0.23 -and $_.trapTelegraphVisible }) -or
                @($world | Where-Object { $_.coreDeltaSeconds -ge -0.07 -and $_.trapTelegraphVisible }).Count) {
                throw ('A trap must signal from the environment before contact: ' + $trap.Name)
            }
        }
        $blade = $practicePatterns | Where-Object Name -CLike 'right_blade_offbeat*'
        $bladeSamples = @($blade.Group | Where-Object worldTrapVisible)
        if (($bladeSamples[0].worldTrapViewport.x - $bladeSamples[-1].worldTrapViewport.x) -lt 0.09) {
            throw 'The right wall blade must sweep inward towards the runner across multiple live frames.'
        }
        $running = @($practiceSamples | Where-Object { $_.runnerInScene -and $_.distance -gt 0.05 })
        if ($running.Count -lt 40 -or !($running | Where-Object { $_.successes -eq 1 -and $_.runnerPosition.y -gt 0.45 -and [Math]::Abs($_.runnerPosition.x) -lt 0.03 }) -or
            !($running | Where-Object { $_.successes -eq 2 -and $_.runnerHipHeight -lt 0.56 -and [Math]::Abs($_.runnerPosition.x) -lt 0.03 }) -or
            !($running | Where-Object { $_.successes -eq 3 -and $_.runnerPosition.x -lt -0.13 -and !$_.practiceResultVisible }) -or
            !$practiceSamples[-1].practiceResultVisible) {
            throw 'The 3D runner must visibly jump, slide and sidestep in the same practice film.'
        }
        $grounded = @($running | Where-Object { $_.successes -eq 0 })
        foreach ($foot in @('runnerLeftFoot','runnerRightFoot')) {
            $planted = $false
            for ($i = 1; $i -lt $grounded.Count; $i++) {
                $previousFoot = $grounded[$i - 1].$foot
                $nextFoot = $grounded[$i].$foot
                if ($previousFoot.y -lt 0.11 -and $nextFoot.y -lt 0.11 -and
                    [Math]::Abs($nextFoot.z - $previousFoot.z) -lt 0.035 -and
                    $grounded[$i].distance - $grounded[$i - 1].distance -gt 0.16) { $planted = $true; break }
            }
            if (!$planted) { throw ('An individual stance foot must hold its ground while the runner advances: ' + $foot) }
        }
        $practiceClip = Join-Path $root 'practice-run.avi'
        $report.PracticeRunClip = @{Path=$practiceClip; SHA256=(Get-FileHash -LiteralPath $practiceClip -Algorithm SHA256).Hash;
            Frames=$practiceSamples.Count; FrameRate=12; Seconds=$practiceSamples[-1].seconds; Patterns=$practiceOrder}
        $practiceResult = $render.frames | Where-Object name -CEQ 'practice-result'
        if ($practiceResult.primaryResultLabel -cne '3축 정확 재도전 (Enter)') {
            throw 'The PC practice result must identify Enter as the shortcut for exact-window review.'
        }
        if (!$render.practiceResultEnterActionsVerified) {
            throw 'The PC practice Enter command must retry after Good and enter the normal course after three exact responses.'
        }
        $report.PracticeResultEnterActionsVerified = $true
        if (!$render.sustainedRunMotionObserved -or @($render.liveMotionSamples).Count -ne 8) {
            throw 'Render evidence must include sustained live floor/pillar motion after the first accumulated beat.'
        }
        $report.LiveMotionSamples = $render.liveMotionSamples
        $goodFeedback = $render.frames | Where-Object name -CEQ 'practice-good-feedback'
        $exactFeedback = $render.frames | Where-Object name -CEQ 'practice-exact-feedback'
        if ($goodFeedback.judgementFeedback -cnotmatch '^Good · .*점' -or
            $exactFeedback.judgementFeedback -cnotmatch '^정확 · .*점' -or
            $goodFeedback.actionCue -or $exactFeedback.actionCue -or
            $goodFeedback.pcTimingCue -or $exactFeedback.pcTimingCue -or
            $goodFeedback.timingGuide -or $exactFeedback.timingGuide -or
            $goodFeedback.feedbackFlashAlpha -notin 1..60 -or $exactFeedback.feedbackFlashAlpha -notin 1..96 -or
            $goodFeedback.misses -ne 0 -or $exactFeedback.misses -ne 0) {
            throw 'The player must render distinct Good and exact feedback without a competing action prompt.'
        }
        $waitingFrame = $render.frames | Where-Object name -CEQ 'practice-between-traps'
        $nextTrapFrame = $render.frames | Where-Object name -CEQ 'practice-center'
        if ($waitingFrame.pattern -or $waitingFrame.actionCue -or $waitingFrame.pcTimingCue -or $waitingFrame.timingGuide -cne '다음 함정 대기' -or
            $waitingFrame.timingBoardVisible -or $nextTrapFrame.channel -cne 'Center') {
            throw 'Between practice traps show the waiting hint without a timing board.'
        }
        $projectedBeat = ' · (지금|\d+박 전|다음 박|지금 박|지난 박|늦은 박|조금 늦음|보정 입력 대기|놓침|늦음 · Good 가능)$'
        foreach ($practice in @(@{Name='trap'; Pattern='left_floor_perfect*'; Action='↑/↓ · 점프'; Timing='정박'},
            @{Name='practice-center'; Pattern='center_gate_clutch*'; Action='↑/↓ · 숙이기'; Timing='클러치'},
            @{Name='practice-right'; Pattern='right_blade_offbeat*'; Action='← · 비틀기'; Timing='엇박'})) {
            $view = $render.frames | Where-Object name -CEQ $practice.Name
            if ($view.pattern -cnotlike $practice.Pattern -or !$view.worldTrapVisible -or $view.timingBoardVisible -or
                $view.actionCue -cne $practice.Action -or $view.actionCueLines -ne 1 -or $view.timingGuide -or
                $view.pcTimingCueLines -ne 1 -or $view.pcTimingCue -cnotmatch ('^' + $practice.Timing + $projectedBeat) -or
                [Math]::Abs($view.worldTrapDistance - $view.distance + $view.coreDeltaSeconds * 4.2) -gt 0.03 -or
                $view.worldTrapViewport.z -le 0) {
                throw ('Practice must show the matching action and a separate beat for the real obstacle: ' + $practice.Name)
            }
        }
        if (!$render.pausedSceneryObserved) { throw 'Pause, hold, resume countdown and resumed scenery evidence is required.' }
        $report.PauseMotionSamples = @($render.beforePauseMotion, $render.pausedMotion, $render.heldPauseMotion,
            $render.countdownMotion, $render.resumedMotion)
        $approach = @($render.frames | Where-Object name -CLike 'normal-trap-*')
        if (!$approach[0].sandTrapVisible -or $approach[0].sandTrapDistance -le $approach[0].distance) {
            throw 'The ordinary course must start with a visible sand trap ahead on the 3D floor.'
        }
        for ($i = 1; $i -lt $approach.Count; $i++) {
            $previous = $approach[$i - 1]
            $current = $approach[$i]
            if ($current.pattern -cne $previous.pattern -or $current.coreDeltaSeconds -le $previous.coreDeltaSeconds -or
                $current.markerY -ge $previous.markerY -or $current.distance -le $previous.distance) {
                throw ('The live approach must advance towards the judgement line in each image: ' + $current.name)
            }
            if (!$current.sandTrapVisible -or [Math]::Abs($current.sandTrapDistance - $approach[0].sandTrapDistance) -gt 0.001 -or
                $current.sandTrapViewportY -ge $previous.sandTrapViewportY) {
                throw ('The floor trap must remain anchored as the camera approaches: ' + $current.name)
            }
        }
        if ([Math]::Abs($approach[-1].sandTrapDistance - $approach[-1].distance) -gt 0.30) {
            throw 'The runner must reach the world-space floor trap at the existing judgement point.'
        }
        foreach ($kind in @(@{Name='normal-overhead-trap'; Channel='Center'; Pattern='right_pillar_clutch*'},
            @{Name='normal-twist-trap'; Channel='Left'; Pattern='left_blade_offbeat*'})) {
            $views = @($render.frames | Where-Object name -CLike ($kind.Name + '-*'))
            if ($views.Count -ne 3 -or $views[0].pattern -cnotlike $kind.Pattern -or $views[0].channel -cne $kind.Channel) {
                throw ('Missing the expected ordinary-course obstacle: ' + $kind.Name)
            }
            foreach ($view in $views) {
                if (!$view.worldTrapVisible -or $view.timingBoardVisible -or [Math]::Abs($view.worldTrapDistance - $views[0].worldTrapDistance) -gt 0.001 -or
                    $view.worldTrapViewport.x -le 0 -or $view.worldTrapViewport.x -ge 1 -or
                    $view.worldTrapViewport.y -le 0 -or $view.worldTrapViewport.y -ge 1 -or $view.worldTrapViewport.z -le 0) {
                    throw ('The world obstacle must stay anchored and visible while approaching: ' + $view.name)
                }
            }
            if ($views[0].worldTrapDistance -le $views[0].distance -or
                [Math]::Abs($views[-1].worldTrapDistance - $views[-1].distance) -gt 0.30 -or
                $views[-1].worldTrapViewport.z -ge $views[0].worldTrapViewport.z) {
                throw ('The runner must reach the world obstacle at the existing judgement: ' + $kind.Name)
            }
        }
        $nextSideTrap = $render.frames | Where-Object name -CEQ 'normal-twist-trap-far'
        if ($nextSideTrap.previousPillarVisible) {
            throw 'The passed overhead pillar must leave the approach to the left wall blade unobstructed.'
        }
        $report.RenderedFrames = @($render.frames | ForEach-Object {
            if ($_.width -ne $frameWidth -or $_.height -ne $frameHeight) {
                throw ('Unexpected dimensions for practice or normal trap frame: ' + $_.name)
            }
            $imagePath = Join-Path $root ('frame-'+$_.name+'.png')
            @{Name=$_.name; CapturedUtc=$_.utc; Width=$_.width; Height=$_.height; SampledColors=$_.sampledColors;
                Pattern=$_.pattern; Channel=$_.channel; CoreDeltaSeconds=$_.coreDeltaSeconds;
                MarkerX=$_.markerX; MarkerY=$_.markerY; JudgementY=$_.judgementY;
                SandTrapVisible=$_.sandTrapVisible; SandTrapDistance=$_.sandTrapDistance; SandTrapViewportY=$_.sandTrapViewportY;
                WorldTrapVisible=$_.worldTrapVisible; WorldTrapDistance=$_.worldTrapDistance; WorldTrapViewport=$_.worldTrapViewport;
                PreviousPillarVisible=$_.previousPillarVisible;
                ActionCue=$_.actionCue; ActionCueLines=$_.actionCueLines; PcTimingCue=$_.pcTimingCue;
                PcTimingCueLines=$_.pcTimingCueLines; PcCueGapPixels=$_.pcCueGapPixels; TimingGuide=$_.timingGuide;
                JudgementFeedback=$_.judgementFeedback; JudgementAlpha=$_.judgementAlpha;
                FeedbackFlashAlpha=$_.feedbackFlashAlpha; PrimaryResultLabel=$_.primaryResultLabel;
                PrimaryResultFontSize=$_.primaryResultFontSize; PrimaryResultFontCap=$_.primaryResultFontCap;
                SHA256=(Get-FileHash -LiteralPath $imagePath -Algorithm SHA256).Hash}
        })
        $report.RenderReportSHA256 = (Get-FileHash -LiteralPath $renderPath -Algorithm SHA256).Hash
        foreach ($duplicates in @($report.RenderedFrames | Group-Object SHA256 | Where-Object Count -gt 1)) {
            if (@($duplicates.Group | Where-Object { $_.Name -cnotin @('boot','connect','lobby-loading') }).Count) {
                throw 'Different gameplay states must not silently reuse the same captured image.'
            }
        }
    }

    $phases = if ($GiftHistory) { @('gift-history-seed','gift-history-first','gift-history-last','gift-history-verify','gift-history-verify-again') }
        elseif ($SameSetupRetry) { @('clear','save','same-setup-retry','same-setup-verify','same-setup-verify-again',
            'same-setup-other-slot','same-setup-other-slot-verify','pc-record-board','retry-recovery-first','retry-recovery-result',
            'retry-recovery-commit','retry-recovery-resume','retry-recovery-lobby') }
        elseif ($NormalFailureFrames) { @('normal-before-core-fail','normal-after-core-fail','normal-core-failure-verify') }
        elseif ($AudioBoundaries) { @('audio-boundaries') }
        elseif ($PracticeQuit) { @('practice-live','practice-review','practice-complete','practice-verify','practice-verify-again','practice-lobby-quit') }
        elseif ($UnreadableSave) { @('unreadable-seed','unreadable-blocked','unreadable-verify') }
        elseif ($InteractiveLoadout) { @('window-loadout','window-loadout-verify','window-loadout-verify-again') }
        elseif ($InteractiveMenus) { @('window-menu','window-menu-verify','window-menu-verify-again') }
        elseif ($InteractiveBoards) { @('clear','window-boards','window-boards-verify','window-boards-verify-again') }
        elseif ($InteractiveChoiceKeys) { @('window-clear','window-verify','window-verify-again') }
        elseif ($InteractiveWindow) { @('window-play','window-clear','window-verify','window-verify-again') }
        else { @('clear','save','first-use','last-use','verify','verify-again',
            'live-normal','normal-fail','verify-failure','verify-failure-again') }
    foreach ($phase in $phases) {
        $report.FailedPhase = $phase
        Write-Verbose ('Starting a fresh owned player process: ' + $phase)
        $log = Join-Path $root ($phase + '.log')
        $interactive = $phase -in @('window-play','window-clear','window-loadout','window-menu','window-boards')
        $captureClear = $CaptureFrames -and $phase -eq 'clear'
        $captureSave = $CaptureFrames -and $phase -eq 'save'
        $captureFirstUse = $CaptureFrames -and $phase -eq 'first-use'
        $capturePreparation = $CaptureFrames -and $phase -in @('first-use','last-use')
        $captureRetry = $phase -in @('same-setup-retry','same-setup-other-slot')
        $captureNormalFailure = $phase -in @('normal-before-core-fail','normal-after-core-fail')
        $captureRecordBoard = $phase -eq 'pc-record-board'
        $filmNormal = $CaptureNormalRunClip -and $phase -eq 'clear'
        $checkTwoMinutes = $CheckTwoMinuteInfinite -and $phase -eq 'first-use'
        $observeChoiceKeys = $InteractiveChoiceKeys -and $phase -eq 'window-clear'
        $checkLiveForks = ($phase -eq 'clear' -or $phase -eq 'same-setup-other-slot')
        $modeArguments = if ($interactive) { @('-screen-fullscreen','0','-screen-width','1280','-screen-height','720') }
            elseif ($checkLiveForks -or $checkTwoMinutes -or $captureSave -or $capturePreparation -or $captureRetry -or $captureNormalFailure -or $captureRecordBoard) { @('-batchmode','-screen-fullscreen','0','-screen-width',$frameWidth,'-screen-height',$frameHeight) }
            else { @('-batchmode','-nographics') }
        $playerArguments = $modeArguments + @('-logFile',('"'+$log+'"'),
            '-greed-probe-id',$id,'-greed-probe-phase',$phase,'-greed-probe-root',('"'+$root+'"'))
        if ($BackgroundResults) { $playerArguments += '-greed-probe-background-results' }
        if ($ScopedGoals) { $playerArguments += '-greed-probe-scoped-goals' }
        if ($GiftHistory) { $playerArguments += '-greed-probe-gift-history' }
        if ($captureClear) { $playerArguments += '-greed-probe-capture-clear' }
        if ($captureSave) { $playerArguments += '-greed-probe-capture-save' }
        if ($filmNormal) { $playerArguments += '-greed-probe-film-normal' }
        if ($checkTwoMinutes) { $playerArguments += '-greed-probe-two-minute-infinite' }
        if ($captureFirstUse) { $playerArguments += '-greed-probe-capture-first-use' }
        if ($capturePreparation) { $playerArguments += '-greed-probe-capture-preparation' }
        if ($captureFirstUse -and $MotionComfortOff) { $playerArguments += '-greed-probe-motion-comfort-off' }
        if ($observeChoiceKeys) { $playerArguments += '-greed-probe-native-choice-keys' }
        if ($phase -eq 'window-menu') { $playerArguments += @('-greed-probe-menu-wait-minutes', [string]$MenuWaitMinutes) }
        # Native menu setup remains bounded at 600s. The operator then receives
        # a full, separate wait budget after the comparison observers are ready.
        $timeout = if ($phase -eq 'window-menu') { (600 + 60 * $MenuWaitMinutes + 30) * 1000 }
            elseif ($phase -eq 'window-loadout') { 630000 } elseif ($observeChoiceKeys) { 570000 }
            elseif ($interactive) { 360000 } elseif ($phase -eq 'same-setup-other-slot') { 270000 }
            elseif ($checkTwoMinutes) { 240000 } else { 180000 }
        Invoke-OwnedProcess $exe $playerArguments $timeout $phase 0 $interactive
        $report.PlayerLogChecks += Assert-CleanPlayerLog $log
        $path = Join-Path $root ($phase + '.json')
        $result = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
        if (!$result.succeeded -or $result.phase -cne $phase -or $result.product -cne $info.product) {
            throw ('Phase result identity or assertions failed: ' + $phase)
        }
        if (!$result.audioOutputMuted) { throw ('The persistence player must keep its audio output muted: ' + $phase) }
        if ($checkLiveForks) {
            $forks = @($result.liveForkBoundaries)
            $cycles = if ($phase -eq 'same-setup-other-slot') { 2 } else { 1 }
            $expectedForks = @(
                @{Chapter=1; Channel='Left'; Route='안정 루트'; Gift='생존 축'; NextPhase='RunPlaying'; NextChoice='None'; Input='Pointer'; Stacks='0,1,0'},
                @{Chapter=2; Channel='Center'; Route='변주 루트'; Gift='집중 축'; NextPhase='ChoiceSelecting'; NextChoice='Relic'; Input='Down'; Stacks='1,0,0'},
                @{Chapter=3; Channel='Right'; Route='압박 루트'; Gift='연쇄 축'; NextPhase='RunPlaying'; NextChoice='None'; Input='Right'; Stacks='0,0,1'}
            )
            if ($forks.Count -ne 3 * $cycles -or $result.exactUpJumps -lt 1 -or $result.exactDownJumps -lt 1 -or
                $result.exactUpSlides -lt 1 -or $result.exactDownSlides -lt 1 -or
                $result.exactHighTapJumps -lt 1 -or $result.exactLowTapJumps -lt 1 -or
                $result.exactHighTapSlides -lt 1 -or $result.exactLowTapSlides -lt 1 -or
                $result.exactLeftResponses -lt 1 -or $result.exactRightResponses -lt 1) {
                throw ('Missing live exits or centered and side responses for the expected inputs: ' + $phase)
            }
            for ($i = 0; $i -lt $forks.Count; $i++) {
                $fork = $forks[$i]
                $expectedFork = $expectedForks[$i % 3]
                if ($fork.chapter -ne $expectedFork.Chapter -or $fork.channel -cne $expectedFork.Channel -or
                    $fork.route -cne $expectedFork.Route -or $fork.gift -cne $expectedFork.Gift -or $fork.input -cne $expectedFork.Input -or
                    $fork.nextPhase -cne $expectedFork.NextPhase -or $fork.nextChoice -cne $expectedFork.NextChoice -or
                    (@($fork.focusGained, $fork.survivalGained, $fork.chainGained) -join ',') -cne $expectedFork.Stacks -or
                    $fork.freshCountdown -or !$fork.earlySteeringOpen -or !$fork.lateSteeringLocked -or !$fork.lateSteeringRejected -or
                    $fork.steeringDistance -ge $fork.steeringEndDistance -or $fork.committedDistance -lt $fork.steeringEndDistance -or
                    $fork.previewSeconds -lt 5.6 -or $fork.distanceGained -lt 23.9 -or $fork.maxCameraDistanceError -gt 0.025 -or
                    $fork.inputLateralShift -ge 0.15 -or $fork.maxLateralChangePerMeter -ge 2.5 -or
                    $fork.maxFovChange -ge 1 -or $fork.cameraSeamStep -ge 1.5 -or
                    $fork.forkSignMinimumGapPixels -lt 2 -or $fork.forkSignMinimumMarginPixels -lt 2 -or
                    $fork.forkSignHeadClearancePixels -lt 2 -or $fork.forkSignGaugeClearancePixels -lt 2 -or
                    [Math]::Abs($fork.arrivalDistance - $fork.exitDistance) -gt 0.1 -or
                    ($fork.channel -ceq 'Left' -and $fork.lateralOffset -ge -7.5) -or
                    ($fork.channel -ceq 'Center' -and [Math]::Abs($fork.lateralOffset) -ge 0.5) -or
                    ($fork.channel -ceq 'Right' -and $fork.lateralOffset -le 7.5)) {
                    throw ('Incomplete steering, movement or automatic gift on live fork ' + $i + ' in ' + $phase)
                }
            }
            $storedSlot = $phase -eq 'same-setup-other-slot'
            $normalRecord = if ($storedSlot) { $result.savedSlot } else { $result.record }
            $expectedHistory = @($normalRecord.startGift)
            foreach ($fork in $expectedForks) {
                $expectedHistory += @($fork.Route, $fork.Gift)
                if ($fork.Chapter -eq 2 -and !$storedSlot) { $expectedHistory += $normalRecord.relic }
            }
            $recordedHistory = ($normalRecord.choiceSummary -split '\r?\n', 2)[0]
            if ($storedSlot -ne [string]::IsNullOrWhiteSpace($normalRecord.relic) -or
                $normalRecord.primaryGift -cne $expectedForks[-1].Gift -or
                $recordedHistory -cne ($expectedHistory -join ' / ')) {
                throw ('Each route and automatic gift must remain in the appropriate record history: ' + $phase)
            }
            if (!$report.Contains('LiveForkChecks')) { $report.LiveForkChecks = [ordered]@{} }
            $report.LiveForkChecks[$phase] = $result | Select-Object liveForkBoundaries,
                exactUpJumps,exactDownJumps,exactUpSlides,exactDownSlides,
                exactHighTapJumps,exactLowTapJumps,exactHighTapSlides,exactLowTapSlides,exactLeftResponses,exactRightResponses
        }
        if ($checkTwoMinutes) {
            if ($result.infiniteSurvivalSeconds -lt 120 -or !$result.quitCallbackObserved) {
                throw 'The first-use process must complete two live minutes and quit through the normal pause menu.'
            }
            $report.InfiniteSurvivalSeconds = $result.infiniteSurvivalSeconds
        }
        if ($phase -eq 'audio-boundaries') {
            if (!$result.audioBoundariesVerified -or $result.resumedBeatSeconds -le $result.pausedBeatSeconds -or
                $result.effectsMixPeak -le 0.005 -or $result.backingMixPeak -le 0.005 -or
                $result.earlierAccentPeak -le 0.005 -or $result.nextAccentPeak -le 0.005 -or $result.betweenAccentsPeak -ge 0.001 -or
                @($result.timingAccentClips | Select-Object -Unique).Count -ne 3 -or
                @($result.importedAudioClips.name | Select-Object -Unique).Count -ne 10 -or
                $result.clears -ne 0 -or $result.failures -ne 0 -or $result.abandons -ne 0 -or $result.infiniteRuns -ne 0 -or $result.candidate) {
                throw 'Muted audio controls must be verified without settling any gameplay record.'
            }
            $report.AudioBoundaries = $result | Select-Object effectsMixPeak,backingMixPeak,earlierAccentPeak,betweenAccentsPeak,nextAccentPeak,pausedBeatSeconds,resumedBeatSeconds,timingAccentClips,importedAudioClips
        }
        if ($filmNormal) {
            $samples = @($result.normalRunFrames)
            $clipFile = Join-Path $root 'normal-run.avi'
            if ($samples.Count -lt 240 -or !$result.terminalBeforeQuit -or !$result.record.valid -or
                $result.record.successes -ne 27 -or $result.record.misses -ne 0 -or
                $result.normalActiveSeconds -lt 55 -or $result.normalActiveSeconds -gt 87 -or
                $samples[0].choice -cne 'StartGift' -or $samples[-1].runPhase -cne 'ClearResolving' -or
                $samples[-1].successes -ne 27) { throw 'The complete film must begin at the opening gift and end on the real one-minute clear.' }
            $choices = @($samples | Where-Object choice -CNE 'None' | Select-Object -ExpandProperty choice -Unique)
            $chapters = @($samples | Where-Object runPhase -CEQ 'RunPlaying' | Select-Object -ExpandProperty chapter -Unique)
            if (($choices -join ',') -cne 'StartGift,Node,Relic' -or ($chapters -join ',') -cne '1,2,3,4' -or
                !($samples.runPhase -ccontains 'EscapeRunning')) { throw 'Missing opening gift, live forks, relic, chapter or escape footage.' }
            $forkFrames = @($samples | Where-Object forkApproach | Group-Object chapter)
            if (($forkFrames.Name -join ',') -cne '1,2,3') { throw 'The normal film must record all three live forks.' }
            $diagonalStrideSamples = 0
            $maxDiagonalStrideError = 0.0
            $maxForkTurnPerMeter = 0.0
            foreach ($fork in $forkFrames) {
                $approach = @($fork.Group)
                if ($approach.Count -lt 24 -or !($approach | Where-Object forkSignsVisible) -or
                    $approach[-1].distance - $approach[0].distance -lt 22 -or $approach[-1].forkSteeringOpen -or
                    $approach[-1].forkProgress -lt 0.85 -or @($approach | Where-Object {
                        [Math]::Abs($_.cameraDistance - $_.distance) -gt 0.025 -or
                        $_.forkSteeringOpen -ne ($_.distance -lt $_.forkSteeringEndDistance)
                    }).Count -ne 0) {
                    throw ('The normal film must show moving scenery from the exit signs into the chosen passage: chapter ' + $fork.Name)
                }
                $turnRange = $approach | Measure-Object -Property heading -Minimum -Maximum
                if ($turnRange.Maximum - $turnRange.Minimum -lt 15) {
                    throw ('The runner must visibly turn during steering in chapter ' + $fork.Name)
                }
                for ($i = 1; $i -lt $approach.Count; $i++) {
                    $before = $approach[$i - 1]
                    $after = $approach[$i]
                    $forward = $after.cameraDistance - $before.cameraDistance
                    if ($forward -gt 0.02) {
                        $turn = [Math]::Abs([Math]::IEEERemainder($after.heading - $before.heading, 360.0))
                        $maxForkTurnPerMeter = [Math]::Max($maxForkTurnPerMeter, $turn / $forward)
                        if ($turn -gt (30.0 * $forward + 0.02)) {
                            throw "Fork body turn jumps $turn degrees in $forward m at $($after.distance) m."
                        }
                    }
                    if ($forward -lt 0.20 -or $forward -gt 0.50 -or
                        [Math]::Abs($after.forkLateralOffset - $before.forkLateralOffset) -le 0.12) { continue }
                    $dx = $after.runnerPosition.x - $before.runnerPosition.x
                    $dz = $after.runnerPosition.z - $before.runnerPosition.z
                    $stride = $after.runnerStrideDistance - $before.runnerStrideDistance
                    $errorMetres = [Math]::Abs($stride - [Math]::Sqrt($dx * $dx + $dz * $dz))
                    $maxDiagonalStrideError = [Math]::Max($maxDiagonalStrideError, $errorMetres)
                    $diagonalStrideSamples++
                }
            }
            if ($diagonalStrideSamples -lt 10 -or $maxDiagonalStrideError -gt 0.02) {
                throw "The runner's stride must match diagonal ground travel ($diagonalStrideSamples samples, $maxDiagonalStrideError m maximum error)."
            }
            $pickup = @($samples | Where-Object runPhase -CEQ 'CoreRetrieve')
            if ($pickup.Count -lt 3 -or !($pickup | Where-Object corePickupVisible) -or
                @($pickup | Where-Object { $_.pattern -or [Math]::Abs($_.distance - $pickup[0].distance) -gt 0.001 }).Count -or
                @($samples | Where-Object { $_.runPhase -ceq 'EscapeRunning' -and $_.corePickupVisible }).Count) {
                throw 'The resonance core must be visible in a stationary pickup before the live escape.'
            }
            foreach ($trap in @($samples | Where-Object pattern | Group-Object pattern)) {
                $world = @($trap.Group | Where-Object { $_.worldTrapVisible -and !$_.timingBoardVisible })
                if ($world.Count -lt 2 -or $world[0].worldTrapDistance -le $world[0].distance) {
                    throw ('The normal film must show each original pattern ahead as world geometry: ' + $trap.Name)
                }
            }
            $report.NormalRunClip = @{Path=$clipFile; SHA256=(Get-FileHash -LiteralPath $clipFile -Algorithm SHA256).Hash;
                Frames=$samples.Count; FrameRate=12; Seconds=$samples[-1].seconds; ActiveSeconds=$result.normalActiveSeconds;
                Choices=$choices; Chapters=$chapters; LiveForkFrames=@($forkFrames | ForEach-Object Count);
                DiagonalStrideSamples=$diagonalStrideSamples; MaxDiagonalStrideError=$maxDiagonalStrideError;
                MaxForkTurnDegreesPerMeter=$maxForkTurnPerMeter;
                SamplesSHA256=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash}
        }
        if ($phase -in @('save','first-use','live-normal') -and !$result.quitCallbackObserved) {
            throw ('The real quit button did not complete normal application exit: ' + $phase)
        }
        if ($phase -eq 'window-menu' -and ($result.nativeMenuWaitSeconds -ne 60 * $MenuWaitMinutes -or
            [string]::IsNullOrWhiteSpace($result.nativeMenuReadyUtc))) {
            throw 'The native menu must report its configured wait and actual ready timestamp.'
        }
        if ($result.nativeGestureObserverControls -ne 4) {
            throw ('Native drag observer click/begin/travel/release controls are incomplete: ' + $phase)
        }
        if ($observeChoiceKeys) {
            $choiceKeys = @($result.nativeChoiceBoundaries)
            if (($choiceKeys.from -join ',') -cne 'Node,Gift' -or ($choiceKeys.to -join ',') -cne 'Gift,Relic' -or
                ($choiceKeys.heldKey -join ',') -cne 'LeftArrow,DownArrow' -or ($choiceKeys.freshKey -join ',') -cne 'LeftArrow,RightArrow' -or
                @($choiceKeys | Where-Object { $_.heldSeconds -lt 1 -or $_.pressFrame -ge $_.releaseFrame -or $_.releaseFrame -ge $_.freshFrame }).Count -or
                !$result.quitCallbackObserved -or !$result.terminalBeforeQuit) {
                throw 'Both native choice keys must keep the next card open through hold and release, then select it with a fresh arrow press.'
            }
            $report.NativeChoiceBoundaries = $choiceKeys
        }
        if ($CaptureFrames -and $phase -eq 'clear' -and !$result.practiceCompletedBeforeCourseEntry) {
            throw 'The post-render course must preserve and explicitly handle prior practice completion.'
        }
        if ($captureClear) {
            $expected = @('finish-route-choice','finish-relic-choice','finish-relic-to-run',
                'pickup-start','pickup-mid','pickup-return','pickup-absorb','finish-escape','finish-clear','finish-clear-review')
            if (($result.frames.name -join ',') -cne ($expected -join ',') -or !$result.terminalBeforeQuit) {
                throw 'The rendered ordinary course must show its real choices, escape and terminal result.'
            }
            $clearResult = $result.frames | Where-Object name -CEQ 'finish-clear'
            $gems = @($result.frames | Where-Object name -Like 'pickup-*')
            if ($gems.Count -ne 4 -or $gems[0].coreProgress -ge 0.3 -or $gems[1].coreProgress -ge 0.68 -or
                $gems[2].coreProgress -ge 0.84 -or $gems[3].coreProgress -ge 0.94 -or
                $gems[2].coreOffset -ge $gems[1].coreOffset -or $gems[2].coreHeight -ge $gems[1].coreHeight -or
                [math]::Abs($gems[3].coreOffset) -ge $gems[2].coreOffset -or $gems[3].coreHeight -ge $gems[2].coreHeight -or
                ($gems | Where-Object { $_.corePixels -le 0 })) {
                throw 'The visible core must approach the runner and shrink before the escape starts.'
            }
            if ($clearResult.primaryResultLabel -cne '저장 슬롯 선택 (Enter)') {
                throw 'The PC clear result must identify Enter as the shortcut for save slot selection.'
            }
            $choiceBoundaries = @($result.choiceBoundaries)
            if (($choiceBoundaries.from -join ',') -cne 'Node' -or ($choiceBoundaries.to -join ',') -cne 'Relic' -or
                @($choiceBoundaries | Where-Object { $_.rapidSeconds -lt 0.05 -or $_.rapidSeconds -ge 0.18 -or
                    $_.freshSeconds -lt 0.18 -or !$_.primaryDeferredToLane }).Count -ne 0) {
                throw 'The relic after the live fork must reject rapid input and give a fresh direction priority over Enter.'
            }
            $report.ChoiceBoundaries = $choiceBoundaries
            $report.ClearRenderedFrames = @($result.frames | ForEach-Object {
                if ($_.width -ne $frameWidth -or $_.height -ne $frameHeight -or $_.misses -ne 0) {
                    throw ('Invalid ordinary-course frame: ' + $_.name)
                }
                if ($_.name -eq 'finish-relic-to-run' -and [string]::IsNullOrWhiteSpace($_.pattern)) {
                    throw 'The transition render must show an active trap after relic selection.'
                }
                if ($_.name -in @('finish-relic-to-run','finish-escape') -and
                    ([string]::IsNullOrWhiteSpace($_.progressText) -or $_.progressToTitlePixels -le 0 -or $_.progressToLanePixels -le 0)) {
                    throw 'The normal run progress must read below the title and above the lane instructions.'
                }
                if ($_.name -eq 'finish-route-choice' -and $_.forkExitCount -ne 3) {
                    throw 'The route choice must show three actual corridor exits.'
                }
                if ($_.name -eq 'finish-relic-choice' -and
                    ($_.progressText -cne '집중 축 획득 · ← / ↓ / → 또는 클릭' -or $_.choicePromptHeightPixels -lt 11 -or $_.choicePromptToCardPixels -le 0)) {
                    throw 'The scripted center exit must acknowledge its focus gift and keep the controls readable above the cards.'
                }
                if ($_.name -eq 'finish-escape') {
                    if ($_.exitSlotAlpha -le 0) { throw 'The normal escape stage must retain its visible exit marker.' }
                    if ($_.titleText -cne '마지막 관문') { throw 'The PC escape title must identify the final gate.' }
                    if ($_.actionCue -cne '↑/↓ · 숙이기' -or $_.actionCueLines -ne 1 -or $_.pcTimingCueLines -ne 1 -or
                        $_.pcTimingCue -cnotmatch ('^클러치' + $projectedBeat) -or $_.pcCueGapPixels -lt 1) {
                        throw 'The final gate must show both arrows for the slide and its live clutch beat.'
                    }
                    if ($_.comboBadge -cnotmatch '^콤보 \d+\s+연쇄' -or $_.comboBadgeLines -ne 1 -or
                        $_.comboToPausePixels -le 0 -or ($_.rewardPipsVisible -and $_.comboTextToPipsPixels -le 0)) {
                        throw 'The normal escape combo must fit on one line and clear nearby visible controls.'
                    }
                }
                $framePath = Join-Path $root ('frame-' + $_.name + '.png')
                @{Name=$_.name; Width=$_.width; Height=$_.height; Pattern=$_.pattern; Channel=$_.channel; Distance=$_.distance;
                    ExitSlotAlpha=$_.exitSlotAlpha; ComboBadge=$_.comboBadge; ComboBadgeLines=$_.comboBadgeLines;
                    ComboToPausePixels=$_.comboToPausePixels; ComboTextToPipsPixels=$_.comboTextToPipsPixels; RewardPipsVisible=$_.rewardPipsVisible;
                    TitleText=$_.titleText; ProgressText=$_.progressText; PrimaryResultLabel=$_.primaryResultLabel; ForkSigns=$_.forkSigns;
                    ActionCue=$_.actionCue; ActionCueLines=$_.actionCueLines; PcTimingCue=$_.pcTimingCue;
                    PcTimingCueLines=$_.pcTimingCueLines; PcCueGapPixels=$_.pcCueGapPixels;
                    PrimaryResultFontSize=$_.primaryResultFontSize; PrimaryResultFontCap=$_.primaryResultFontCap;
                    ProgressToTitlePixels=$_.progressToTitlePixels; ProgressToLanePixels=$_.progressToLanePixels;
                    ChoicePromptHeightPixels=$_.choicePromptHeightPixels; ChoicePromptToCardPixels=$_.choicePromptToCardPixels;
                    SHA256=(Get-FileHash -LiteralPath $framePath -Algorithm SHA256).Hash}
            })
            if (@($report.ClearRenderedFrames.SHA256 | Select-Object -Unique).Count -ne $expected.Count) {
                throw 'Each ordinary-course boundary must have its own render.'
            }
        }
        if ($captureSave) {
            $saveFrames = 'save-choose-slot,save-confirm-slot,save-unlocked-lobby,save-occupied-slot,save-overwrite-review'
            if (($result.frames.name -join ',') -cne $saveFrames) {
                throw 'The PC save must show slot selection, confirmation, the unlocked lobby and occupied-slot review.'
            }
        }
        if ($capturePreparation) {
            $expected = if ($captureFirstUse) { 'infinite-preparation-gift,infinite-preparation-relic,infinite-preparation-ready,infinite-preparation-detail' }
                else { 'infinite-preparation-final-use' }
            if (($result.infinitePreparationFrames.name -join ',') -cne $expected -or
                @($result.infinitePreparationFrames | Where-Object { $_.width -ne $frameWidth -or $_.height -ne $frameHeight }).Count) {
                throw 'Capture each preparation stage and the final-use action at the requested resolution.'
            }
            if ($captureFirstUse) { $report.InfinitePreparationFrames = @() }
            $report.InfinitePreparationFrames += @($result.infinitePreparationFrames | ForEach-Object {
                $image = Join-Path $root ('frame-' + $_.name + '.png')
                @{Name=$_.name; Width=$_.width; Height=$_.height; SHA256=(Get-FileHash -LiteralPath $image -Algorithm SHA256).Hash}
            })
        }
        if ($captureFirstUse) {
            $expected = 'infinite-first-trap-far,infinite-first-trap-near,infinite-first-trap-contact'
            if (($result.frames.name -join ',') -cne $expected) {
                throw 'The live infinite run must render its first world obstacle from far approach through exact input.'
            }
            $far, $near, $contactFrame = $result.frames
            $comfortExpected = !$MotionComfortOff
            if ($far.rotationPattern) {
                $turn = switch -CaseSensitive ($far.channel) {
                    'Left' { @{Direction=-1; Action='← · 좌회전'} }
                    'Right' { @{Direction=1; Action='→ · 우회전'} }
                    default { throw 'The first rotation must have an authored side.' }
                }
                $expectedAction = $turn.Action
                $contactLean = $contactFrame.corridorRoll * $turn.Direction
                if ($near.corridorRoll * $turn.Direction -le 0.05 -or
                    @($result.frames | Where-Object {
                        ($_.corridorRoll * $turn.Direction) -lt -0.01 -or ($_.corridorRoll * $turn.Direction) -gt 1.61
                    }).Count -ne 0 -or
                    ($comfortExpected -and ($contactLean -lt 0.85 -or $contactLean -gt 1.0)) -or
                    (!$comfortExpected -and $contactLean -lt 1.4)) {
                    throw 'The live turn must lean in the correct direction at its configured comfort angle.'
                }
            }
            else {
                $expectedAction = switch -CaseSensitive ($far.avoidance + '/' + $far.channel) {
                    'Jump/Center' { '↑/↓ · 점프' }
                    'Slide/Center' { '↑/↓ · 숙이기' }
                    'Twist/Left' { '→ · 비틀기' }
                    'Twist/Right' { '← · 비틀기' }
                    default { throw 'The first obstacle must have an authored avoidance and position.' }
                }
                if (@($result.frames | Where-Object { [Math]::Abs($_.corridorRoll) -gt 0.01 }).Count -ne 0) {
                    throw 'The corridor must stay level at an obstacle without a turn.'
                }
            }
            $rotations = @($result.rotationRecoveries | Where-Object { $null -ne $_ })
            if ($rotations.Count -ne [int][bool]$far.rotationPattern) {
                throw 'Recovery telemetry must accompany the first hit when it is a rotation.'
            }
            $report.RotationRecoveries = @(foreach ($rotation in $rotations) {
                $contact = $rotation.contact
                if ($rotation.channel -cne $contactFrame.channel -or $rotation.pattern -cne $contactFrame.pattern -or
                    !$contact.activePattern -or [Math]::Abs($contact.corridorRoll - $contactFrame.corridorRoll) -gt 0.01 -or
                    [Math]::Sign($contact.gateRoll) -ne [Math]::Sign($contact.corridorRoll) -or
                    @($rotation.approach).Count -lt 2 -or @($rotation.recovery).Count -lt 2 -or
                    @($rotation.approach | Where-Object { !$_.activePattern }).Count -gt 0 -or
                    @($rotation.recovery | Where-Object { $_.activePattern }).Count -gt 0) {
                    throw 'Rotation telemetry must describe the same live trap and its quiet recovery window.'
                }
                $firstRecovery = $rotation.recovery[0]
                $firstRecoverySeconds = $firstRecovery.realtime - $contact.realtime
                $lastRecoverySeconds = $rotation.recovery[-1].realtime - $contact.realtime
                if ($firstRecovery.frame -ne $contact.frame + 1 -or $firstRecoverySeconds -ge 0.20 -or
                    $lastRecoverySeconds -lt 0.20) {
                    throw 'Rotation telemetry must sample the first post-hit frame and continue for 200 ms.'
                }
                $firstRoll = [Math]::Abs($firstRecovery.corridorRoll)
                $contactSign = [Math]::Sign($contact.corridorRoll)
                if ($firstRoll -le 0.05 -or $firstRoll -ge [Math]::Abs($contact.corridorRoll) -or
                    [Math]::Abs($rotation.recovery[-1].corridorRoll) -ge $firstRoll -or
                    @($rotation.recovery | Where-Object { $_.corridorRoll * $contactSign -lt -0.01 }).Count -gt 0) {
                    throw 'The illustrated corridor must still lean in the correct direction immediately after contact and then settle without reversing.'
                }
                $samples = @($rotation.approach) + @($contact) + @($rotation.recovery)
                for ($sampleIndex = 0; $sampleIndex -lt $samples.Count; $sampleIndex++) {
                    $sample = $samples[$sampleIndex]
                    if (($sampleIndex -gt 0 -and ($sample.frame -le $samples[$sampleIndex - 1].frame -or
                            $sample.realtime -le $samples[$sampleIndex - 1].realtime)) -or
                        [Math]::Abs($sample.progressRoll) -gt 0.01 -or [Math]::Abs($sample.judgementRoll) -gt 0.01 -or
                        [Math]::Abs($sample.pauseRoll) -gt 0.01) {
                        throw 'Rotation telemetry must advance frame-by-frame while the HUD stays level.'
                    }
                }
                @{
                    Pattern=$rotation.pattern; Channel=$rotation.channel; ContactFrame=$contact.frame
                    FirstRecoveryMilliseconds=[Math]::Round(1000 * $firstRecoverySeconds, 2)
                    FirstCorridorStep=[Math]::Round($firstRecovery.corridorRoll - $contact.corridorRoll, 3)
                    FirstGateStep=[Math]::Round($firstRecovery.gateRoll - $contact.gateRoll, 3)
                    Samples=@($samples | ForEach-Object {
                        @{Frame=$_.frame; Milliseconds=[Math]::Round(1000 * ($_.realtime - $contact.realtime), 2)
                            CorridorRoll=$_.corridorRoll; GateRoll=$_.gateRoll; ActivePattern=$_.activePattern
                            ProgressRoll=$_.progressRoll; JudgementRoll=$_.judgementRoll; PauseRoll=$_.pauseRoll}
                    })
                }
            })
            if ($contactFrame.comboBadge -and ($contactFrame.comboBadge -cnotmatch '^콤보 \d+\s+연쇄' -or
                $contactFrame.comboBadgeLines -ne 1 -or $contactFrame.comboToPausePixels -le 0 -or
                ($contactFrame.rewardPipsVisible -and $contactFrame.comboTextToPipsPixels -le 0))) {
                throw 'A visible combo label must fit on one line with room for the reward pips and pause button.'
            }
            if ($far.worldTrapViewport.z -le $near.worldTrapViewport.z -or
                $near.worldTrapViewport.z -le $contactFrame.worldTrapViewport.z -or $contactFrame.worldTrapViewport.z -le 0) {
                throw 'The world trap must advance in perspective through contact.'
            }
            if (!$far.trapTelegraphVisible -or $contactFrame.trapTelegraphVisible) {
                throw 'The environment warning must be visible in advance and give way at contact.'
            }
            $report.InfiniteFrames = @($result.frames | ForEach-Object {
                $timing = switch -CaseSensitive ($_.timingType) {
                    'Clutch' { '클러치' }
                    'Offbeat' { '엇박' }
                    'Perfect' { '정박' }
                    default { throw 'The first obstacle must have an authored beat.' }
                }
                if ($_.width -ne $frameWidth -or $_.height -ne $frameHeight -or
                    [string]::IsNullOrWhiteSpace($_.pattern) -or $_.pattern -cne $far.pattern -or $_.channel -cne $far.channel -or
                    $_.motionComfortEnabled -ne $comfortExpected -or $_.actionCue -cne $expectedAction -or
                    $_.paused -or $_.misses -ne 0 -or !$_.worldTrapVisible -or
                    $_.timingBoardVisible -or $_.timingGuide -or $_.actionCueLines -ne 1 -or $_.pcTimingCueLines -ne 1 -or
                    $_.pcTimingCue -cnotmatch ('^' + $timing + $projectedBeat) -or $_.pcCueGapPixels -lt 1 -or
                    ![string]::IsNullOrEmpty($_.judgementFeedback) -or $_.exitSlotAlpha -ne 0) {
                    throw ('Invalid live infinite trap frame: ' + $_.name)
                }
                if ([Math]::Abs($_.progressRoll) -gt 0.01 -or [Math]::Abs($_.judgementRoll) -gt 0.01 -or
                    [Math]::Abs($_.pauseRoll) -gt 0.01) {
                    throw ('The PC HUD and judgement line must stay level: ' + $_.name)
                }
                $framePath = Join-Path $root ('frame-' + $_.name + '.png')
                @{Name=$_.name; Width=$_.width; Height=$_.height; Pattern=$_.pattern;
                    Channel=$_.channel; Avoidance=$_.avoidance; TimingType=$_.timingType; RotationPattern=$_.rotationPattern;
                    CoreDeltaSeconds=$_.coreDeltaSeconds;
                    MarkerX=$_.markerX; MarkerY=$_.markerY; JudgementY=$_.judgementY;
                    CorridorRoll=$_.corridorRoll; ProgressRoll=$_.progressRoll;
                    JudgementRoll=$_.judgementRoll; PauseRoll=$_.pauseRoll;
                    MotionComfortEnabled=$_.motionComfortEnabled;
                    ActionCue=$_.actionCue; ActionCueLines=$_.actionCueLines; PcTimingCue=$_.pcTimingCue;
                    PcTimingCueLines=$_.pcTimingCueLines; PcCueGapPixels=$_.pcCueGapPixels;
                    TimingGuide=$_.timingGuide; WorldTrapVisible=$_.worldTrapVisible;
                    TrapTelegraphVisible=$_.trapTelegraphVisible;
                    ComboBadge=$_.comboBadge; ComboBadgeLines=$_.comboBadgeLines;
                    ComboToPausePixels=$_.comboToPausePixels; ComboTextToPipsPixels=$_.comboTextToPipsPixels;
                    ExitSlotAlpha=$_.exitSlotAlpha;
                    SHA256=(Get-FileHash -LiteralPath $framePath).Hash}
            })
        }
        if ($result.recordSchemaVersion -ne 2 -or $result.recordFieldCount -ne 26 -or
            $result.recordComparatorControls -ne 78 -or $result.legacyRecordComparisonBlindSpots -ne 60 -or $result.recordInvalidControls -ne 9) {
            throw ('Full-record comparison controls are incomplete: ' + $phase)
        }
        if ($phase -in @('first-use','last-use') -and $result.savedSlotComparisons -lt 1) {
            throw ('Fresh-process saved-slot metadata comparison is missing: ' + $phase)
        }
        if ($phase -eq 'same-setup-retry' -and ($result.sameSetupRetries -ne 1 -or !$result.secondRunAliveAfterSlotClear -or
            !$result.terminalBeforeQuit -or $result.infiniteRuns -ne 1 -or $result.savedSlotComparisons -lt 1)) {
            throw 'The real result button must produce one same-setup restart and one pre-quit settlement.'
        }
        if ($captureRetry) {
            $expected = if ($phase -eq 'same-setup-other-slot') { 'same-setup-abandon-pause,same-setup-reserve' } else { 'same-setup-offered,same-setup-review,same-setup-exhausted' }
            if (($result.frames.name -join ',') -cne $expected -or
                @($result.frames | Where-Object { $_.width -ne $frameWidth -or $_.height -ne $frameHeight }).Count) {
                throw 'The isolated retry render must show each expected result at the selected size.'
            }
            if ($phase -eq 'same-setup-retry') { $report.SameSetupFrames = @() }
            $report.SameSetupFrames += @($result.frames | ForEach-Object {
                $image = Join-Path $root ('frame-' + $_.name + '.png')
                @{Name=$_.name; Width=$_.width; Height=$_.height; SHA256=(Get-FileHash -LiteralPath $image -Algorithm SHA256).Hash}
            })
        }
        if ($phase -in @('same-setup-verify','same-setup-verify-again') -and
            ($result.infiniteRuns -ne 2 -or $result.infiniteRecordComparisons -lt 2)) {
            throw 'Both stored infinite results must survive normal restart and relaunch.'
        }
        if ($phase -in @('same-setup-other-slot','same-setup-other-slot-verify') -and
            (!$result.sameSetupOtherSlotPreserved -or $result.infiniteRuns -ne 4 -or $result.clears -ne 3 -or
                ($result.uses -join ',') -cne '2,0,0' -or $result.savedSlotComparisons -lt 1)) {
            throw 'The ready first slot and both additional settlements must remain after selecting and canceling Change Loadout.'
        }
        if ($captureRecordBoard) {
            $frames = @($result.frames)
            $expected = 'record-normal,record-normal-review,record-infinite,record-infinite-ranking,record-infinite-review'
            if (!$result.pcRecordReviewPracticeObserved -or ($frames.name -join ',') -cne $expected -or
                @($frames | Where-Object { $_.width -ne $frameWidth -or $_.height -ne $frameHeight }).Count) {
                throw 'Actual PC records, ranking and review practice did not complete at the requested size.'
            }
            $report.RecordBoardFrames = @($frames | ForEach-Object {
                $image = Join-Path $root ('frame-' + $_.name + '.png')
                @{Name=$_.name; Width=$_.width; Height=$_.height; SHA256=(Get-FileHash -LiteralPath $image -Algorithm SHA256).Hash}
            })
            if (@($report.RecordBoardFrames.SHA256 | Select-Object -Unique).Count -ne 5) {
                throw 'Each board state must yield a different frame.'
            }
        }
        if ($captureNormalFailure) {
            $frames = @($result.frames)
            $afterCore = $phase -eq 'normal-after-core-fail'
            $observedAction = if ($afterCore) { $result.failureRetryObserved } else { $result.failurePracticeObserved }
            if (!$result.normalFailureObserved -or !$observedAction -or !$result.record.valid -or $result.record.coreRetrieved -ne $afterCore -or
                ($frames.name -join ',') -cne ($phase + ',' + $phase + '-review') -or
                @($frames | Where-Object { $_.width -ne $frameWidth -or $_.height -ne $frameHeight }).Count) {
                throw ('The expected normal failure, its review and fresh action must be visible: ' + $phase)
            }
            if (!$afterCore) { $report.NormalFailureFrames = @() }
            $report.NormalFailureFrames += @($frames | ForEach-Object {
                $image = Join-Path $root ('frame-' + $_.name + '.png')
                @{Name=$_.name; Width=$_.width; Height=$_.height; SHA256=(Get-FileHash -LiteralPath $image -Algorithm SHA256).Hash}
            })
        }
        if ($phase -eq 'normal-core-failure-verify' -and ($result.failures -ne 3 -or !$result.failureLobbyObserved -or
            $result.attemptRecordComparisons -ne 3 -or @($report.NormalFailureFrames | Select-Object -ExpandProperty SHA256 -Unique).Count -ne 4)) {
            throw 'Both failures must survive restart, and the separate lobby action must settle once without saving.'
        }
        if ($UnreadableSave -and (!$result.unreadableSavePreserved -or
            ($phase -eq 'unreadable-seed' -and !$result.unreadableSaveSeeded) -or
            ($phase -ne 'unreadable-seed' -and (!$result.unreadableRetryPreserved -or $result.unreadableBlockedCommands -ne 4)))) {
            throw ('Real unreadable-save boot/command/preservation coverage is incomplete: ' + $phase)
        }
        if ($PracticeQuit -and ($result.clears -ne 0 -or $result.failures -ne 0 -or $result.abandons -ne 0 -or
            $result.infiniteRuns -ne 0 -or $result.growthPoints -ne 0 -or $result.candidate -or
            @($result.uses | Where-Object { $_ -ne 0 }).Count -or
            ($phase -eq 'practice-live' -and ($result.onboardingComplete -or $result.terminalBeforeQuit -or !$result.quitCallbackObserved)) -or
            ($phase -eq 'practice-lobby-quit' -and (!$result.onboardingComplete -or !$result.quitCallbackObserved)) -or
            ($phase -eq 'practice-review' -and (!$result.practiceReviewCompleted -or !$result.terminalBeforeQuit -or $result.onboardingComplete)) -or
            ($phase -eq 'practice-complete' -and (!$result.practiceIncompletePreserved -or !$result.practiceCompletedBeforeQuit -or !$result.practiceForegroundActionPreserved)) -or
            ($phase -in @('practice-verify','practice-verify-again') -and (!$result.onboardingComplete -or !$result.practiceNormalEntryRestored)))) {
            throw ('Real practice-quit completion/zero-progression coverage is incomplete: ' + $phase)
        }
        $expectedBackgroundChecks = if ($BackgroundResults -and $phase -in @('clear','first-use','last-use','live-normal','normal-fail')) { 1 } else { 0 }
        if ($result.backgroundResultsRequested -ne [bool]$BackgroundResults -or $result.backgroundChecks -ne $expectedBackgroundChecks) {
            throw ('Background callback evidence missing or unexpectedly enabled: ' + $phase)
        }
        $expectScopedGoals = [bool]$ScopedGoals
        if ($result.scopedGoalsRequested -ne $expectScopedGoals -or
            $result.normalReviewGoalEarned -ne ($expectScopedGoals -and $phase -eq 'clear') -or
            $result.normalReviewGoalPersisted -ne ($expectScopedGoals -and $phase -in @('save','first-use','last-use','verify','verify-again')) -or
            $result.normalReviewGoalFailed -ne ($expectScopedGoals -and $phase -eq 'normal-fail') -or
            $result.normalReviewGoalFailurePersisted -ne ($expectScopedGoals -and $phase -in @('verify-failure','verify-failure-again')) -or
            $result.infiniteReviewGoalEarned -ne ($expectScopedGoals -and $phase -eq 'last-use') -or
            $result.infiniteReviewGoalPersisted -ne ($expectScopedGoals -and $phase -in @('verify','verify-again'))) {
            throw ('Scoped review goal earnings and fresh-process persistence coverage is incomplete: ' + $phase)
        }
        if ($InteractiveMenus -and !$result.nativeMenuCandidatePreserved) {
            throw ('Required native menu/candidate coverage did not complete: ' + $phase)
        }
        if ($InteractiveBoards -and $phase -ne 'clear' -and
            (!$result.nativeBoardsCompleted -or $result.nativeProfilePagesMask -ne 15 -or !$result.nativeRecordBoardObserved)) {
            throw ('Required native profile/record coverage did not complete: ' + $phase)
        }
        if ($phase -eq 'window-boards') {
            $chords = @($result.nativeRecordChords)
            $directions = @{}
            $wrongTransition = $false
            foreach ($chord in $chords) {
                if ($chord.direction -cnotin @('Left','Right') -or $directions.ContainsKey($chord.direction) -or
                    $chord.beforeFrame -lt 0 -or $chord.beforeFrame -ne $chord.afterFrame -or
                    $chord.toPage -lt -1 -or $chord.toPage -gt 3 -or $chord.laneApplied -isnot [bool]) {
                    throw 'Native record chord evidence must identify a distinct direction and one Unity frame.'
                }
                $expectedFrom = if ($chord.direction -ceq 'Left') { 0 } else { 3 }
                if ($chord.fromPage -ne $expectedFrom) { throw 'A native record chord must start on its wraparound page.' }
                $directions[$chord.direction] = $true
                $wrongTransition = $wrongTransition -or !$chord.laneApplied -or $chord.toPage -ne (3 - $expectedFrom)
            }
            $chordStatus = if ($wrongTransition) { 'ObservedWrongTransition' }
                elseif ($directions.Count -eq 2) { 'Verified' }
                else { 'Unobserved' }
            if ($result.nativeRecordChordStatus -cne $chordStatus) {
                throw 'The reported native record chord status does not match the observed frames.'
            }
            $report.NativeRecordChords = $chords
            $report.NativeRecordChordStatus = $chordStatus
        }
        $expectedGiftStarts = if ($GiftHistory -and $phase -in @('gift-history-first','gift-history-last')) { 3 } else { 0 }
        if ($result.giftHistoryRequested -ne [bool]$GiftHistory -or $result.giftHistoryStarts -ne $expectedGiftStarts) {
            throw ('Gift history mode/start coverage differs: ' + $phase)
        }
        if ($GiftHistory) {
            $expectedUses = if ($phase -eq 'gift-history-seed') { @(2,2,2) } elseif ($phase -eq 'gift-history-first') { @(1,1,1) } else { @(0,0,0) }
            $expectEmpty = $phase -in @('gift-history-last','gift-history-verify','gift-history-verify-again')
            if (!$result.giftHistoryMetadataPreserved -or $result.clears -ne 3 -or $result.failures -ne 0 -or
                $result.abandons -ne 0 -or $result.infiniteRuns -ne 0 -or $result.candidate -or
                $result.uses.Count -ne 3 -or ($result.uses -join ',') -cne ($expectedUses -join ',') -or
                $result.giftHistoryEmptyPreserved -ne $expectEmpty -or $result.giftHistoryThirdUseRejected -ne $expectEmpty -or
                ($expectedGiftStarts -eq 3 -and ($result.savedSlotComparisons -ne 3 -or $result.giftHistorySlots.Count -ne 3)) -or
                ($phase -eq 'gift-history-last' -and !$result.secondRunAliveAfterSlotClear)) {
                throw ('Fresh-process gift history metadata/use/empty-state evidence is incomplete: ' + $phase)
            }
        }
        $report.Phases += @{Phase=$phase; SHA256=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash;
            QuitCallbackObserved=$result.quitCallbackObserved; AudioOutputMuted=$result.audioOutputMuted;
            Clears=$result.clears; InfiniteRuns=$result.infiniteRuns; Growth=$result.growthPoints;
            SameSetupRetries=$result.sameSetupRetries;
            PracticeCompletedBeforeCourseEntry=$result.practiceCompletedBeforeCourseEntry;
            Uses=$result.uses; AutomaticResumes=$result.automaticResumes; BackgroundChecks=$result.backgroundChecks;
            InputUnavailableWaitFrames=$result.inputUnavailableWaitFrames; ResumeCountdownWaitFrames=$result.resumeCountdownWaitFrames;
            NativeLoadoutLoopCompleted=$result.nativeLoopCompleted; NativeMenuCandidatePreserved=$result.nativeMenuCandidatePreserved;
            RecordSchemaVersion=$result.recordSchemaVersion; RecordComparatorControls=$result.recordComparatorControls;
            RecordInvalidControls=$result.recordInvalidControls;
            UnreadableSavePreserved=$result.unreadableSavePreserved; UnreadableBlockedCommands=$result.unreadableBlockedCommands;
            OnboardingComplete=$result.onboardingComplete; PracticeCompletedBeforeQuit=$result.practiceCompletedBeforeQuit;
            PracticeIncompletePreserved=$result.practiceIncompletePreserved; PracticeForegroundActionPreserved=$result.practiceForegroundActionPreserved;
            PracticeNormalEntryRestored=$result.practiceNormalEntryRestored;
            PracticeReviewCompleted=$result.practiceReviewCompleted;
            LegacyRecordComparisonBlindSpots=$result.legacyRecordComparisonBlindSpots; SavedSlotComparisons=$result.savedSlotComparisons;
            NormalRecordComparisons=$result.normalRecordComparisons; InfiniteRecordComparisons=$result.infiniteRecordComparisons;
            AttemptRecordComparisons=$result.attemptRecordComparisons; ScopedGoalsRequested=$result.scopedGoalsRequested;
            NormalReviewGoalEarned=$result.normalReviewGoalEarned; NormalReviewGoalPersisted=$result.normalReviewGoalPersisted;
            NormalReviewGoalFailed=$result.normalReviewGoalFailed; NormalReviewGoalFailurePersisted=$result.normalReviewGoalFailurePersisted;
            InfiniteReviewGoalEarned=$result.infiniteReviewGoalEarned; InfiniteReviewGoalPersisted=$result.infiniteReviewGoalPersisted}
        $report.Phases[-1].GiftHistoryRequested = $result.giftHistoryRequested
        $report.Phases[-1].NativeBoardsCompleted = $result.nativeBoardsCompleted
        $report.Phases[-1].NativeGestureObserverControls = $result.nativeGestureObserverControls
        $report.Phases[-1].NativeProfilePagesMask = $result.nativeProfilePagesMask
        $report.Phases[-1].NativeRecordBoardObserved = $result.nativeRecordBoardObserved
        $report.Phases[-1].GiftHistoryStarts = $result.giftHistoryStarts
        $report.Phases[-1].GiftHistoryMetadataPreserved = $result.giftHistoryMetadataPreserved
        $report.Phases[-1].GiftHistoryEmptyPreserved = $result.giftHistoryEmptyPreserved
        $report.Phases[-1].GiftHistoryThirdUseRejected = $result.giftHistoryThirdUseRejected
    }
    $report.FailedPhase = ''
    if ($InteractiveBoards -and $report.NativeRecordChordStatus -ceq 'ObservedWrongTransition') {
        throw 'The board and relaunch checks completed, but a same-frame record chord took the wrong route.'
    }
    $report.Succeeded = $true
}
catch {
    $report.Error = $_.Exception.ToString()
    if ($report.FailedPhase) {
        $failedResult = Join-Path $root ($report.FailedPhase + '.json')
        if (Test-Path -LiteralPath $failedResult) {
            $failure = Get-Content -LiteralPath $failedResult -Raw | ConvertFrom-Json
            $report.Error += ' Phase state: ' + $failure.screen + '; ' + $failure.error
        }
    }
}
finally {
    $personalPreferencesAfter = Read-PersonalPreferences
    $report.PersonalPreferencesUnchanged = $personalPreferencesBefore -ceq $personalPreferencesAfter
    if (!$report.PersonalPreferencesUnchanged) {
        $initial = $personalPreferencesBefore | ConvertFrom-Json -AsHashtable
        $current = $personalPreferencesAfter | ConvertFrom-Json -AsHashtable
        $report.ChangedPersonalPreferenceKeyNames = @(foreach ($store in $initial.Keys) {
            foreach ($name in @($initial[$store].Keys) + @($current[$store].Keys) | Sort-Object -Unique) {
                if (($initial[$store][$name] | ConvertTo-Json -Depth 8 -Compress) -cne
                    ($current[$store][$name] | ConvertTo-Json -Depth 8 -Compress)) {
                    [ordered]@{Store=$store;Key=$name}
                }
            }
        })
    }
    $report.ProjectSettingsUnchanged = $settingsHash -ceq (Get-FileHash -LiteralPath $settings -Algorithm SHA256).Hash
    $stopped = @($processes | Where-Object { !$_.Stopped -or $_.TimedOut -or $_.ExitCode -ne $_.ExpectedExitCode }).Count -eq 0
    $report.CompletedUtc = [DateTime]::UtcNow.ToString('O')
    $report.Succeeded = $report.Succeeded -and $report.PersonalPreferencesUnchanged -and $report.ProjectSettingsUnchanged -and $stopped
    [IO.File]::WriteAllText((Join-Path $root 'report.json'), ($report | ConvertTo-Json -Depth 9))
}
[ordered]@{Report=(Join-Path $root 'report.json'); SHA256=(Get-FileHash -LiteralPath (Join-Path $root 'report.json') -Algorithm SHA256).Hash;
    Succeeded=$report.Succeeded; Phases=$report.Phases.Count; SafetyControls=$report.SafetyControls.Count; PersonalPreferencesUnchanged=$report.PersonalPreferencesUnchanged;
    ProjectSettingsUnchanged=$report.ProjectSettingsUnchanged; Error=$report.Error} | ConvertTo-Json -Depth 5
if (!$report.Succeeded) { throw 'Isolated player persistence failed; inspect preserved reports/logs. No personal preferences were restored or deleted.' }
try { & (Join-Path $PSScriptRoot 'complete-greed-check.ps1') -Kind Player -RunRoot $root -Id $id }
catch { Write-Warning "Greed cleanup skipped: $_" }

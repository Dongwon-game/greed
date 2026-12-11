[CmdletBinding()]
param(
    [string]$ProjectPath = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path,
    [string]$BuildPath,
    [string]$PackagePath,
    [string]$UnityEditorPath
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Get-StreamHash {
    param([System.IO.Stream]$Stream)
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($sha.ComputeHash($Stream)).Replace('-', '') }
    finally { $sha.Dispose() }
}

function Get-AllTypes {
    param($Types)
    foreach ($type in $Types) {
        $type
        Get-AllTypes $type.NestedTypes
    }
}

function Assert-DevToolPolicy {
    param($Method)
    $instructions = @($Method.Body.Instructions)
    $codes = @($instructions | ForEach-Object { $_.OpCode.Code.ToString() })
    if (!$Method.IsStatic -or $Method.ReturnType.FullName -ne 'System.Boolean' -or $Method.Parameters.Count -ne 2 -or
        $Method.Parameters[0].ParameterType.FullName -ne 'System.Boolean' -or $Method.Parameters[1].ParameterType.FullName -ne 'System.Boolean' -or
        ($codes -join ',') -cne 'Ldarg_0,Ldarg_1,Or,Ret') {
        throw 'Development policy must return isEditor OR isDebugBuild; update its explicit IL contract if the compiler changes.'
    }
}

function Assert-ModeGetter {
    param($Method)
    $instructions = @($Method.Body.Instructions)
    $expectedCalls = @(
        'System.Boolean UnityEngine.Application::get_isEditor()',
        'System.Boolean UnityEngine.Debug::get_isDebugBuild()',
        'System.Boolean GreedLast.GreedLastDevToolPolicy::ShouldEnable(System.Boolean,System.Boolean)'
    )
    if (!$Method.IsStatic -or $Method.ReturnType.FullName -ne 'System.Boolean' -or $Method.Parameters.Count -ne 0 -or
        $instructions.Count -ne 4 -or $instructions[3].OpCode.Code.ToString() -ne 'Ret') {
        throw ('Development mode getter must return only the shared runtime policy: ' + $Method.DeclaringType.Name)
    }
    for ($index = 0; $index -lt 3; $index++) {
        if ($instructions[$index].OpCode.Code.ToString() -ne 'Call' -or $instructions[$index].Operand.FullName -cne $expectedCalls[$index]) {
            throw ('Development mode getter inputs differ from actual editor/build state: ' + $Method.DeclaringType.Name)
        }
    }
}

function Assert-ConnectionGuard {
    param($Method)
    $instructions = @($Method.Body.Instructions)
    $backend = $Method.DeclaringType.Name -eq 'GreedLastMockBackend'
    $expected = if ($backend) { 'GreedLastDevToolPolicy::ShouldEnable' } else { 'GreedLastApp::get_DevToolsEnabled' }
    $gate = -1
    for ($index = 0; $index -lt $instructions.Count; $index++) {
        $instruction = $instructions[$index]
        if ($instruction.OpCode.Code.ToString() -in @('Call', 'Callvirt') -and $instruction.Operand.FullName.Contains($expected)) {
            $gate = $index
            break
        }
    }
    if ($gate -lt 0 -or $gate + 1 -ge $instructions.Count) { throw 'Development connection guard missing.' }
    # Inspect the false path, not just a call anywhere in the method.
    $branch = $instructions[$gate + 1]
    if ($backend) {
        $calls = @($instructions | Where-Object { $_.OpCode.Code.ToString() -in @('Call', 'Callvirt') } | ForEach-Object { $_.Operand.FullName })
        if (!($calls -match 'Application::get_isEditor') -or !($calls -match 'Debug::get_isDebugBuild') -or $branch.OpCode.Code.ToString() -notin @('Brtrue', 'Brtrue_S')) {
            throw 'Backend mode inputs or false-path branch missing.'
        }
        $falsePath = @($instructions | Where-Object { $_.Offset -gt $branch.Offset -and $_.Offset -lt $branch.Operand.Offset })
        if ($falsePath.Count -ne 3 -or $falsePath[0].OpCode.Code.ToString() -ne 'Ldarg_0' -or $falsePath[1].OpCode.Code.ToString() -ne 'Ldfld' -or $falsePath[1].Operand.Name -ne 'online' -or $falsePath[2].OpCode.Code.ToString() -ne 'Ret') {
            throw 'Nondevelopment backend must return its unchanged online state.'
        }
    }
    elseif ($branch.OpCode.Code.ToString() -notin @('Brfalse', 'Brfalse_S') -or $branch.Operand.OpCode.Code.ToString() -ne 'Ret') {
        throw 'Nondevelopment app must return before invoking the backend.'
    }
    $mutationsBeforeGate = @($instructions | Where-Object { $_.Offset -lt $branch.Offset -and $_.OpCode.Code.ToString() -in @('Stfld', 'Stsfld') })
    if ($mutationsBeforeGate.Count -ne 0) { throw 'Connection state can change before its development gate.' }
}

function Assert-SnapshotToolGuard {
    param($Method)
    $instructions = @($Method.Body.Instructions)
    $expectedCalls = @('Application::get_isEditor', 'Debug::get_isDebugBuild', 'GreedLastDevToolPolicy::ShouldEnable')
    for ($index = 0; $index -lt 3; $index++) {
        if ($instructions[$index].OpCode.Code.ToString() -ne 'Call' -or !$instructions[$index].Operand.FullName.Contains($expectedCalls[$index])) {
            throw ('Development snapshot tool mode inputs missing: ' + $Method.Name)
        }
    }
    $branch = $instructions[3]
    if ($branch.OpCode.Code.ToString() -notin @('Brtrue', 'Brtrue_S')) { throw 'Snapshot tool development branch missing.' }
    $falsePath = @($instructions | Where-Object { $_.Offset -gt $branch.Offset -and $_.Offset -lt $branch.Operand.Offset })
    $calls = @($falsePath | Where-Object { $_.OpCode.Code.ToString() -in @('Call', 'Callvirt') })
    $writes = @($falsePath | Where-Object { $_.OpCode.Code.ToString() -in @('Stfld', 'Stsfld') })
    if ($calls.Count -ne 1 -or !$calls[0].Operand.FullName.Contains('GreedLastMockBackend::LoadSelectedSaveSlotView()') -or $writes.Count -ne 0 -or $falsePath[-1].OpCode.Code.ToString() -ne 'Ret') {
        throw ('Nondevelopment snapshot tool must return without persistent mutation: ' + $Method.Name)
    }
}

function Assert-AppToolGuard {
    param($Method, [switch]$ReturnsHandled)
    $instructions = @($Method.Body.Instructions)
    if ($instructions[0].OpCode.Code.ToString() -ne 'Call' -or !$instructions[0].Operand.FullName.Contains('GreedLastApp::get_DevToolsEnabled()')) {
        throw ('App development tool must check its mode before state access: ' + $Method.Name)
    }
    $branch = $instructions[1]
    if ($ReturnsHandled) {
        if ($Method.ReturnType.FullName -cne 'System.Boolean' -or
            $branch.OpCode.Code.ToString() -notin @('Brtrue', 'Brtrue_S') -or
            $instructions[2].OpCode.Code.ToString() -cne 'Ldc_I4_0' -or
            $instructions[3].OpCode.Code.ToString() -cne 'Ret' -or
            $branch.Operand.Offset -ne $instructions[4].Offset) {
            throw ('Nondevelopment app tool must return false before handling input: ' + $Method.Name)
        }
        return
    }
    if ($Method.ReturnType.FullName -cne 'System.Void') { throw ('Unexpected app development command return type: ' + $Method.Name) }
    if ($branch.OpCode.Code.ToString() -in @('Brfalse', 'Brfalse_S')) {
        if ($branch.Operand.OpCode.Code.ToString() -ne 'Ret') { throw 'App tool false branch does not return.' }
    }
    elseif ($branch.OpCode.Code.ToString() -in @('Brtrue', 'Brtrue_S')) {
        $falsePath = @($instructions | Where-Object { $_.Offset -gt $branch.Offset -and $_.Offset -lt $branch.Operand.Offset })
        if ($falsePath.Count -ne 1 -or $falsePath[0].OpCode.Code.ToString() -ne 'Ret') { throw 'App tool false path can execute game commands.' }
    }
    else { throw 'App development tool branch missing.' }
}

function Assert-FreshTouchPolicy {
    param($Method)
    if (!$Method.IsStatic -or $Method.ReturnType.FullName -ne 'System.Boolean' -or $Method.Parameters.Count -ne 1 -or
        $Method.Parameters[0].ParameterType.FullName -ne 'UnityEngine.EventSystems.PointerEventData') {
        throw 'Fresh touch policy surface changed.'
    }
    $instructions = @($Method.Body.Instructions)
    $calls = @($instructions | Where-Object { $_.OpCode.Code.ToString() -in @('Call', 'Callvirt') })
    foreach ($signature in @(
        'UnityEngine.EventSystems.BaseInput UnityEngine.EventSystems.BaseInputModule::get_input()',
        'UnityEngine.Touch UnityEngine.EventSystems.BaseInput::GetTouch(System.Int32)',
        'System.Int32 UnityEngine.Touch::get_fingerId()',
        'UnityEngine.TouchPhase UnityEngine.Touch::get_phase()',
        'System.Int32 UnityEngine.EventSystems.BaseInput::get_touchCount()')) {
        if (@($calls | Where-Object { $_.Operand.FullName -ceq $signature }).Count -ne 1) {
            throw ('Fresh touch policy must read the active module/finger phase: ' + $signature)
        }
    }
    $phase = @($calls | Where-Object { $_.Operand.FullName -ceq 'UnityEngine.TouchPhase UnityEngine.Touch::get_phase()' })[0]
    $index = [Array]::IndexOf($instructions, $phase)
    $phaseReturn = @($instructions[($index + 1)..($index + 3)] | ForEach-Object { $_.OpCode.Code.ToString() })
    if (($phaseReturn -join ',') -cne 'Ldc_I4_0,Ceq,Ret' -or
        $instructions[-2].OpCode.Code.ToString() -ne 'Ldc_I4_0' -or $instructions[-1].OpCode.Code.ToString() -ne 'Ret') {
        throw 'A matching legacy finger must require Began (0), and a missing finger must return false.'
    }
}

function Assert-FreshTouchGate {
    param($Method)
    $instructions = @($Method.Body.Instructions)
    $gates = @($instructions | Where-Object {
        $_.OpCode.Code.ToString() -eq 'Call' -and $_.Operand.FullName -ceq
            'System.Boolean GreedLast.GreedLastPointerInput::IsFreshPress(UnityEngine.EventSystems.PointerEventData)'
    })
    if ($gates.Count -ne 1) { throw ('Fresh touch gate missing or repeated: ' + $Method.FullName) }
    $index = [Array]::IndexOf($instructions, $gates[0])
    $branch = $instructions[$index + 1]
    if ($branch.OpCode.Code.ToString() -notin @('Brtrue', 'Brtrue_S')) { throw 'Fresh touch rejection branch changed.' }
    $rejected = @($instructions | Where-Object { $_.Offset -gt $branch.Offset -and $_.Offset -lt $branch.Operand.Offset })
    if ($rejected.Count -ne 4 -or $rejected[0].OpCode.Code.ToString() -notin @('Ldarg_1', 'Ldloc_0') -or
        $rejected[1].OpCode.Code.ToString() -ne 'Ldc_I4_0' -or $rejected[2].OpCode.Code.ToString() -ne 'Callvirt' -or
        $rejected[2].Operand.FullName -cne 'System.Void UnityEngine.EventSystems.PointerEventData::set_eligibleForClick(System.Boolean)' -or
        $rejected[3].OpCode.Code.ToString() -ne 'Ret') {
        throw ('A rejected touch must clear click eligibility and return before input registration: ' + $Method.FullName)
    }
}

function Assert-ScreenFramePolicy {
    param($Method)
    $instructions = @($Method.Body.Instructions)
    $codes = @($instructions | ForEach-Object { $_.OpCode.Code.ToString() })
    if ($Method.IsStatic -or $Method.Parameters.Count -ne 0 -or $Method.ReturnType.FullName -ne 'System.Boolean' -or
        $instructions.Count -ne 9 -or $codes[0] -ne 'Call' -or
        $instructions[0].Operand.FullName -cne 'System.Boolean UnityEngine.Application::get_isPlaying()' -or
        $codes[1] -notin @('Brfalse', 'Brfalse_S') -or $instructions[1].Operand -ne $instructions[7] -or
        ($codes[2..8] -join ',') -cne 'Ldarg_0,Ldfld,Call,Ceq,Ret,Ldc_I4_0,Ret' -or
        $instructions[3].Operand.FullName -cne 'System.Int32 GreedLast.GreedLastApp::screenInputTransitionFrame' -or
        $instructions[4].Operand.FullName -cne 'System.Int32 UnityEngine.Time::get_frameCount()') {
        throw 'Screen transition policy must compare its captured engine frame only during Play mode.'
    }
}

function Assert-ScreenFrameGate {
    param($Method)
    $instructions = @($Method.Body.Instructions)
    $gates = @($instructions | Where-Object { $_.OpCode.Code.ToString() -eq 'Call' -and
        $_.Operand.FullName -ceq 'System.Boolean GreedLast.GreedLastApp::get_HasUnpresentedScreenTransition()' })
    if ($gates.Count -ne 1) { throw ('Screen frame gate missing or repeated: ' + $Method.Name) }
    $index = [Array]::IndexOf($instructions, $gates[0])
    $branch = $instructions[$index + 1]
    if ($Method.ReturnType.FullName -eq 'System.Boolean') {
        $target = [Array]::IndexOf($instructions, $branch.Operand)
        if ($branch.OpCode.Code.ToString() -notin @('Brtrue', 'Brtrue_S') -or $target -lt 0 -or
            $instructions[$target].OpCode.Code.ToString() -ne 'Ldc_I4_1' -or
            $instructions[$target + 1].OpCode.Code.ToString() -ne 'Ret') {
            throw ('An unseen screen keyboard command must be consumed without action: ' + $Method.Name)
        }
    }
    elseif ($branch.OpCode.Code.ToString() -notin @('Brfalse', 'Brfalse_S') -or
        $instructions[$index + 2].OpCode.Code.ToString() -ne 'Ret') {
        throw ('An unseen screen lane command must return before selection: ' + $Method.Name)
    }
}

function Assert-RunInputRoutes {
    param($Methods)
    # Accept the previous entry point when checking a verified release baseline.
    $upHandler = if (@($Methods | Where-Object Name -CEQ 'HandleUpArrowInput').Count) {
        'HandleUpArrowInput'
    } else { 'HandleKeyboardJumpInput' }
    $routes = [ordered]@{
        HandleRunChannelInput = 'Ldarg_0,Ldarg_1,Ldc_I4_0,Call,Ret'
    }
    $routes[$upHandler] = 'Ldarg_0,Ldc_I4_2,Ldc_I4_1,Call,Ret'
    foreach ($name in $routes.Keys) {
        $method = @($Methods | Where-Object Name -CEQ $name)
        if ($method.Count -ne 1) { throw "Run input route missing: $name" }
        $instructions = @($method[0].Body.Instructions)
        $codes = @($instructions | ForEach-Object { $_.OpCode.Code.ToString() })
        if (($codes -join ',') -cne $routes[$name] -or
            ($instructions | Where-Object { $_.OpCode.Code.ToString() -eq 'Call' }).Operand.FullName -cne
                'System.Void GreedLast.GreedLastApp::HandleRunInput(GreedLast.GreedLastRunChannel,System.Boolean)') {
            throw "Run input must enter the common guarded command: $name"
        }
    }

    $keyboard = @($Methods | Where-Object Name -CEQ 'TryHandleLaneKeyboardInput')
    if ($keyboard.Count -ne 1) { throw 'Live keyboard routing missing.' }
    $upTarget = "System.Void GreedLast.GreedLastApp::$upHandler()"
    $frameRouter = @($Methods | Where-Object { $_.Name -ceq 'TryHandleLaneKeyboardFrame' -and $_.Parameters.Count -eq 5 })
    $keyboardTarget = if ($frameRouter.Count -eq 1) { $frameRouter[0].FullName } else { $upTarget }
    $instructions = @($keyboard[0].Body.Instructions)
    $upKeys = @(for ($i = 1; $i -lt $instructions.Count; $i++) {
        if ($instructions[$i].OpCode.Code.ToString() -eq 'Call' -and
            $instructions[$i].Operand.FullName -ceq 'System.Boolean UnityEngine.Input::GetKeyDown(UnityEngine.KeyCode)' -and
            $instructions[$i - 1].Operand -eq 273) { $instructions[$i] }
    })
    $upCalls = @($instructions | Where-Object { $_.OpCode.Code.ToString() -eq 'Call' -and
        $_.Operand.FullName -ceq $keyboardTarget })
    if ($upKeys.Count -ne 1 -or $upCalls.Count -ne 1 -or
        [Array]::IndexOf($instructions, $upKeys[0]) -ge [Array]::IndexOf($instructions, $upCalls[0])) {
        throw 'The live Up Arrow check must lead to the guarded center input.'
    }
    if ($frameRouter.Count -eq 1) {
        $frameInstructions = @($frameRouter[0].Body.Instructions)
        $calls = @($frameInstructions | Where-Object { $_.OpCode.Code.ToString() -eq 'Call' })
        $upGate = @($calls | Where-Object { $_.Operand.FullName -ceq 'System.Boolean GreedLast.GreedLastApp::CanUseUpArrowForRun()' })
        $upCommand = @($calls | Where-Object { $_.Operand.FullName -ceq $upTarget })
        if ($upGate.Count -ne 1 -or $upCommand.Count -ne 1 -or
            [Array]::IndexOf($frameInstructions, $upGate[0]) -ge [Array]::IndexOf($frameInstructions, $upCommand[0])) {
            throw 'The keyboard frame router must check gameplay state before requesting the center input.'
        }
    }
}

function Assert-MenuWheelFrameGuard {
    param($Methods)
    $scroll = @($Methods | Where-Object { $_.Name -ceq 'OnScroll' })
    $cancel = @($Methods | Where-Object { $_.Name -ceq 'CancelPendingGestures' })
    $disable = @($Methods | Where-Object { $_.Name -ceq 'OnDisable' })
    if ($scroll.Count -ne 1 -or $cancel.Count -ne 1 -or $disable.Count -ne 1 -or
        !$scroll[0].IsVirtual -or $scroll[0].IsStatic -or $scroll[0].ReturnType.FullName -cne 'System.Void' -or
        $scroll[0].Parameters.Count -ne 1 -or
        $scroll[0].Parameters[0].ParameterType.FullName -cne 'UnityEngine.EventSystems.PointerEventData') {
        throw 'Menu wheel frame guard surface missing or changed.'
    }
    $i = @($scroll[0].Body.Instructions)
    $codes = @($i | ForEach-Object { $_.OpCode.Code.ToString() })
    if ($i.Count -ne 11 -or $codes[0] -cne 'Call' -or
        $i[0].Operand.FullName -cne 'System.Boolean UnityEngine.Application::get_isPlaying()' -or
        $codes[1] -notin @('Brfalse','Brfalse_S') -or $i[1].Operand -ne $i[7] -or
        ($codes[2..4] -join ',') -cne 'Ldarg_0,Ldfld,Call' -or
        $i[3].Operand.FullName -cne 'System.Int32 GreedLast.GreedLastMenuScrollRect::canceledFrame' -or
        $i[4].Operand.FullName -cne 'System.Int32 UnityEngine.Time::get_frameCount()' -or
        $codes[5] -notin @('Bne_Un','Bne_Un_S') -or $i[5].Operand -ne $i[7] -or
        ($codes[6..10] -join ',') -cne 'Ret,Ldarg_0,Ldarg_1,Call,Ret' -or
        $i[9].Operand.FullName -cne 'System.Void UnityEngine.UI.ScrollRect::OnScroll(UnityEngine.EventSystems.PointerEventData)') {
        throw 'Menu wheel frame guard must reject only the canceled Play frame and otherwise call native scrolling.'
    }
    $c = @($cancel[0].Body.Instructions)
    if ($c.Count -lt 6 -or $c[0].OpCode.Code.ToString() -cne 'Call' -or
        $c[0].Operand.FullName -cne 'System.Boolean UnityEngine.Application::get_isPlaying()' -or
        $c[1].OpCode.Code.ToString() -notin @('Brfalse','Brfalse_S') -or $c[1].Operand -ne $c[5] -or
        $c[2].OpCode.Code.ToString() -cne 'Ldarg_0' -or $c[3].OpCode.Code.ToString() -cne 'Call' -or
        $c[3].Operand.FullName -cne 'System.Int32 UnityEngine.Time::get_frameCount()' -or
        $c[4].OpCode.Code.ToString() -cne 'Stfld' -or $c[4].Operand.FullName -cne $i[3].Operand.FullName) {
        throw 'Menu wheel cancellation must capture the engine frame in the same field only during Play.'
    }
    $d = @($disable[0].Body.Instructions)
    if ((($d | ForEach-Object { $_.OpCode.Code.ToString() }) -join ',') -cne 'Ldarg_0,Call,Ldarg_0,Call,Ret' -or
        $d[1].Operand.FullName -cne 'System.Void GreedLast.GreedLastMenuScrollRect::CancelPendingGestures()' -or
        $d[3].Operand.FullName -cne 'System.Void UnityEngine.UI.ScrollRect::OnDisable()') {
        throw 'Menu wheel disabling must cancel its frame before native cleanup.'
    }
}

function Assert-ScreenHandlerLifetime {
    param($Methods)
    foreach ($name in @('Awake', 'OnDestroy', 'HandlePresentationReleased')) {
        $method = @($Methods | Where-Object { $_.Name -ceq $name })
        if ($method.Count -ne 1) { throw 'Screen handler lifetime method missing.' }
        $instructions = @($method[0].Body.Instructions)
        $event = if ($name -eq 'Awake') { 'add_StateChanged' } else { 'remove_StateChanged' }
        if (@($instructions | Where-Object { $_.OpCode.Code.ToString() -eq 'Ldftn' -and
            $_.Operand.FullName -ceq 'System.Void GreedLast.GreedLastApp::HandleScreenStateChanged(GreedLast.GreedLastStateSnapshot)' }).Count -ne 1 -or
            @($instructions | Where-Object { $_.OpCode.Code.ToString() -in @('Call', 'Callvirt') -and
                $_.Operand.DeclaringType.FullName -ceq 'GreedLast.GreedLastStateMachine' -and $_.Operand.Name -ceq $event }).Count -ne 1) {
            throw ('Screen handler must be connected/released by its app: ' + $name)
        }
    }
    $handler = @($Methods | Where-Object { $_.Name -ceq 'HandleScreenStateChanged' })
    if ($handler.Count -ne 1) { throw 'Screen publication handler missing.' }
    $instructions = @($handler[0].Body.Instructions)
    $stores = @($instructions | Where-Object { $_.OpCode.Code.ToString() -eq 'Stfld' -and
        $_.Operand.FullName -ceq 'System.Int32 GreedLast.GreedLastApp::screenInputTransitionFrame' })
    $renders = @($instructions | Where-Object { $_.OpCode.Code.ToString() -in @('Call', 'Callvirt') -and
        $_.Operand.FullName -ceq 'System.Void GreedLast.GreedLastRuntimeUi::Render(GreedLast.GreedLastStateSnapshot)' })
    if ($stores.Count -ne 1 -or $renders.Count -ne 1 -or $stores[0].Offset -ge $renders[0].Offset -or
        $stores[0].Previous.OpCode.Code.ToString() -ne 'Call' -or
        $stores[0].Previous.Operand.FullName -cne 'System.Int32 UnityEngine.Time::get_frameCount()') {
        throw 'Screen publication must capture the current frame before rendering the new view.'
    }
}

function Assert-SaveResolutionGuards {
    param($Method, [string]$MutationName)
    $instructions = @($Method.Body.Instructions)
    $mutationSignature = 'System.String GreedLast.GreedLastMockBackend::' + $MutationName + '()'
    $mutations = @($instructions | Where-Object {
        $_.OpCode.Code.ToString() -in @('Call', 'Callvirt') -and $_.Operand.FullName -ceq $mutationSignature
    })
    if ($mutations.Count -ne 2 -or $Method.Body.ExceptionHandlers.Count -ne 0) {
        throw ('Save resolution mutation paths changed; update the explicit IL contract: ' + $Method.Name)
    }
    foreach ($mutation in $mutations) {
        $end = [Array]::IndexOf($instructions, $mutation)
        if ($end -lt 5) { throw ('Save resolution input cancellation missing: ' + $Method.Name) }
        $block = @($instructions[($end - 5)..$end])
        $codes = @($block | ForEach-Object { $_.OpCode.Code.ToString() })
        if (($codes -join ',') -cne 'Ldarg_0,Ldfld,Callvirt,Ldarg_0,Ldfld,Callvirt' -or
            $block[1].Operand.FullName -cne 'GreedLast.GreedLastRuntimeUi GreedLast.GreedLastApp::runtimeUi' -or
            $block[2].Operand.FullName -cne 'System.Void GreedLast.GreedLastRuntimeUi::CancelPendingUiInput()' -or
            $block[4].Operand.FullName -cne 'GreedLast.GreedLastMockBackend GreedLast.GreedLastApp::backend') {
            throw ('Save resolution must cancel its own UI input immediately before mutation: ' + $Method.Name)
        }
        # Reject a branch into the guarded block that could skip cancellation.
        foreach ($instruction in $instructions) {
            $operandType = $instruction.OpCode.OperandType.ToString()
            if ($operandType -notin @('InlineBrTarget', 'ShortInlineBrTarget', 'InlineSwitch')) { continue }
            foreach ($target in @($instruction.Operand)) {
                if ($target.Offset -gt $block[0].Offset -and $target.Offset -le $mutation.Offset) {
                    throw ('Save resolution branch bypasses input cancellation: ' + $Method.Name)
                }
            }
        }
    }
}

$project = (Resolve-Path -LiteralPath $ProjectPath).Path
$root = if ($BuildPath) { (Resolve-Path -LiteralPath $BuildPath).Path }
    else { Join-Path $project 'Builds\GreedLastPrototype' }
$infoPath = Join-Path $root 'VerifiedBuildInfo.json'
$info = Get-Content -LiteralPath $infoPath -Raw | ConvertFrom-Json
$versionLine = Get-Content -LiteralPath (Join-Path $project 'ProjectSettings\ProjectVersion.txt') | Where-Object { $_ -match '^m_EditorVersion: ' }
if (@($versionLine).Count -ne 1) { throw 'Project editor version is ambiguous.' }
$version = $versionLine.Substring('m_EditorVersion: '.Length).Trim()
if ($info.unityVersion -ne $version -or $info.target -ne 'StandaloneWindows64' -or $info.smokePassed -isnot [bool] -or !$info.smokePassed -or $info.developmentBuild -isnot [bool] -or $info.developmentBuild) {
    throw 'Metadata does not identify a smoke-tested nondevelopment Windows build for this project.'
}
$verifiedAt = if ($info.verifiedAtUtc -is [DateTime] -or $info.verifiedAtUtc -is [DateTimeOffset]) {
    [DateTimeOffset]$info.verifiedAtUtc
}
else { [DateTimeOffset]::Parse([string]$info.verifiedAtUtc, [Globalization.CultureInfo]::InvariantCulture) }
if ($verifiedAt -gt [DateTimeOffset]::UtcNow.AddMinutes(5)) { throw 'Build metadata is dated in the future.' }
$files = @(
    @{ Path = 'GreedLastPrototype.exe'; PathField = 'executablePath'; HashField = 'executableSha256' },
    @{ Path = 'GreedLastPrototype_Data/Managed/Assembly-CSharp.dll'; PathField = 'runtimeAssemblyPath'; HashField = 'runtimeAssemblySha256' },
    @{ Path = 'NotoSansKR-OFL.txt'; PathField = 'bundledFontLicensePath'; HashField = 'bundledFontLicenseSha256' },
    @{ Path = 'NotoSansSymbols2-OFL.txt'; PathField = 'bundledSymbolFontLicensePath'; HashField = 'bundledSymbolFontLicenseSha256' },
    @{ Path = 'NotoSansKR-NOTICE.txt'; PathField = 'bundledFontNoticePath'; HashField = 'bundledFontNoticeSha256' }
)
foreach ($file in $files) {
    $expectedHash = [string]$info.($file.HashField)
    if ($info.($file.PathField) -cne $file.Path -or $expectedHash -notmatch '^[A-Fa-f0-9]{64}$') { throw 'Unexpected metadata file path or digest.' }
    if ((Get-FileHash -LiteralPath (Join-Path $root $file.Path) -Algorithm SHA256).Hash -ne $expectedHash) { throw ('Build digest mismatch: ' + $file.Path) }
}

if (!$UnityEditorPath) { $UnityEditorPath = Join-Path $env:ProgramFiles ('Unity\Hub\Editor\' + $version + '\Editor\Unity.exe') }
$cecil = Join-Path (Split-Path -Parent (Resolve-Path -LiteralPath $UnityEditorPath).Path) 'Data\Managed\Unity.Cecil.dll'
Add-Type -Path $cecil
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $root $info.runtimeAssemblyPath))
try {
    $types = @(Get-AllTypes $assembly.MainModule.Types)
    $editorRefs = @($assembly.MainModule.AssemblyReferences | Where-Object { $_.Name -like 'UnityEditor*' })
    $editorTypes = @($types | Where-Object { $_.Namespace -eq 'GreedLast.Editor' -or $_.FullName -match 'GreedLast\.Editor\.' })
    $inputFixtureTypes = @($types | Where-Object { $_.FullName -eq 'GreedLast.GreedLastPrototypeKeyboardInput' })
    $playerPersistenceFixtures = @($types | Where-Object { $_.FullName.StartsWith('GreedLast.PlayerChecks.', [StringComparison]::Ordinal) })
    if ($playerPersistenceFixtures.Count -ne 0) { throw 'The isolated player-persistence fixture must never ship in the user release.' }
    $resetApis = @($types.Methods | Where-Object { $_.Name -in @('CreatePersistenceTestBackendForEditor', 'ClearPersistedProgressForEditor', 'ResetPrototypeProgressForEditor') })
    $connectionMethods = @($types.Methods | Where-Object { $_.Name -eq 'ToggleOfflineForEditorCheck' })
    if ($editorRefs.Count -ne 0 -or $editorTypes.Count -ne 0 -or $inputFixtureTypes.Count -ne 0 -or $resetApis.Count -ne 0 -or $connectionMethods.Count -ne 2) { throw 'Unexpected release assembly surface.' }
    $policies = @($types.Methods | Where-Object { $_.DeclaringType.FullName -eq 'GreedLast.GreedLastDevToolPolicy' -and $_.Name -eq 'ShouldEnable' })
    $modeGetters = @($types.Methods | Where-Object { $_.DeclaringType.FullName -in @('GreedLast.GreedLastApp', 'GreedLast.GreedLastRuntimeUi') -and $_.Name -eq 'get_DevToolsEnabled' })
    if ($policies.Count -ne 1 -or $modeGetters.Count -ne 2) { throw 'Development policy/getter surface changed; update its explicit verification contract.' }
    Assert-DevToolPolicy $policies[0]
    foreach ($method in $modeGetters) { Assert-ModeGetter $method }
    foreach ($method in $connectionMethods) { Assert-ConnectionGuard $method }
    $snapshotNames = @('AddSampleSaveLoadoutForTest', 'AddSampleClearCandidateForTest', 'ConsumeSelectedSaveLoadoutUseForTest', 'AddGrowthPointsForTest', 'MaxGrowthForTest', 'ResetGrowthForTest')
    $snapshotTools = @($types.Methods | Where-Object { $_.DeclaringType.Name -eq 'GreedLastMockBackend' -and $_.Name -in $snapshotNames })
    $appNames = @('ToggleRunInvincible', 'RequestInfiniteTestStop', 'RequestFocusMaxForTest', 'RequestThreatUpForTest', 'RequestThreatDownForTest', 'RequestRunDevShortcut', 'TryHandleRotationKeyboardInput')
    $appTools = @($types.Methods | Where-Object { $_.DeclaringType.Name -eq 'GreedLastApp' -and $_.Name -in $appNames })
    if ($snapshotTools.Count -ne 6 -or $appTools.Count -ne $appNames.Count) { throw 'Development tool surface changed; update its explicit verification contract.' }
    foreach ($method in $snapshotTools) { Assert-SnapshotToolGuard $method }
    foreach ($method in $appTools) {
        Assert-AppToolGuard $method -ReturnsHandled:($method.Name -ceq 'TryHandleRotationKeyboardInput')
    }
    $saveResolutions = @($types.Methods | Where-Object {
        $_.DeclaringType.FullName -eq 'GreedLast.GreedLastApp' -and $_.Name -in @('RequestRenameSaveLoadoutSlot', 'RequestDeleteSaveLoadoutSlot')
    })
    if ($saveResolutions.Count -ne 2) { throw 'Save resolution command surface changed.' }
    foreach ($method in $saveResolutions) {
        $mutationName = if ($method.Name -eq 'RequestRenameSaveLoadoutSlot') { 'RenameSelectedSaveLoadoutSlot' } else { 'DeleteSelectedSaveLoadoutSlot' }
        Assert-SaveResolutionGuards $method $mutationName
    }
    $freshTouchPolicies = @($types.Methods | Where-Object {
        $_.DeclaringType.FullName -eq 'GreedLast.GreedLastPointerInput' -and $_.Name -eq 'IsFreshPress'
    })
    if ($freshTouchPolicies.Count -ne 1) { throw 'Release fresh touch policy missing.' }
    Assert-FreshTouchPolicy $freshTouchPolicies[0]
    $freshTouchCallers = @($types.Methods | Where-Object {
        $_.HasBody -and @($_.Body.Instructions | Where-Object {
            $_.OpCode.Code.ToString() -eq 'Call' -and $_.Operand.FullName -ceq
                'System.Boolean GreedLast.GreedLastPointerInput::IsFreshPress(UnityEngine.EventSystems.PointerEventData)'
        }).Count -gt 0
    })
    if ($freshTouchCallers.Count -ne 4 -or @($freshTouchCallers | Where-Object {
        $_.DeclaringType.FullName -eq 'GreedLast.GreedLastCommandButton' -and $_.Name -eq 'OnPointerDown'
    }).Count -ne 1 -or @($freshTouchCallers | Where-Object {
        $_.DeclaringType.FullName.StartsWith('GreedLast.GreedLastRuntimeUi/') -and $_.Name -eq '<AddLanePointerDown>b__0'
    }).Count -ne 1 -or @($freshTouchCallers | Where-Object {
        $_.DeclaringType.FullName -ceq 'GreedLast.GreedLastMenuScrollRect' -and $_.Name -ceq 'OnPointerDown'
    }).Count -ne 1 -or @($freshTouchCallers | Where-Object {
        $_.DeclaringType.FullName -ceq 'GreedLast.GreedLastMenuScrollbar' -and $_.Name -ceq 'OnPointerDown'
    }).Count -ne 1) { throw 'Release fresh touch command/lane/menu callers changed.' }
    foreach ($method in $freshTouchCallers) { Assert-FreshTouchGate $method }
    $menuScrollMethods = @($types.Methods | Where-Object { $_.DeclaringType.FullName -ceq 'GreedLast.GreedLastMenuScrollRect' })
    Assert-MenuWheelFrameGuard $menuScrollMethods
    $appMethods = @($types.Methods | Where-Object { $_.DeclaringType.FullName -ceq 'GreedLast.GreedLastApp' })
    $screenPolicies = @($appMethods | Where-Object { $_.Name -ceq 'get_HasUnpresentedScreenTransition' })
    if ($screenPolicies.Count -ne 1) { throw 'Release screen transition policy missing; this is not the current input-protected build.' }
    Assert-ScreenFramePolicy $screenPolicies[0]
    # Persistence checks also use older verified executables as their release baseline.
    $runInputMethod = if (@($appMethods | Where-Object Name -CEQ 'HandleRunInput').Count) {
        'HandleRunInput'
    } else { 'HandleRunChannelInput' }
    $screenCallers = @($appMethods | Where-Object { $_.Name -in @('TryHandlePrimaryKeyboardCommand', 'TryHandlePauseOrBackKeyboardInput', $runInputMethod) })
    if ($screenCallers.Count -ne 3) { throw 'Screen transition command surface changed.' }
    foreach ($method in $screenCallers) { Assert-ScreenFrameGate $method }
    if ($runInputMethod -ceq 'HandleRunInput') { Assert-RunInputRoutes $appMethods }
    Assert-ScreenHandlerLifetime $appMethods
}
finally { $assembly.Dispose() }

$package = $null
if ($PackagePath) {
    $zipPath = (Resolve-Path -LiteralPath $PackagePath).Path
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        $names = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
        foreach ($entry in $archive.Entries) {
            $name = $entry.FullName.Replace('\', '/')
            if (!$names.Add($name) -or $name -match '^/|(^|/)\.\.?(/|$)|:' -or $name -match '(^|/)(Assets|Logs|Library|Docs|\.git)/|\.(cs|log)$') { throw ('Unexpected archive entry: ' + $name) }
        }
        foreach ($file in $files) {
            $entry = $archive.GetEntry($file.Path)
            if (!$entry) { throw ('Archive file missing: ' + $file.Path) }
            $stream = $entry.Open()
            try { $digest = Get-StreamHash $stream } finally { $stream.Dispose() }
            if ($digest -ne $info.($file.HashField)) { throw ('Archive digest mismatch: ' + $file.Path) }
        }
        $metadataEntry = $archive.GetEntry('VerifiedBuildInfo.json')
        if (!$metadataEntry -or !$archive.GetEntry('UnityPlayer.dll')) { throw 'Archive metadata or Unity runtime missing.' }
        $stream = $metadataEntry.Open()
        try { $metadataDigest = Get-StreamHash $stream } finally { $stream.Dispose() }
        if ($metadataDigest -ne (Get-FileHash -LiteralPath $infoPath -Algorithm SHA256).Hash) { throw 'Archive metadata belongs to a different build.' }
        $buildFiles = @(Get-ChildItem -LiteralPath $root -File -Recurse)
        $archiveFiles = @($archive.Entries | Where-Object { !$_.FullName.EndsWith('/') })
        if ($buildFiles.Count -ne $archiveFiles.Count) { throw 'Archive file count differs from the current build.' }
        foreach ($buildFile in $buildFiles) {
            $relative = $buildFile.FullName.Substring($root.Length + 1).Replace('\', '/')
            $entry = $archive.GetEntry($relative)
            if (!$entry -or $entry.Length -ne $buildFile.Length) { throw ('Archive dependency missing or truncated: ' + $relative) }
            $stream = $entry.Open()
            try { $digest = Get-StreamHash $stream } finally { $stream.Dispose() }
            if ($digest -ne (Get-FileHash -LiteralPath $buildFile.FullName -Algorithm SHA256).Hash) { throw ('Archive dependency digest mismatch: ' + $relative) }
        }
        $package = [ordered]@{ Path = $zipPath; Entries = $archive.Entries.Count; VerifiedFiles = $buildFiles.Count; Bytes = (Get-Item -LiteralPath $zipPath).Length; Sha256 = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash }
    }
    finally { $archive.Dispose() }
}

[ordered]@{
    VerifiedAtUtc = $verifiedAt.ToUniversalTime().ToString('O')
    UnityVersion = $version
    VerifiedFileDigests = $files.Count
    RuntimeAssemblySha256 = $info.runtimeAssemblySha256
    EditorReferences = $editorRefs.Count
    EditorTestTypes = $editorTypes.Count
    InputFixtureTypes = $inputFixtureTypes.Count
    PlayerPersistenceFixtureTypes = $playerPersistenceFixtures.Count
    EditorResetApis = $resetApis.Count
    VerifiedDevelopmentPolicies = $policies.Count
    VerifiedDevelopmentModeGetters = $modeGetters.Count
    GuardedDevelopmentConnections = $connectionMethods.Count
    GuardedDevelopmentSnapshotTools = $snapshotTools.Count
    GuardedDevelopmentRunCommands = $appTools.Count
    GuardedSaveConfirmationMutations = $saveResolutions.Count * 2
    FreshTouchPolicies = $freshTouchPolicies.Count
    GuardedFreshTouchCallers = $freshTouchCallers.Count
    MenuWheelFrameGuards = 1
    ScreenFramePolicies = $screenPolicies.Count
    GuardedScreenFrameCallers = $screenCallers.Count
    ScreenHandlerLifetimeMethods = 3
    Package = $package
    Scope = 'Read-only artifact/IL checks. Does not run the player, modify progress, upload files or measure hardware performance.'
} | ConvertTo-Json -Depth 4

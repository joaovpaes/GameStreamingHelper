# E48e (P2, ADR 0045): the PC comes back after the app dies in the middle of a stream, on the CI runner.
# Replaces the manual scripts pr-9b-bandeja-2 (passo 2), m25-tratador-global (passos 2 a 5) and the last step of
# adr0019-pr-i2-pausa-admin-1 (passo 3); the administrator game itself goes through GamePauseServiceTests.
#   1. Killed: the app (--ui-test --ui-test-stop hold) leaves a stream on and the fake game frozen, and is killed
#      like the Task Manager does. The game stays frozen and both records stay on disk; the app opened again
#      undoes the session and lets the game go by itself.
#   2. Fatal: the app (--ui-test --ui-test-stop fatal) throws on a thread of its own with the game frozen. Before
#      it dies it lets the game go and undoes the session ([9003] then [9005]); the next start finds nothing stuck.
#   3. Exit (E48f): the app (--ui-test --ui-test-stop exit) leaves through the tray's Exit with the overlay open
#      and the game frozen; the closing app lets the game go (adr0019-pr-i1-pausa-2 passo 5; q3 passo 3).
#   4. Rescue mode (E13, ADR 0027): the app stops answering (all of its threads suspended) with a stream on and the
#      game frozen. "--rescue" ends it, lets the game go, undoes the session and opens the app again. In another stream,
#      "--rescue --from-playnite" makes a healthy app leave by itself and does not close Playnite.
#   5. The same from Moonlight, only with -GateExe (the published gate) and alone: the gate opens the rescue mode outside
#      the group of the stream, as Sunshine's, so ending the stream in the middle does not cut it short.
#   6. The item of Playnite's menu (E13f): the file of the extension opens the rescue mode, with the switch on.
# The stream asks for nothing (a profile that leaves the screen alone): the runner's display is never touched.
# It writes under %LOCALAPPDATA%\GameStreamingHelper: only run it on a disposable machine (the CI runner).
param(
    [string]$AppExe,
    [string]$GameExe,
    [string]$GateExe,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
if (-not $env:CI -and -not $Force) { throw 'Only on the CI runner (it writes the app data). Use -Force on a throwaway machine.' }

$data = Join-Path $env:LOCALAPPDATA 'GameStreamingHelper'
$appLog = Join-Path $data 'logs\app.log'
$result = Join-Path $data 'diagnosticos\ui-test.json'
$snapshot = Join-Path $data 'state\current-session.json'
$paused = Join-Path $data 'state\paused.json'
$settings = Join-Path $data 'settings.json'
$request = Join-Path $data 'playnite-rescue.json'
$settingsBefore = $false
$gameName = [System.IO.Path]::GetFileNameWithoutExtension($GameExe)

function Assert-That([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
    Write-Host "ok: $Message"
}

function Wait-Until([scriptblock]$Condition, [int]$Seconds) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) {
        if (& $Condition) { return $true }
        Start-Sleep -Milliseconds 250
    }
    return [bool](& $Condition)
}

# The log of this run only: everything after the line count taken before the app started.
function Get-NewLog([int]$From) {
    if (-not (Test-Path $appLog)) { return @() }
    @(Get-Content $appLog | Select-Object -Skip $From)
}

function Get-LogLength { if (Test-Path $appLog) { @(Get-Content $appLog).Count } else { 0 } }

function Get-Game { @(Get-Process $gameName -ErrorAction SilentlyContinue) | Select-Object -First 1 }

# Frozen means every thread waits because it was suspended (the same check the app's own scenario makes).
function Test-Frozen($Process) {
    $Process.Refresh()
    $threads = @($Process.Threads)
    $threads.Count -gt 0 -and @($threads | Where-Object { $_.ThreadState -ne 'Wait' -or $_.WaitReason -ne 'Suspended' }).Count -eq 0
}

function Test-Running($Process) {
    $Process.Refresh()
    @($Process.Threads | Where-Object { $_.ThreadState -eq 'Wait' -and $_.WaitReason -eq 'Suspended' }).Count -eq 0
}

Add-Type -Namespace RescueSmoke -Name ErrorMode -MemberDefinition @'
[DllImport("kernel32.dll")] public static extern uint GetErrorMode();
[DllImport("kernel32.dll")] public static extern uint SetErrorMode(uint mode);
'@

# Starts the app on the scenario and waits until it says the game is frozen and the stream is on.
function Start-FrozenStream([string]$Stop) {
    Remove-Item $result -ErrorAction SilentlyContinue
    # D-CI-FATAL-NAO-SAI-20S: Windows' error report (WerFault) holds a program that went down, on the runner for up to 41 s, with the PC
    # already put back. What is measured here is the app, so it is born without the report: it inherits that from this script, and
    # only when opened straight from it (Start-Process goes through the shell, which gives a new program the default). The
    # "Disabled" value of the registry does not keep WerFault from running.
    $null = [RescueSmoke.ErrorMode]::SetErrorMode([RescueSmoke.ErrorMode]::GetErrorMode() -bor 2) # SEM_NOGPFAULTERRORBOX
    $info = [System.Diagnostics.ProcessStartInfo]::new($AppExe, "--minimized --ui-test `"$GameExe`" --ui-test-stop $Stop")
    $info.UseShellExecute = $false
    $app = [System.Diagnostics.Process]::Start($info)
    $null = $app.Handle
    Assert-That (Wait-Until { Test-Path $result } 60) "the app ($Stop) wrote its scenario result"
    $json = Get-Content $result -Raw
    Write-Host $json
    Assert-That (($json | ConvertFrom-Json).passed) "the app ($Stop) left the stream on and the game frozen"
    $app
}

# Stops every thread of a program, as a hang would: it is there and answers nothing.
function Suspend-All($Process) {
    if (-not ('RescueSmoke.Native' -as [type])) {
        Add-Type -Namespace RescueSmoke -Name Native -MemberDefinition '[DllImport("ntdll.dll")] public static extern int NtSuspendProcess(IntPtr process);'
    }
    if ([RescueSmoke.Native]::NtSuspendProcess($Process.Handle) -ne 0) { throw 'could not suspend the app' }
}

# Runs the rescue mode to its end, with no screen, and returns the app it left open.
function Invoke-Rescue([int]$OldId, [string[]]$More = @()) {
    $rescue = Start-Process $AppExe -ArgumentList (@('--rescue', '--no-screen') + $More) -PassThru
    $null = $rescue.Handle
    Assert-That ($rescue.WaitForExit(90000)) 'rescue: it ended by itself'
    Assert-That ($rescue.ExitCode -eq 0) "rescue: nothing failed ($($rescue.ExitCode))"
    Assert-That ($null -eq (Get-Process -Id $OldId -ErrorAction SilentlyContinue)) 'rescue: the app that was open is gone'
    $open = @(Get-Process GameStreamingHelper -ErrorAction SilentlyContinue)
    Assert-That ($open.Count -eq 1) "rescue: one app is open again ($($open.Count))"
    Assert-That (Test-Path '\\.\pipe\GameStreamingHelper.v1') 'rescue: the new app is listening'
    $open[0]
}

# Opens the gate inside a group that allows what Sunshine's allows. Returns the group and the first program in it.
function Start-GateInStream([string]$Arguments) {
    Add-Type -Namespace RescueSmoke -Name Job -MemberDefinition @'
[DllImport("kernel32.dll")] public static extern IntPtr CreateJobObjectW(IntPtr attributes, IntPtr name);
[DllImport("kernel32.dll")] public static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
[DllImport("kernel32.dll")] public static extern bool SetInformationJobObject(IntPtr job, int kind, byte[] information, int length);
[DllImport("kernel32.dll")] public static extern bool TerminateJobObject(IntPtr job, uint exitCode);
'@
    $job = [RescueSmoke.Job]::CreateJobObjectW([IntPtr]::Zero, [IntPtr]::Zero)
    # JOBOBJECT_EXTENDED_LIMIT_INFORMATION with JOB_OBJECT_LIMIT_BREAKAWAY_OK, as in Sunshine's misc.cpp.
    $limits = [byte[]]::new(144)
    [BitConverter]::GetBytes([uint32]0x800).CopyTo($limits, 16)
    Assert-That ([RescueSmoke.Job]::SetInformationJobObject($job, 9, $limits, $limits.Length)) 'the group lets a program out'
    # It waits 2 s, to be in the group before it opens the gate.
    $opener = Join-Path ([IO.Path]::GetTempPath()) 'rescue-stream.cmd'
    Set-Content $opener "@ping -n 3 127.0.0.1 >nul`r`n@`"$GateExe`" $Arguments`r`n@ping -n 120 127.0.0.1 >nul" -Encoding ascii
    $cmd = Start-Process cmd.exe -ArgumentList "/c `"$opener`"" -PassThru -WindowStyle Hidden
    Assert-That ([RescueSmoke.Job]::AssignProcessToJobObject($job, $cmd.Handle)) 'the group of the stream is ready'
    $job, $cmd
}

# The process that shows the screen of the rescue mode, by its title in both languages.
function Get-RescueScreen {
    Get-Process GameStreamingHelper -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -match 'Rescue mode|Modo resgate' } | Select-Object -First 1
}

function Stop-Leftovers {
    Get-Process GameStreamingHelper, $gameName -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item $snapshot, $paused -ErrorAction SilentlyContinue
}

# Opens the app the normal way and waits for its pipe, the sign that the startup recovery is over.
function Start-AppNormally {
    $app = Start-Process $AppExe -ArgumentList '--minimized' -PassThru
    $null = $app.Handle
    $open = Wait-Until { Test-Path '\\.\pipe\GameStreamingHelper.v1' } 40
    Assert-That $open 'the app opened again and is listening'
    $app
}

Stop-Leftovers
try {
    if ($GateExe) {
        # --- 5. Rescue mode through the gate: the stream ends in the middle of it ------------------------------
        $app = Start-FrozenStream 'hold'
        $game = Get-Game
        Suspend-All $app
        $before = Get-LogLength
        $job, $cmd = Start-GateInStream '--rescue'
        Assert-That (Wait-Until { @(Get-NewLog $before | Where-Object { $_ -match 'the rescue mode is open \(Opened\)' }).Count -eq 1 } 20) 'gate: the rescue mode was born outside the stream'
        Assert-That (Wait-Until { $null -ne (Get-RescueScreen) } 20) 'gate: the screen of the rescue mode is there'
        Assert-That ([RescueSmoke.Job]::TerminateJobObject($job, 0)) 'gate: the stream ended'
        Assert-That (Wait-Until { $null -eq (Get-Process GameStreamingHelper.LaunchWait -ErrorAction SilentlyContinue) } 10) 'gate: it went away with the stream'
        Assert-That ($null -ne (Get-Process -Id $app.Id -ErrorAction SilentlyContinue)) 'gate: the stuck app was still open then'
        Assert-That (Wait-Until { Test-Path '\\.\pipe\GameStreamingHelper.v1' } 60) 'gate: the rescue mode went on to the end'
        Assert-That ($null -eq (Get-Process -Id $app.Id -ErrorAction SilentlyContinue)) 'gate: the stuck app is gone'
        Assert-That (Test-Running $game) 'gate: the game runs again'
        Assert-That (-not (Test-Path $snapshot)) 'gate: the session was undone (no snapshot left)'
        Assert-That (Wait-Until { @(Get-Process GameStreamingHelper).Count -eq 1 } 20) 'gate: only the new app stays open'

        # And with nothing in the way: the stream lasts until the person leaves the screen.
        $before = Get-LogLength
        $gate = Start-Process $GateExe -ArgumentList '--rescue' -PassThru
        $null = $gate.Handle
        Assert-That (Wait-Until { @(Get-NewLog $before | Where-Object { $_ -match 'App: Done \(Open\)' }).Count -eq 1 } 60) 'gate: the PC is back'
        Assert-That (-not $gate.WaitForExit(2000)) 'gate: it waits for the person'
        Assert-That ((Get-RescueScreen).CloseMainWindow()) 'gate: the screen was closed'
        Assert-That ($gate.WaitForExit(20000) -and $gate.ExitCode -eq 0) 'gate: it leaves with the rescue mode, and exits 0'
        Assert-That (Test-Path '\\.\pipe\GameStreamingHelper.v1') 'gate: the app is open again'
        return
    }

    # --- 1. Killed in the middle of a stream (pr-9b-bandeja-2 passo 2; i2-pausa-admin-1 passo 3) ----------
    $before = Get-LogLength
    $app = Start-FrozenStream 'hold'
    $game = Get-Game
    Assert-That ($null -ne $game) 'the fake game is running'
    Stop-Process -Id $app.Id -Force
    $app.WaitForExit()
    Start-Sleep -Seconds 1
    Assert-That (Test-Frozen $game) 'killed: the game is still frozen (nobody let it go)'
    Assert-That (Test-Path $snapshot) 'killed: the session snapshot is still on disk'
    Assert-That (Test-Path $paused) 'killed: the paused game record is still on disk'

    $before = Get-LogLength
    $app = Start-AppNormally
    Assert-That (Wait-Until { Test-Running $game } 10) 'reopened: the game runs again'
    Assert-That (Wait-Until { -not (Test-Path $paused) } 10) 'reopened: the paused game record is gone'
    Assert-That (Wait-Until { -not (Test-Path $snapshot) } 10) 'reopened: the session snapshot is gone'
    Assert-That (Wait-Until { @(Get-NewLog $before | Where-Object { $_ -match 'restore start:' }).Count -gt 0 } 10) "reopened: the log has 'restore start:'"
    Stop-Process -Id $app.Id -Force
    $app.WaitForExit()
    Stop-Leftovers

    # --- 2. Fatal error in the middle of a stream (m25 passos 3 e 4) ---------------------------------
    $before = Get-LogLength
    $app = Start-FrozenStream 'fatal'
    $game = Get-Game
    Assert-That ($null -ne $game) 'the fake game is running'
    $exitWatch = [System.Diagnostics.Stopwatch]::StartNew()
    $wentDown = $app.WaitForExit(20000)
    if (-not $wentDown) {
        # D-CI-FATAL-NAO-SAI-20S: the log said the PC was put back, yet the process stayed. Say what holds it
        # and how long it really takes, so the next failure explains itself (the limit stays at 20 s).
        $app.Refresh()
        $others = @(Get-Process WerFault, WerFaultSecure, dotnet -ErrorAction SilentlyContinue | ForEach-Object { "$($_.ProcessName)#$($_.Id)" })
        Write-Host "fatal: still alive after 20 s; threads=$($app.Threads.Count); responding=$($app.Responding); others=[$($others -join ', ')]"
        $late = $app.WaitForExit(60000)
        Write-Host "fatal: left after $([int]$exitWatch.Elapsed.TotalSeconds) s (late exit: $late)"
    }
    else {
        Write-Host "fatal: left after $([int]$exitWatch.Elapsed.TotalSeconds) s"
    }
    Assert-That $wentDown 'fatal: the app went down within 20 s'
    Assert-That ($app.ExitCode -ne 0) "fatal: the app exited with an error code ($($app.ExitCode))"
    Assert-That (Test-Running $game) 'fatal: the game runs again'
    Assert-That (-not (Test-Path $snapshot)) 'fatal: the session was undone (no snapshot left)'
    Assert-That (-not (Test-Path $paused)) 'fatal: no paused game record left'
    $lines = Get-NewLog $before
    $fatalAt = [array]::FindIndex([string[]]$lines, [Predicate[string]] { param($l) $l -match '\[9003\]' })
    $doneAt = [array]::FindIndex([string[]]$lines, [Predicate[string]] { param($l) $l -match '\[9005\]' })
    Assert-That ($fatalAt -ge 0 -and $doneAt -gt $fatalAt) 'fatal: the log has [9003] and then [9005]'

    # m25 passo 4: the next start finds nothing stuck and the channel answers.
    $before = Get-LogLength
    $app = Start-AppNormally
    Assert-That (Wait-Until { @(Get-NewLog $before | Where-Object { $_ -match 'restore: no snapshot on disk' }).Count -gt 0 } 10) 'after the fatal error: the next start has nothing to undo'
    $log = Get-NewLog $before
    Assert-That (@($log | Where-Object { $_ -match 'restore start:' }).Count -eq 0) 'after the fatal error: no session was left stuck'
    Stop-Process -Id $app.Id -Force
    $app.WaitForExit()
    Stop-Leftovers

    # --- 3. Exit from the tray with the game frozen (i1-pausa-2 passo 5; q3-congelar-playnite passo 3) ----
    $before = Get-LogLength
    $app = Start-FrozenStream 'exit'
    $game = Get-Game
    Assert-That ($null -ne $game) 'the fake game is running'
    Assert-That ($app.WaitForExit(20000)) 'exit: the app closed within 20 s'
    Assert-That ($app.ExitCode -eq 0) "exit: the app closed clean ($($app.ExitCode))"
    Assert-That (Test-Running $game) 'exit: the game runs again'
    Assert-That (-not (Test-Path $paused)) 'exit: no paused game record left'
    $resumed = @(Get-NewLog $before | Where-Object { $_ -match "resumed '$([regex]::Escape($gameName))'" })
    Assert-That ($resumed.Count -gt 0) "exit: the log has 'resumed '<game>''"
    Stop-Leftovers

    # --- 4. Rescue mode (E13): the app is stuck in the middle of a stream -----------------------------------
    $before = Get-LogLength
    $app = Start-FrozenStream 'hold'
    $game = Get-Game
    Assert-That ($null -ne $game) 'the fake game is running'
    Suspend-All $app
    $app = Invoke-Rescue $app.Id
    Assert-That (Test-Running $game) 'rescue: the game runs again'
    Assert-That (-not (Test-Path $paused)) 'rescue: no paused game record left'
    Assert-That (-not (Test-Path $snapshot)) 'rescue: the session was undone (no snapshot left)'
    [string[]]$lines = Get-NewLog $before
    Assert-That (@($lines | Where-Object { $_ -match 'TakeOver: Done \(Ended\)' }).Count -eq 1) 'rescue: the stuck app had to be ended'
    $resumedAt = [array]::FindIndex($lines, [Predicate[string]] { param($l) $l -match 'found paused when the app started' })
    $restoredAt = [array]::FindIndex($lines, [Predicate[string]] { param($l) $l -match 'restore start:' })
    Assert-That ($resumedAt -ge 0 -and $restoredAt -gt $resumedAt) 'rescue: the game was let go before the PC went back'

    # From Playnite's menu (E13f), in a stream and with a healthy app: Playnite, which the session would close, stays open.
    Stop-Leftovers
    $app = Start-FrozenStream 'hold'
    $before = Get-LogLength
    $null = Invoke-Rescue $app.Id '--from-playnite'
    $lines = Get-NewLog $before
    Assert-That (@($lines | Where-Object { $_ -match 'TakeOver: Done \(Left\)' }).Count -eq 1) 'rescue: a healthy app left by itself'
    Assert-That (@($lines | Where-Object { $_ -match 'restore start:.*leaving: \[launcher, silent-launchers\]' }).Count -eq 1) 'rescue: Playnite was left alone'
    Assert-That (-not (Test-Path $snapshot)) 'rescue: the session was undone all the same'
    Stop-Leftovers

    # --- 6. The item of Playnite's menu opens it, with the switch on (E13f) ----------------------------------
    $settingsBefore = if (Test-Path $settings) { Get-Content $settings -Raw -Encoding utf8 } else { $null }
    '{ "schemaVersion": 3, "features": { "flags": { "app.rescue": true } } }' | Set-Content $settings -Encoding utf8
    $app = Start-AppNormally
    $before = Get-LogLength
    # Written elsewhere and put in place at once, as the extension does.
    Set-Content "$request.tmp" ('{"schemaVersion":1,"at":"' + (Get-Date).ToUniversalTime().ToString('o') + '"}') -Encoding ascii
    Move-Item "$request.tmp" $request -Force
    Assert-That (Wait-Until { $null -ne (Get-RescueScreen) } 20) 'menu: the screen of the rescue mode is there'
    Assert-That (Wait-Until { @(Get-NewLog $before | Where-Object { $_ -match 'App: Done \(Open\)' }).Count -eq 1 } 60) 'menu: the PC is back'
    Assert-That ($app.HasExited) 'menu: the app that was open left'
    Assert-That (-not (Test-Path $request)) 'menu: the request was used up'
    Assert-That ((Get-RescueScreen).CloseMainWindow()) 'menu: the screen was closed'
    Assert-That (Wait-Until { @(Get-Process GameStreamingHelper).Count -eq 1 } 20) 'menu: only the new app stays open'
}
catch {
    if (Test-Path $appLog) {
        Get-Content $appLog -Tail 40 | Where-Object { $_ -match 'restore|pause|crash|uitest|rescue|resume|launchWait' } | ForEach-Object { Write-Host $_ }
    }
    throw
}
finally {
    Stop-Leftovers
    # False: it was not touched.
    if ($null -eq $settingsBefore) { Remove-Item $settings -ErrorAction SilentlyContinue }
    elseif ($settingsBefore -is [string]) { Set-Content $settings $settingsBefore -Encoding utf8 -NoNewline }
}

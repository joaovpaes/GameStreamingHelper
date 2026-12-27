# TA3b: the published auxiliary installs, runs through the Task Scheduler and removes its scheduled task
# (ADR 0017), on the CI runner. Replaces the manual parts of adr0017-pr-d2c-combo-1/2 that go through the
# task. The elevated rules themselves (close, kill, freeze, refusals) are the TA3 tests.
#   1. install refuses another account (45) and a missing SID (10), and leaves nothing behind.
#   2. install copies the auxiliary to Program Files, locks the folder to administrators and registers a
#      hidden, on-demand, 30-second task that runs as the user with the highest privileges.
#   3. install twice is the same as once.
#   4. the task starts with values (RunEx, as the app does) and the auxiliary answers: 11 for a process that
#      is gone, 17 for a process Sunshine did not start (which stays alive).
#   5. uninstall removes the task and the folder, and twice is the same as once; no task can run any more.
#   6. a permission given under the app's old name (section 10) goes away with install and with uninstall:
#      its task and its files, never what is not the app's, and never through a link.
# It writes under %ProgramFiles% and registers a task: only run it on a disposable machine (the CI runner).
param(
    [string]$ElevatedExe,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
if (-not $env:CI -and -not $Force) { throw 'Only on the CI runner (it installs a scheduled task). Use -Force on a throwaway machine.' }
if (-not (Test-Path $ElevatedExe)) { throw "Published GameStreamingHelper.Elevated.exe not found: $ElevatedExe" }

$principal = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'This script needs an elevated PowerShell (the install mode refuses anything else).' }

$taskName = 'GameStreamingHelper Close Elevated Game'
$folder = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'GameStreamingHelper'
$installed = Join-Path $folder 'GameStreamingHelper.Elevated.exe'
$oldTaskName = 'SunshineHelper Close Elevated Game'
$oldFolder = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'SunshineHelper'
$sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$tempRoot = if ($env:RUNNER_TEMP) { $env:RUNNER_TEMP } else { $env:TEMP }

function Assert-That([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
    Write-Host "ok: $Message"
}

function Invoke-Setup([string[]]$Arguments) {
    & $ElevatedExe @Arguments | Out-Null
    return $LASTEXITCODE
}

function Test-TaskExists([string]$Name = $taskName) {
    $null = & "$env:SystemRoot\System32\schtasks.exe" /Query /TN $Name 2>&1
    return ($LASTEXITCODE -eq 0)
}

# What the versions up to v0.2.0-rc.1 left on the PC: the task and the folder with both programs.
function New-OldPermission {
    New-Item -ItemType Directory -Path $oldFolder -Force | Out-Null
    foreach ($name in 'SunshineHelper.Elevated.exe', 'SunshineHelper.Trigger.exe') { Set-Content (Join-Path $oldFolder $name) 'old' }
    New-OldTask
}

function New-OldTask {
    $program = '"' + (Join-Path $oldFolder 'SunshineHelper.Elevated.exe') + '"'
    $null = & "$env:SystemRoot\System32\schtasks.exe" /Create /TN $oldTaskName /TR $program /SC ONCE /ST 00:00 /RL HIGHEST /F 2>&1
    if (-not (Test-TaskExists $oldTaskName)) { throw 'Could not prepare the old task.' }
}

function Get-RegisteredTask {
    $service = New-Object -ComObject Schedule.Service
    $service.Connect()
    return $service.GetFolder('\').GetTask($taskName)
}

# Starts the task with values, as the app does (schtasks /Run cannot pass any), and returns its last result
# once the scheduler says it is ready again and two reads agree.
function Start-TaskWithValues([string[]]$Values) {
    $before = (Get-RegisteredTask).LastRunTime
    Start-Sleep -Seconds 2   # the scheduler keeps the last run in whole seconds
    $null = (Get-RegisteredTask).RunEx($Values, 0, 0, '')
    $deadline = (Get-Date).AddSeconds(40)
    $previous = $null
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 500
        $task = Get-RegisteredTask
        $current = if ($task.State -eq 3 -and $task.LastRunTime -gt $before) { $task.LastTaskResult } else { $null }
        if ($null -ne $current -and $current -eq $previous) { return $current }
        $previous = $current
    }
    throw "The task did not finish in 40 s (state $((Get-RegisteredTask).State))."
}

$victim = $null
$elsewhere = Join-Path $tempRoot 'ShElsewhere'
try {
    # Start from nothing, whatever an earlier run left.
    $null = Invoke-Setup @('uninstall')

    # --- 1. Refusals leave nothing behind ------------------------------------------------------
    Assert-That ((Invoke-Setup @('install', 'S-1-5-21-1-2-3-4')) -eq 45) 'install for another account is refused (45)'
    Assert-That ((Invoke-Setup @('install')) -eq 10) 'install without a SID is refused (10)'
    Assert-That (-not (Test-TaskExists)) 'a refused install registers no task'
    Assert-That (-not (Test-Path $installed)) 'a refused install copies nothing'

    # --- 2. Install ----------------------------------------------------------------------------
    Assert-That ((Invoke-Setup @('install', $sid)) -eq 0) 'install exits 0'
    Assert-That (Test-Path $installed) 'the auxiliary is in Program Files'
    Assert-That ((Get-FileHash $installed).Hash -eq (Get-FileHash $ElevatedExe).Hash) 'the installed copy is the published file'
    Assert-That (-not (Test-Path (Join-Path $folder 'task.xml'))) 'the task definition file was removed'
    Assert-That (Test-TaskExists) 'the task is registered'

    $xml = (& "$env:SystemRoot\System32\schtasks.exe" /Query /TN $taskName /XML | Out-String)
    Assert-That ($xml.Contains('<RunLevel>HighestAvailable</RunLevel>')) 'the task runs with the highest privileges'
    Assert-That ($xml.Contains($sid)) 'the task runs as the account that installed it'
    Assert-That ($xml.Contains('<ExecutionTimeLimit>PT30S</ExecutionTimeLimit>')) 'the task is stopped after 30 seconds'
    Assert-That ($xml.Contains('<Hidden>true</Hidden>')) 'the task is hidden'
    Assert-That ($xml.Contains('elevated-close $(Arg0) $(Arg1) $(Arg2)')) 'the task always passes elevated-close first'
    Assert-That (-not ($xml -match '<(Time|Logon|Boot|Event|Idle|Registration|Session|Calendar)\w*Trigger')) 'the task has no trigger (on demand only)'
    Assert-That ($xml.Contains($installed)) 'the task points at the installed copy'

    $acl = (& "$env:SystemRoot\System32\icacls.exe" $folder | Out-String)
    Assert-That (-not ($acl -match '(Users|Everyone):[^\r\n]*\((F|M|W|WD|AD|DC)\)')) 'ordinary users cannot write in the install folder'
    Assert-That (($acl -match 'Administrators:[^\r\n]*\(F\)') -or ($acl -match 'SYSTEM:[^\r\n]*\(F\)')) 'administrators keep full control of the install folder'

    # --- 3. Install twice ----------------------------------------------------------------------
    Assert-That ((Invoke-Setup @('install', $sid)) -eq 0) 'install a second time exits 0'
    Assert-That (Test-TaskExists) 'the task is still registered after installing twice'

    # --- 4. The task runs with the app's values ------------------------------------------------
    $gone = Start-TaskWithValues @('close', '999999', '1')
    Assert-That ($gone -eq 11) "the task answers 11 for a process that is gone (got $gone)"

    # An elevated program that Sunshine did not start: the rules refuse it, and it stays alive.
    $victimExe = Join-Path $tempRoot 'ShTaskVictim.exe'
    Copy-Item "$env:SystemRoot\System32\cmd.exe" $victimExe -Force
    $victim = Start-Process $victimExe -ArgumentList '/c ping -n 120 127.0.0.1' -PassThru -WindowStyle Hidden
    $null = $victim.Handle
    $notSunshine = Start-TaskWithValues @('close', "$($victim.Id)", "$($victim.StartTime.ToFileTime())")
    Assert-That ($notSunshine -eq 17) "the task answers 17 for a program Sunshine did not start (got $notSunshine)"
    Assert-That (-not $victim.HasExited) 'the refused program is still running'

    # --- 5. Uninstall --------------------------------------------------------------------------
    Assert-That ((Invoke-Setup @('uninstall')) -eq 0) 'uninstall exits 0'
    Assert-That (-not (Test-TaskExists)) 'the task is gone'
    Assert-That (-not (Test-Path $installed)) 'the installed copy is gone'
    Assert-That (-not (Test-Path $folder)) 'the install folder is gone'
    $blocked = $false
    try { $null = Get-RegisteredTask } catch { $blocked = $true }
    Assert-That $blocked 'the app finds no task to start, so closing such games is not allowed'
    Assert-That ((Invoke-Setup @('uninstall')) -eq 0) 'uninstall a second time exits 0'

    # --- 6. The permission of the old name -----------------------------------------------------
    New-OldPermission
    Assert-That ((Invoke-Setup @('install', 'S-1-5-21-1-2-3-4')) -eq 45) 'a refused install exits 45 with the old permission there'
    Assert-That (Test-TaskExists $oldTaskName) 'a refused install leaves the old task'
    Assert-That (@(Get-ChildItem $oldFolder).Count -eq 2) 'a refused install leaves the files of the old permission'
    Assert-That ((Invoke-Setup @('install', $sid)) -eq 0) 'install over the old permission exits 0'
    Assert-That (Test-TaskExists) 'the new task is registered'
    Assert-That (-not (Test-TaskExists $oldTaskName)) 'the old task is gone'
    Assert-That (-not (Test-Path $oldFolder)) 'the old folder is gone'

    New-OldPermission
    Set-Content (Join-Path $oldFolder 'notes.txt') 'mine'
    # Someone had opened the old folder to ordinary users: it is locked before anything is deleted there.
    $null = & "$env:SystemRoot\System32\icacls.exe" $oldFolder /grant '*S-1-5-32-545:(OI)(CI)M' /T 2>&1
    $usersCanWrite = 'Users:[^\r\n]*\((F|M|W|WD|AD|DC)\)'
    Assert-That ((& "$env:SystemRoot\System32\icacls.exe" $oldFolder | Out-String) -match $usersCanWrite) 'the old folder starts open to ordinary users'
    Assert-That ((Invoke-Setup @('uninstall')) -eq 0) 'uninstall with both permissions exits 0'
    Assert-That (-not (Test-TaskExists) -and -not (Test-TaskExists $oldTaskName)) 'neither task is left'
    Assert-That (-not (Test-Path $folder)) 'the new folder is gone'
    Assert-That ((@(Get-ChildItem $oldFolder).Name -join ',') -eq 'notes.txt') 'only the file that is not of the app stays in the old folder'
    Assert-That (-not ((& "$env:SystemRoot\System32\icacls.exe" $oldFolder | Out-String) -match $usersCanWrite)) 'the old folder was closed to ordinary users first'
    Remove-Item (Join-Path $oldFolder 'notes.txt')
    Remove-Item $oldFolder

    # The person unzipped the app itself in that folder: Sunshine may start that Trigger, so only the task goes.
    New-OldPermission
    Set-Content (Join-Path $oldFolder 'SunshineHelper.exe') 'the app'
    Assert-That ((Invoke-Setup @('install', $sid)) -eq 0) 'install with the app itself in the old folder exits 0'
    Assert-That (-not (Test-TaskExists $oldTaskName)) 'the old task is gone, with the app there or not'
    Assert-That ((Invoke-Setup @('uninstall')) -eq 0) 'uninstall with the app itself in the old folder exits 0'
    Assert-That (@(Get-ChildItem $oldFolder).Count -eq 3) 'no file of the app is deleted'
    Get-ChildItem $oldFolder | Remove-Item
    Remove-Item $oldFolder

    # The old folder is a link to somewhere else: nothing there is touched, and the new permission works.
    New-Item -ItemType Directory -Path $elsewhere -Force | Out-Null
    Set-Content (Join-Path $elsewhere 'SunshineHelper.Elevated.exe') 'not ours'
    New-Item -ItemType Junction -Path $oldFolder -Target $elsewhere | Out-Null
    New-OldTask
    Assert-That ((Invoke-Setup @('install', $sid)) -eq 0) 'install with a link in place of the old folder exits 0'
    Assert-That (-not (Test-TaskExists $oldTaskName)) 'the old task is gone, link or not'
    Assert-That (Test-Path (Join-Path $elsewhere 'SunshineHelper.Elevated.exe')) 'nothing is deleted through the link'
    Assert-That ((Invoke-Setup @('uninstall')) -eq 46) 'uninstall says the old folder is not safe (46)'
    Assert-That (-not (Test-TaskExists) -and -not (Test-Path $folder)) 'the new permission is gone all the same'
    Assert-That (Test-Path (Join-Path $elsewhere 'SunshineHelper.Elevated.exe')) 'uninstall deletes nothing through the link either'
}
finally {
    if ($victim -and -not $victim.HasExited) { $victim.Kill() }
    # The link itself, never what it points to.
    if ((Test-Path $oldFolder) -and ((Get-Item $oldFolder -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) { [IO.Directory]::Delete($oldFolder) }
    $null = Invoke-Setup @('uninstall')
}

# The last native command leaves its own code on purpose; every check above throws on failure.
exit 0

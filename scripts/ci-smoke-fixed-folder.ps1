# E4a (ADR 0028, section 2): the app keeps the Trigger and the gate in a folder no update touches, on the CI runner.
#   1. With the switch on, both published programs go to %LOCALAPPDATA%\GameStreamingHelper\bin, and that Trigger reaches the app.
#   2. The app of another version, opened later, updates the one that changed.
#   3. A program that was there and is gone (the antivirus) is not put back.
# It writes under %LOCALAPPDATA%\GameStreamingHelper and next to the app: only run it on a disposable machine (the CI runner).
param(
    [string]$TriggerExe,
    [string]$GateExe,
    [string]$AppExe,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
if (-not $env:CI -and -not $Force) { throw 'Only on the CI runner (it writes the app data). Use -Force on a throwaway machine.' }

$data = Join-Path $env:LOCALAPPDATA 'GameStreamingHelper'
$appLog = Join-Path $data 'logs\app.log'
$settingsPath = Join-Path $data 'settings.json'
$fixed = Join-Path $data 'bin'
$appFolder = Split-Path $AppExe
$trigger = 'GameStreamingHelper.Trigger.exe'
$gate = 'GameStreamingHelper.LaunchWait.exe'

function Assert-That([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
    Write-Host "ok: $Message"
}

function Get-AppLog { if (Test-Path $appLog) { Get-Content $appLog -Raw } else { '' } }

function Test-SameFile([string]$Name) {
    $there = Join-Path $fixed $Name
    (Test-Path $there) -and ((Get-FileHash $there).Hash -eq (Get-FileHash (Join-Path $appFolder $Name)).Hash)
}

function Wait-Until([scriptblock]$Condition, [string]$Message) {
    $deadline = (Get-Date).AddSeconds(40)
    while (-not (& $Condition)) {
        if ((Get-Date) -gt $deadline) {
            "$(Get-AppLog)" -split "`n" | Select-Object -Last 20 | ForEach-Object { Write-Host "app.log: $_" }
            throw "Not in 40 s: $Message"
        }
        Start-Sleep -Milliseconds 250
    }
    Write-Host "ok: $Message"
}

# Opens the app, runs the checks with it open, and closes it. $LogStart: only what this run writes counts.
function Invoke-WithApp([scriptblock]$Checks) {
    $script:logStart = "$(Get-AppLog)".Length
    $app = Start-Process $AppExe -ArgumentList '--minimized' -PassThru
    $null = $app.Handle
    try { & $Checks }
    finally {
        if (-not $app.HasExited) { $app.Kill() }
        $app.WaitForExit()
    }
}

function Test-NewLog([string]$Text) {
    $log = "$(Get-AppLog)"
    $log.Substring([Math]::Min($script:logStart, $log.Length)).Contains($Text)
}

$settingsBefore = if (Test-Path $settingsPath) { Get-Content $settingsPath -Raw } else { $null }
Assert-That (-not (Test-Path $fixed)) 'with the switch off, the earlier steps created no fixed folder'
try {
    Copy-Item $TriggerExe (Join-Path $appFolder $trigger)
    Copy-Item $GateExe (Join-Path $appFolder $gate)
    New-Item -ItemType Directory -Path $data -Force | Out-Null
    '{ "schemaVersion": 2, "features": { "flags": { "programs.fixedFolder": true } } }' | Set-Content $settingsPath -Encoding utf8

    # --- 1. Both go there, and Sunshine could run them from there --------------------------------
    Invoke-WithApp {
        Wait-Until { (Test-SameFile $trigger) -and (Test-SameFile $gate) } 'both programs are in the fixed folder, equal to the ones of the app'
        Wait-Until { [System.IO.Directory]::GetFiles('\\.\pipe\') -contains '\\.\pipe\GameStreamingHelper.v1' } 'the app is listening'
        foreach ($verb in 'start', 'end') {
            & (Join-Path $fixed $trigger) $verb
            Assert-That ($LASTEXITCODE -eq 0) "the trigger of the fixed folder exits 0 for '$verb'"
            Wait-Until { Test-NewLog "request answered: op 'session-$verb'" } "the app answered its 'session-$verb'"
        }
    }

    # --- 2. Another version: a byte at the end makes it another file that still runs -------------
    [System.IO.File]::AppendAllText((Join-Path $appFolder $trigger), 'x')
    Assert-That (-not (Test-SameFile $trigger)) 'the app now brings another trigger'
    Invoke-WithApp { Wait-Until { Test-SameFile $trigger } 'the trigger of the fixed folder was updated' }

    # --- 3. Taken away: it stays away -------------------------------------------------------------
    Remove-Item (Join-Path $fixed $trigger)
    Invoke-WithApp {
        Wait-Until { Test-NewLog "$trigger is gone from the fixed folder and is not put back" } 'the log says the trigger is gone'
        Assert-That (-not (Test-Path (Join-Path $fixed $trigger))) 'it was not put back'
        Assert-That (Test-SameFile $gate) 'the gate is still there'
    }
}
finally {
    foreach ($name in $trigger, $gate) { Remove-Item (Join-Path $appFolder $name) -ErrorAction SilentlyContinue }
    Remove-Item $fixed -Recurse -Force -ErrorAction SilentlyContinue
    if ($null -eq $settingsBefore) { Remove-Item $settingsPath -ErrorAction SilentlyContinue }
    else { [System.IO.File]::WriteAllText($settingsPath, $settingsBefore) }
}

exit 0

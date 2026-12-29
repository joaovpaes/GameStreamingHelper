# E4c (ADR 0028, section 3): the installed app updates itself, with the published programs, on the CI runner. A page with the same addresses
# as the releases of the project is served on this machine, and --update-test makes the three clicks of the person.
#   1. With a stream on (the gate is running), nothing is asked, downloaded or installed.
#   2. A preview goes to the stable version (T8), with the whole package; the settings and the fixed folder stay.
#   3. With another program sitting in the folder of the app, the version that was there opens again and knows it.
#   4. With the folder free, the next version comes in by the small package only.
# It writes under %LOCALAPPDATA% and installs the app: only run it on a disposable machine (the CI runner).
param(
    [Parameter(Mandatory)][string]$PreviewSetupExe, # 0.0.1
    [Parameter(Mandatory)][string]$StableFolder, # 0.0.3
    [Parameter(Mandatory)][string]$NextStableFolder, # 0.0.4, with the small package made from 0.0.3
    [Parameter(Mandatory)][string]$StandInExe, # any program that stays open, to stand in for the gate
    [int]$Port = 8099,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
if (-not $env:CI -and -not $Force) { throw 'Only on the CI runner (it installs the app). Use -Force on a throwaway machine.' }

$installed = Join-Path $env:LOCALAPPDATA 'GameStreamingHelperApp'
$app = Join-Path $installed 'current\GameStreamingHelper.exe'
$data = Join-Path $env:LOCALAPPDATA 'GameStreamingHelper'
$settings = Join-Path $data 'settings.json'
$appLog = Join-Path $data 'logs\app.log'
$programsKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\GameStreamingHelperApp'
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$work = Join-Path ([System.IO.Path]::GetTempPath()) "gsh-update-$([guid]::NewGuid().ToString('N'))"
$page = Join-Path $work 'releases'
$requests = Join-Path $work 'requests.log'
$others = @()

function Assert-That([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
    Write-Host "ok: $Message"
}

function Wait-Until([scriptblock]$Condition, [string]$Message, [int]$Seconds = 90) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while (-not (& $Condition)) {
        if ((Get-Date) -gt $deadline) { throw "Not in $Seconds s: $Message" }
        Start-Sleep -Milliseconds 250
    }
    Write-Host "ok: $Message"
}

# What is served as the newest stable version, under the addresses GitHub uses.
function Publish-Version([string]$Folder, [string]$Version) {
    foreach ($place in "latest\download", "download\v$Version") { New-Item -ItemType Directory -Path (Join-Path $page $place) -Force | Out-Null }
    Copy-Item (Join-Path $Folder 'releases.stable.json') (Join-Path $page 'latest\download') -Force
    Copy-Item (Join-Path $Folder '*.nupkg') (Join-Path $page "download\v$Version") -Force
}

function Get-Requests { @(Get-Content $requests -ErrorAction SilentlyContinue | Select-String -Pattern '"GET ([^ ]+) ' | ForEach-Object { $_.Matches[0].Groups[1].Value }) }

function Get-NewLog { @(Get-Content $appLog -ErrorAction SilentlyContinue | Select-Object -Skip $script:logStart) }

function Stop-App {
    Get-Process GameStreamingHelper -ErrorAction SilentlyContinue | Stop-Process -Force -PassThru | Wait-Process -Timeout 20
}

# Opens the app as the person had it and clicks, and waits for the line that says how it went.
function Invoke-Update([string]$Line) {
    Stop-App
    $script:logStart = @(Get-Content $appLog -ErrorAction SilentlyContinue).Count
    $null = Start-Process $app -ArgumentList '--minimized', '--update-test', "http://127.0.0.1:$Port/" -PassThru
    try { Wait-Until { Get-NewLog | Where-Object { $_ -match [regex]::Escape($Line) } } "the log says: $Line" }
    finally { Get-NewLog | Where-Object { $_ -match 'app' } | ForEach-Object { Write-Host "app.log: $_" } }
}

function Test-Version([string]$Version) {
    (Get-ItemProperty $programsKey).DisplayVersion -eq $Version -and
    ([xml](Get-Content (Join-Path $installed 'current\sq.version') -Raw)).package.metadata.version -eq $Version
}

function Test-Settings { (Test-Path $settings) -and ((Get-Content $settings -Raw | ConvertFrom-Json).theme -eq 'dark') }

$settingsBefore = if (Test-Path $settings) { Get-Content $settings -Raw } else { $null }
try {
    New-Item -ItemType Directory -Path $data, $page -Force | Out-Null
    '{ "schemaVersion": 3, "theme": "dark" }' | Set-Content $settings -Encoding utf8
    Wait-Until { -not (Test-Path $installed) } 'nothing is left of an app uninstalled just before'
    $setup = Start-Process $PreviewSetupExe -ArgumentList '--silent' -PassThru -Wait
    Assert-That ($setup.ExitCode -eq 0 -and (Test-Version '0.0.1')) 'a preview is installed (0.0.1)'
    $server = Start-Process python -ArgumentList '-m', 'http.server', $Port, '--bind', '127.0.0.1', '--directory', "`"$page`"" -RedirectStandardError $requests -PassThru -WindowStyle Hidden
    $others += $server
    Publish-Version $StableFolder '0.0.3'
    Wait-Until { try { (Invoke-WebRequest "http://127.0.0.1:$Port/" -UseBasicParsing).StatusCode -eq 200 } catch { $false } } 'the page is up'

    # --- 1. A stream is on ------------------------------------------------------------------------
    $gateExe = Join-Path $work 'GameStreamingHelper.LaunchWait.exe'
    Copy-Item (Join-Path (Split-Path $StandInExe) '*') $work -Recurse -Force
    Copy-Item $StandInExe $gateExe
    $gate = Start-Process $gateExe -PassThru
    $others += $gate
    $before = (Get-Requests).Count
    Invoke-Update 'updates wait: there is a stream'
    Assert-That ((Get-Requests).Count -eq $before -and (Test-Version '0.0.1')) 'nothing was asked to the page, and the version is the same'
    $gate | Stop-Process -Force
    $gate.WaitForExit()

    # --- 2. From the preview to the stable version ------------------------------------------------
    Invoke-Update 'updated from 0.0.1 to 0.0.3'
    Assert-That (Test-Version '0.0.3') 'Windows lists version 0.0.3'
    Assert-That (Test-Settings) 'the settings are still there'
    foreach ($helper in 'GameStreamingHelper.Trigger.exe', 'GameStreamingHelper.LaunchWait.exe') {
        Wait-Until { Test-Path (Join-Path $data "bin\$helper") } "$helper is in the fixed folder"
    }
    $asked = Get-Requests
    Assert-That ($asked -contains '/latest/download/releases.stable.json') 'the list came from the address of the newest stable version, with nothing else in it'
    Assert-That (@($asked -like '/download/v0.0.3/*-full.nupkg').Count -gt 0) 'the whole package was downloaded'

    # --- 3. Another program sits in the folder of the app -----------------------------------------
    Publish-Version $NextStableFolder '0.0.4'
    $sitting = Start-Process powershell -ArgumentList '-NoProfile', '-Command', 'Start-Sleep 300' -WorkingDirectory (Join-Path $installed 'current') -WindowStyle Hidden -PassThru
    $others += $sitting
    Invoke-Update 'the update did not come in; still in 0.0.3'
    Assert-That (Test-Version '0.0.3') 'the version that was there is whole'
    Assert-That (@(Get-Process GameStreamingHelper -ErrorAction SilentlyContinue).Count -eq 1) 'and it opened again by itself'
    $sitting | Stop-Process -Force
    $sitting.WaitForExit()

    # --- 4. The folder is free --------------------------------------------------------------------
    Invoke-Update 'updated from 0.0.3 to 0.0.4'
    Assert-That (Test-Version '0.0.4') 'Windows lists version 0.0.4'
    Assert-That (Test-Path (Join-Path $installed 'current\new-in-0.0.4.txt')) 'what is new came along'
    Assert-That (Test-Settings) 'the settings are still there after it'
    $asked = Get-Requests
    Assert-That (@($asked -like '/download/v0.0.4/*-delta.nupkg').Count -eq 1) 'the small package was downloaded, once'
    Assert-That (@($asked -like '/download/v0.0.4/*-full.nupkg').Count -eq 0) 'the whole one was not'
}
finally {
    Get-Requests | ForEach-Object { Write-Host "asked: $_" }
    Get-Process GameStreamingHelper -ErrorAction SilentlyContinue | Stop-Process -Force
    $others | Where-Object { -not $_.HasExited } | Stop-Process -Force
    if (Test-Path "$installed\Update.exe") { Start-Process "$installed\Update.exe" -ArgumentList '--uninstall', '--silent' -Wait }
    Remove-ItemProperty $runKey -Name GameStreamingHelper -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $data 'bin'), $work -Recurse -Force -ErrorAction SilentlyContinue
    if ($null -eq $settingsBefore) { Remove-Item $settings -ErrorAction SilentlyContinue }
    else { [System.IO.File]::WriteAllText($settings, $settingsBefore) }
}

exit 0

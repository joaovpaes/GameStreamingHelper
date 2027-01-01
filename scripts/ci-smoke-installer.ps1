# E4b (ADR 0028, sections 1, 2 and 4): the real installer, with the published programs, on the CI runner.
#   1. Installed on the PC of someone who uses the zip: the settings are not touched, and the start with Windows follows the new copy.
#   2. Opened: the Trigger and the gate go to the fixed folder by themselves (E57).
#   3. The next version installed over it (how people update before E4c): settings and fixed folder stay.
#   4. Uninstalled with a stream on and the game frozen: the game goes on, the session is undone, the start with Windows is gone, and
#      the settings and the fixed folder stay, with a Trigger that still exits 0.
# It writes under %LOCALAPPDATA% and installs the app: only run it on a disposable machine (the CI runner).
param(
    [Parameter(Mandatory)][string]$SetupExe,
    [Parameter(Mandatory)][string]$NextSetupExe,
    [Parameter(Mandatory)][string]$NextVersion,
    [Parameter(Mandatory)][string]$GameExe,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
if (-not $env:CI -and -not $Force) { throw 'Only on the CI runner (it installs the app). Use -Force on a throwaway machine.' }

$installed = Join-Path $env:LOCALAPPDATA 'GameStreamingHelperApp'
$app = Join-Path $installed 'current\GameStreamingHelper.exe'
$data = Join-Path $env:LOCALAPPDATA 'GameStreamingHelper'
$settings = Join-Path $data 'settings.json'
$fixed = Join-Path $data 'bin'
$appLog = Join-Path $data 'logs\app.log'
$snapshot = Join-Path $data 'state\current-session.json'
$paused = Join-Path $data 'state\paused.json'
$result = Join-Path $data 'diagnosticos\ui-test.json'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'Game Streaming Helper.lnk'
$desktopShortcut = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Game Streaming Helper.lnk'
$programsKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\GameStreamingHelperApp'
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$helpers = 'GameStreamingHelper.Trigger.exe', 'GameStreamingHelper.LaunchWait.exe'
$gameName = [System.IO.Path]::GetFileNameWithoutExtension($GameExe)

function Assert-That([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
    Write-Host "ok: $Message"
}

function Wait-Until([scriptblock]$Condition, [string]$Message, [int]$Seconds = 40) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while (-not (& $Condition)) {
        if ((Get-Date) -gt $deadline) { throw "Not in $Seconds s: $Message" }
        Start-Sleep -Milliseconds 250
    }
    Write-Host "ok: $Message"
}

# CI-INSTALADOR-POR-CIMA: the runner has a program of its own (provjobd) that looks into each program just opened, for 2 to 5 s. The
# installer gives up after 4 s with the folder in use. Nobody has that program at home; any other one in the way still fails here.
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class FileUsers
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr handle);
    [DllImport("ntdll.dll")]
    static extern int NtQueryInformationFile(IntPtr file, IntPtr[] status, IntPtr buffer, int length, int kind);

    // The processes that use a file or a folder, by the same question Windows asks for "file in use" (kind 47).
    public static int[] Of(string path)
    {
        var ids = new List<int>();
        IntPtr file = CreateFileW(path, 0x80, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero);
        if (file == (IntPtr)(-1)) { return ids.ToArray(); }
        IntPtr buffer = Marshal.AllocHGlobal(8192);
        try
        {
            if (NtQueryInformationFile(file, new IntPtr[2], buffer, 8192, 47) == 0)
            {
                int count = Marshal.ReadInt32(buffer);
                for (int i = 0; i < count; i++) { ids.Add((int)Marshal.ReadInt64(buffer, 8 + (i * 8))); }
            }
        }
        finally { Marshal.FreeHGlobal(buffer); CloseHandle(file); }
        return ids.ToArray();
    }
}
'@

# Who uses a file, without the app itself (the installer ends it) and this script.
function Get-Holder([string]$Path) {
    [FileUsers]::Of($Path) | Where-Object { $_ -ne $PID } | ForEach-Object { (Get-Process -Id $_ -ErrorAction SilentlyContinue).ProcessName } |
        Where-Object { $_ -and $_ -ne 'GameStreamingHelper' } | Sort-Object -Unique
}

function Invoke-Program([string]$Path, [string[]]$Arguments, [string]$What) {
    $run = Start-Process $Path -ArgumentList $Arguments -PassThru
    $null = $run.Handle
    if (-not $run.WaitForExit(120000)) { $run.Kill(); throw "$What did not finish in 120 s." }
    Assert-That ($run.ExitCode -eq 0) "$What (exit code $($run.ExitCode))"
}

# The installer says why it failed only in its own log.
function Invoke-Installer([string]$Path, [string]$What) {
    $log = Join-Path ([System.IO.Path]::GetTempPath()) "gsh-setup-$([guid]::NewGuid().ToString('N')).log"
    try {
        foreach ($try in 1, 2) {
            $holders = @()
            $run = Start-Process $Path -ArgumentList '--silent', '--log', "`"$log`"" -PassThru
            $null = $run.Handle
            $deadline = (Get-Date).AddSeconds(120)
            while (-not $run.WaitForExit(250)) {
                if ((Get-Date) -gt $deadline) { $run.Kill(); throw "$What did not finish in 120 s." }
                if (Test-Path $app) { $holders += @(Get-Holder $app) }
            }
            $holders = @($holders | Sort-Object -Unique)
            if ($run.ExitCode -eq 0) { break }
            Get-Content $log -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "setup: $_" }
            Get-Process | Where-Object { $_.Path -like "$installed\*" } | ForEach-Object { Write-Host "running from it: $($_.Name) ($($_.Id))" }
            Write-Host "in use by: $($holders -join ', ')"
            # Only the program of the runner was in the way: once it leaves, again, as the message of the installer tells the person to do.
            if ($try -eq 2 -or -not $holders -or @($holders | Where-Object { $_ -notlike 'provjobd*' })) { break }
            Assert-That (Test-Path $app) 'the version that was there is whole'
            Wait-Until { -not (Get-Holder $app) } 'the program of the runner left the folder'
            Remove-Item $log -ErrorAction SilentlyContinue
        }
        Assert-That ($run.ExitCode -eq 0) "$What (exit code $($run.ExitCode), try $try)"
    }
    finally { Remove-Item $log -ErrorAction SilentlyContinue }
}

function Get-StartEntry { (Get-ItemProperty $runKey -ErrorAction SilentlyContinue).GameStreamingHelper }

function Test-Settings { (Test-Path $settings) -and ((Get-Content $settings -Raw | ConvertFrom-Json).theme -eq 'dark') }

function Test-FixedFolder {
    @($helpers | Where-Object {
            $there = Join-Path $fixed $_
            (Test-Path $there) -and ((Get-FileHash $there).Hash -eq (Get-FileHash (Join-Path $installed "current\$_")).Hash)
        }).Count -eq 2
}

function Test-Frozen($Process) {
    $Process.Refresh()
    @($Process.Threads | Where-Object { $_.ThreadState -ne 'Wait' -or $_.WaitReason -ne 'Suspended' }).Count -eq 0
}

function Test-Running($Process) {
    $Process.Refresh()
    -not $Process.HasExited -and @($Process.Threads | Where-Object { $_.ThreadState -eq 'Wait' -and $_.WaitReason -eq 'Suspended' }).Count -eq 0
}

$settingsBefore = if (Test-Path $settings) { Get-Content $settings -Raw } else { $null }
try {
    # --- 1. Installed where the zip was in use ----------------------------------------------------
    New-Item -ItemType Directory -Path $data -Force | Out-Null
    '{ "schemaVersion": 3, "theme": "dark" }' | Set-Content $settings -Encoding utf8
    Remove-Item $fixed -Recurse -Force -ErrorAction SilentlyContinue
    if (-not (Test-Path $runKey)) { New-Item $runKey -Force | Out-Null }
    Set-ItemProperty $runKey -Name GameStreamingHelper -Value '"C:\Zip\GameStreamingHelper.exe" --minimized'
    Invoke-Installer $SetupExe 'the installer ran'
    Assert-That (Test-Path $app) 'the app is in its own folder'
    Assert-That (Test-Settings) 'the settings of the person are still there'
    Assert-That (Test-Path $shortcut) 'the Start menu has the shortcut'
    Assert-That (-not (Test-Path $desktopShortcut)) 'the desktop has none'
    Assert-That ((Get-ItemProperty $programsKey).DisplayName -eq 'Game Streaming Helper') 'Windows lists the app to uninstall'

    # --- 2. Opened --------------------------------------------------------------------------------
    $open = Start-Process $app -ArgumentList '--minimized' -PassThru
    $null = $open.Handle
    Wait-Until { [System.IO.Directory]::GetFiles('\\.\pipe\') -contains '\\.\pipe\GameStreamingHelper.v1' } 'the installed app opened and is listening'
    Wait-Until { Test-FixedFolder } 'the trigger and the gate are in the fixed folder by themselves'
    Assert-That ((Get-StartEntry) -eq "`"$app`" --minimized") 'the start with Windows opens the installed copy'

    # --- 3. The next version over it, with the app open -------------------------------------------
    Invoke-Installer $NextSetupExe 'the installer of the next version ran'
    Assert-That ($open.WaitForExit(10000)) 'the old version was closed'
    Assert-That ((Get-ItemProperty $programsKey).DisplayVersion -eq $NextVersion) "Windows lists version $NextVersion"
    Assert-That (Test-Settings) 'the settings are still there after it'
    Assert-That (Test-FixedFolder) 'so is the fixed folder'

    # --- 4. Uninstalled in the middle of a stream -------------------------------------------------
    Remove-Item $result -ErrorAction SilentlyContinue
    $null = Start-Process $app -ArgumentList '--minimized', '--ui-test', "`"$GameExe`"", '--ui-test-stop', 'hold' -PassThru
    Wait-Until { Test-Path $result } 'the app wrote the result of its scenario' 60
    Write-Host (Get-Content $result -Raw)
    $game = @(Get-Process $gameName)[0]
    Assert-That ((Test-Path $snapshot) -and (Test-Path $paused) -and (Test-Frozen $game)) 'a stream is on and its game is frozen'
    $logStart = @(Get-Content $appLog).Count
    Invoke-Program (Join-Path $installed 'Update.exe') '--uninstall', '--silent' 'the uninstaller ran'
    Get-Content $appLog | Select-Object -Skip $logStart | ForEach-Object { Write-Host "app.log: $_" }
    Assert-That (Test-Running $game) 'the game runs again'
    Assert-That (-not (Test-Path $snapshot) -and -not (Test-Path $paused)) 'the session was undone'
    $said = @(Get-Content $appLog | Select-Object -Skip $logStart | Where-Object { $_ -match 'uninstalling: nothing of a stream is left on the PC' })
    Assert-That ($said.Count -eq 1) 'the log says so'
    Assert-That ($null -eq (Get-StartEntry)) 'the app does not start with Windows any more'
    # The whole folder: the uninstaller comes back for it some 3 s later, and would take Update.exe from an app installed meanwhile.
    try { Wait-Until { -not (Test-Path $installed) } 'the app is gone, with its folder' }
    catch {
        # The uninstaller tries only once: say what was in its way (CI-INSTALADOR-PASTA).
        Get-Item $installed, "$installed\*", "$installed\*\*" -Force -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "left: $($_.FullName) in use by: $(@(Get-Holder $_.FullName) -join ', ')" }
        Get-Process | Where-Object { $_.Path -like "$installed\*" } | ForEach-Object { Write-Host "running from it: $($_.Name) ($($_.Id))" }
        throw
    }
    Assert-That (-not (Test-Path $programsKey) -and -not (Test-Path $shortcut)) 'so are its entry in Windows and its shortcut'
    Assert-That (Test-Settings) 'the settings stayed'
    foreach ($helper in $helpers) { Assert-That (Test-Path (Join-Path $fixed $helper)) "$helper stayed in the fixed folder" }
    Invoke-Program (Join-Path $fixed $helpers[0]) 'start' 'without the app, the trigger still lets the stream open'
}
finally {
    Get-Process GameStreamingHelper, $gameName -ErrorAction SilentlyContinue | Stop-Process -Force
    if (Test-Path "$installed\Update.exe") { Start-Process "$installed\Update.exe" -ArgumentList '--uninstall', '--silent' -Wait }
    Remove-ItemProperty $runKey -Name GameStreamingHelper -ErrorAction SilentlyContinue
    Remove-Item $snapshot, $paused -ErrorAction SilentlyContinue
    Remove-Item $fixed -Recurse -Force -ErrorAction SilentlyContinue
    if ($null -eq $settingsBefore) { Remove-Item $settings -ErrorAction SilentlyContinue }
    else { [System.IO.File]::WriteAllText($settings, $settingsBefore) }
}

exit 0

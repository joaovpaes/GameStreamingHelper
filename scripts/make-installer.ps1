# E4b (ADR 0028, section 5): makes the installer (Setup.exe) of one version from the same folder as the zip. The only place with the
# identity of the package: build-package.yml and the proofs of the CI (ci-smoke-installer.ps1, ci-smoke-update.ps1) come here.
# E4c (section 3): with -UpdatesFolder it also leaves there what the installed app reads to update itself: the list of versions, the whole
# package and, with -PreviousPackage (the whole package of the version before, of the same channel), the small one made from it.
# Two at the same time: each in a process of its own (Start-Job), never in threads of one, because of the TEMP below.
param(
    [Parameter(Mandatory)][string]$Folder,
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][ValidateSet('preview', 'stable')][string]$Channel,
    [Parameter(Mandatory)][string]$SetupPath,
    [string]$UpdatesFolder,
    [string]$PreviousPackage
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
# Never the name of the data folder: installing empties the folder of this name, and uninstalling deletes it. A test holds it to
# ProductName.InstallerId. It cannot change after the first version with an installer.
$packId = 'GameStreamingHelperApp'
$output = Join-Path ([System.IO.Path]::GetTempPath()) "gsh-installer-$([guid]::NewGuid().ToString('N'))"

$options = @(
    '--packId', $packId
    '--packVersion', $Version
    '--packDir', $Folder
    '--mainExe', 'GameStreamingHelper.exe'
    '--packTitle', 'Game Streaming Helper'
    '--packAuthors', "Jo$([char]0xE3)o Paes"
    '--icon', (Join-Path $root 'src/GameStreamingHelper.App/Assets/app.ico')
    '--channel', $Channel
    # Windows 11 is the oldest one that installs it (P14).
    '--runtime', 'win10.0.22000-x64'
    # The app lives in the tray: one shortcut is enough.
    '--shortcuts', 'StartMenuRoot'
    '--noPortable'
    '--outputDir', $output
)
if ($PreviousPackage) {
    New-Item -ItemType Directory -Path $output -Force | Out-Null
    Copy-Item $PreviousPackage $output
}
# vpk works in a numbered folder of TEMP, and two that start together pick the same one: this run gets a TEMP of its own.
$ownTemp = "$output-temp"
New-Item -ItemType Directory -Path $ownTemp -Force | Out-Null
$tempBefore = $env:TEMP, $env:TMP
Push-Location $root # the version of vpk is the one of .config/dotnet-tools.json
try {
    $env:TEMP = $env:TMP = $ownTemp
    dotnet vpk pack @options --skip-updates --yes
    if ($LASTEXITCODE -ne 0) { throw "vpk failed (exit code $LASTEXITCODE)." }
    New-Item -ItemType Directory -Path (Split-Path $SetupPath) -Force | Out-Null
    Move-Item (Join-Path $output "$packId-$Channel-Setup.exe") $SetupPath -Force
    if ($UpdatesFolder) {
        # The package of the version before stays out: it is in the release of its own.
        New-Item -ItemType Directory -Path $UpdatesFolder -Force | Out-Null
        $files = @(Get-Item (Join-Path $output "releases.$Channel.json"), (Join-Path $output "$packId-$Version-$Channel-*.nupkg"))
        $wanted = if ($PreviousPackage) { 3 } else { 2 }
        if ($files.Count -ne $wanted) { throw "Expected $wanted update files, found: $($files.Name -join ', ')" }
        $files | Move-Item -Destination $UpdatesFolder -Force
    }
}
finally {
    Pop-Location
    $env:TEMP, $env:TMP = $tempBefore
    Remove-Item $output, $ownTemp -Recurse -Force -ErrorAction SilentlyContinue
}

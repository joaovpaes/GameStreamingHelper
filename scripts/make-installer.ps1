# E4b (ADR 0028, section 5): makes the installer (Setup.exe) of one version from the same folder as the zip. The only place with the
# identity of the package: build-package.yml and the proof of the CI (ci-smoke-installer.ps1) both come here.
# The update files that Velopack also writes stay out for now: nothing reads them before E4c.
param(
    [Parameter(Mandatory)][string]$Folder,
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][ValidateSet('preview', 'stable')][string]$Channel,
    [Parameter(Mandatory)][string]$SetupPath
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
Push-Location $root # the version of vpk is the one of .config/dotnet-tools.json
try {
    dotnet vpk pack @options --skip-updates --yes
    if ($LASTEXITCODE -ne 0) { throw "vpk failed (exit code $LASTEXITCODE)." }
    New-Item -ItemType Directory -Path (Split-Path $SetupPath) -Force | Out-Null
    Move-Item (Join-Path $output "$packId-$Channel-Setup.exe") $SetupPath -Force
}
finally {
    Pop-Location
    Remove-Item $output -Recurse -Force -ErrorAction SilentlyContinue
}

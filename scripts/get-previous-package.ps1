# E4c (ADR 0028, section 5): brings the whole package of the stable version that is out now, for the small update to be made from it, and
# writes its path. Writes nothing when there is none to use: the first version with an installer, or a fix of an older line. Needs gh.
param(
    [Parameter(Mandatory)][string]$Repository,
    [Parameter(Mandatory)][version]$Version,
    [Parameter(Mandatory)][string]$Folder
)

$ErrorActionPreference = 'Stop'
$answer = gh api "repos/$Repository/releases/latest"
if ($LASTEXITCODE -ne 0) { throw 'Could not read the latest release.' }
$release = "$answer" | ConvertFrom-Json
$package = @($release.assets.name | Where-Object { $_ -like '*-stable-full.nupkg' })
if ($package.Count -eq 0) { Write-Host "$($release.tag_name) has no package: only the whole update is made."; return }
if ([version]$release.tag_name.TrimStart('v') -ge $Version) { Write-Host "$($release.tag_name) is not older than $Version`: only the whole update is made."; return }

gh release download $release.tag_name --repo $Repository --dir $Folder --pattern $package[0] --pattern SHA256SUMS.txt
if ($LASTEXITCODE -ne 0) { throw "Could not download $($package[0])." }
$path = Join-Path $Folder $package[0]
$hash = (Get-FileHash $path -Algorithm SHA256).Hash.ToLowerInvariant()
if (@(Get-Content (Join-Path $Folder 'SHA256SUMS.txt')) -notcontains "$hash  $($package[0])") { throw "$($package[0]) is not the one of its SHA256SUMS.txt." }
Write-Host "The small update is made from $($package[0])."
$path

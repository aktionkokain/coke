[CmdletBinding()]
param(
    [string]$Tag = 'v1.0.0',
    [string]$Library = (Join-Path $PSScriptRoot '../../Combat-Mission-Mods'),
    [switch]$UploadMissing
)
$ErrorActionPreference = 'Stop'
$repo = 'aktionkokain/Combat-Mission-Mods'
if ($Tag -notmatch '^v\d+\.\d+\.\d+$') { throw 'Expected a vX.Y.Z tag' }
function Read-ReleaseAssets {
    $result = gh api --paginate "repos/$repo/releases/$releaseId/assets?per_page=100" --jq '.[] | [.name, .digest] | @tsv'
    if ($LASTEXITCODE) { throw 'Could not list release assets' }
    $map = @{}
    foreach ($row in $result) {
        $name, $digest = $row -split "`t"
        $map[$name] = $digest
    }
    return $map
}
$releaseId = gh api "repos/$repo/releases/tags/$Tag" --jq '.id'
if ($LASTEXITCODE -or $releaseId -notmatch '^\d+$') { throw 'Could not find release' }
$assets = Read-ReleaseAssets
$catalog = Join-Path $Library 'core/catalog.json'
if ($assets['catalog.json'] -ne "sha256:$((Get-FileHash -LiteralPath $catalog).Hash)") {
    throw 'The local catalog differs from the release. Check the tag and library path.'
}
$packages = @(Get-Content -Raw -LiteralPath $catalog | ConvertFrom-Json | Where-Object kind -eq content)
if (!$packages.Count) { throw 'No content packages found' }
$missing = @()
foreach ($item in $packages) {
    $name = $item.entry
    if ($name -cnotmatch '^bs-[a-z0-9_-]+\.zip$' -or $item.sha256 -notmatch '^[a-f0-9]{64}$') { throw "Invalid entry $name" }
    if ($assets.ContainsKey($name)) {
        if ($assets[$name] -ne "sha256:$($item.sha256)") { throw "Remote digest mismatch $name" }
        continue
    }
    $missing += $name
    if (!$UploadMissing) { continue }
    $file = Join-Path $Library "assets/$name"
    if ((Get-FileHash -LiteralPath $file).Hash -ne $item.sha256) { throw "Local digest mismatch $name" }
    gh release upload $Tag $file --repo $repo
    if ($LASTEXITCODE) { throw "Failed to upload $name. Rerun to resume." }
}
if ($missing.Count -and !$UploadMissing) {
    $missing
    throw "$($missing.Count) missing of $($packages.Count)"
}
if ($UploadMissing) {
    $assets = Read-ReleaseAssets
    foreach ($item in $packages) {
        if ($assets[$item.entry] -ne "sha256:$($item.sha256)") { throw "Verification failed for $($item.entry)" }
    }
}
Write-Host "Verified $($packages.Count) Black Sea packages on $repo $Tag"

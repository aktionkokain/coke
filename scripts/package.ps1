# Build and verify the core proxy and default config.
param(
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "names.ps1")
$names = Get-CokeNames

$root = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
$published = Join-Path $root "dist"
$work = Join-Path $root (".coke-package-" + [guid]::NewGuid().ToString("N"))
$dist = Join-Path $work "release"
$target = Join-Path $root "target\i686-pc-windows-msvc\release"
$dll = Join-Path $target $names.proxy_dll

if (-not $SkipBuild) {
    & (Join-Path $PSScriptRoot "build.ps1")
    if ($LASTEXITCODE -ne 0) { throw "build failed" }
}

if (-not (Test-Path -LiteralPath $dll)) {
    throw "Missing $dll. Run scripts\build.ps1 first."
}

New-Item -ItemType Directory -Path $dist -Force | Out-Null
$backup = Join-Path $work "previous"
try {

    Copy-Item $dll (Join-Path $dist $names.proxy_dll) -Force
    Copy-Item (Join-Path $root $names.config_file) (Join-Path $dist $names.config_file) -Force

    Get-ChildItem -LiteralPath $dist -File | Sort-Object Name | ForEach-Object {
        "{0}  {1}" -f (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.Name
    } | Set-Content -LiteralPath (Join-Path $dist "SHA256SUMS.txt") -Encoding ascii

    if (Test-Path -LiteralPath $published) {
        if ((Get-Item -LiteralPath $published -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Release destination is a reparse point: $published"
        }
        [IO.Directory]::Move($published, $backup)
    }
    try {
        [IO.Directory]::Move($dist, $published)
    } catch {
        if (Test-Path -LiteralPath $backup) { [IO.Directory]::Move($backup, $published) }
        throw
    }
    Write-Host "Verified release layout in $published"
} finally {
    $resolvedWork = (Resolve-Path -LiteralPath $work).ProviderPath
    $workName = [IO.Path]::GetFileName($resolvedWork)
    if ([IO.Path]::GetDirectoryName($resolvedWork) -eq $root -and $workName -match '^\.coke-package-[0-9a-f]{32}$') {
        if ((Test-Path -LiteralPath $dist) -and (Test-Path -LiteralPath $backup)) {
            Write-Warning "Previous release is still at $backup"
        } else {
            Remove-Item -LiteralPath $resolvedWork -Recurse -Force
        }
    }
}

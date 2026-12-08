param(
    [switch]$Deploy
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root "src"
$pkg = Get-ChildItem -Path $root -Directory |
    Where-Object { Test-Path (Join-Path $_.FullName "mod.json") } |
    Select-Object -First 1
if ($null -eq $pkg) {
    throw "mod package folder not found"
}
$pkgPath = $pkg.FullName

Push-Location $src
try {
    dotnet build -c Release --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "build failed"
    }
}
finally {
    Pop-Location
}

if (-not (Test-Path (Join-Path $pkgPath "ModMessageHub.dll"))) {
    throw "ModMessageHub.dll not found"
}
Write-Host "mod package: $pkgPath"

if ($Deploy) {
    $gameMods = "D:\G\Worst Class Ever\Worst Class Ever\Mods"
    if (-not (Test-Path $gameMods)) {
        throw "game Mods directory not found: $gameMods"
    }
    $target = Join-Path $gameMods $pkg.Name
    New-Item -ItemType Directory -Force -Path $target | Out-Null
    Copy-Item -Path (Join-Path $pkgPath "*") -Destination $target -Recurse -Force
    Write-Host "deployed to: $target"
}

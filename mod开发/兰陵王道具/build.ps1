param(
    [switch]$Deploy
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root "src"
$pkg = Join-Path $root "兰陵王道具"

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

if (-not (Test-Path (Join-Path $pkg "LanlingStealth.dll"))) {
    throw "LanlingStealth.dll not found"
}
Write-Host "mod package: $pkg"

if ($Deploy) {
    $gameMods = "D:\G\Worst Class Ever\Worst Class Ever\Mods"
    if (-not (Test-Path $gameMods)) {
        throw "game Mods directory not found: $gameMods"
    }
    $target = Join-Path $gameMods "兰陵王道具"
    New-Item -ItemType Directory -Force -Path $target | Out-Null
    Copy-Item -Path (Join-Path $pkg "*") -Destination $target -Recurse -Force
    Write-Host "deployed to: $target"
}

param(
    [switch]$Deploy
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root "src"
$pkg = Join-Path $root "多角色切换键"

Push-Location $src
try {
    dotnet build -c Release --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "编译失败"
    }
}
finally {
    Pop-Location
}

if (-not (Test-Path (Join-Path $pkg "MultiRoleKey.dll"))) {
    throw "未找到输出 MultiRoleKey.dll"
}
Write-Host "mod package: $pkg"

if ($Deploy) {
    $gameMods = "D:\G\Worst Class Ever\Worst Class Ever\Mods"
    if (-not (Test-Path $gameMods)) {
        throw "未找到游戏 Mods 目录：$gameMods"
    }
    $target = Join-Path $gameMods "多角色切换键"
    New-Item -ItemType Directory -Force -Path $target | Out-Null
    Copy-Item -Path (Join-Path $pkg "*") -Destination $target -Recurse -Force
    Write-Host "deployed to: $target"
}

param(
    [switch]$Deploy
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root "src"
$pkg = Join-Path $root "Claude"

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

if (-not (Test-Path (Join-Path $pkg "ClaudeMod.dll"))) {
    throw "未找到输出 ClaudeMod.dll"
}

$overrides = Join-Path $pkg "Overrides\Assets\Pack\Data\Config"
New-Item -ItemType Directory -Force -Path $overrides | Out-Null
Copy-Item -LiteralPath (Join-Path $root "Overrides\Assets\Pack\Data\Config\tbunit.json") -Destination $overrides -Force
Copy-Item -LiteralPath (Join-Path $src "claude.mesh") -Destination $pkg -Force
Get-ChildItem -Path $src -Filter "claude_tex*.png" | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination $pkg -Force
}
Copy-Item -LiteralPath (Join-Path $root "mod.json") -Destination $pkg -Force
Write-Host "mod package: $pkg"

if ($Deploy) {
    $gameMods = "D:\G\Worst Class Ever\Worst Class Ever\Mods"
    if (-not (Test-Path $gameMods)) {
        throw "未找到游戏 Mods 目录：$gameMods"
    }
    $target = Join-Path $gameMods "Claude"
    New-Item -ItemType Directory -Force -Path $target | Out-Null
    Copy-Item -Path (Join-Path $pkg "*") -Destination $target -Recurse -Force
    Write-Host "deployed to: $target"
}

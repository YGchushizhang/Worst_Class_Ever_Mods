param(
    [switch]$Deploy
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root "src"
$pkg = Join-Path $root "梁武锋老师"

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

if (-not (Test-Path (Join-Path $pkg "LiangWufeng.dll"))) {
    throw "未找到输出 LiangWufeng.dll"
}

$overrides = Join-Path $pkg "Overrides\Assets\Pack\Data\Config"
New-Item -ItemType Directory -Force -Path $overrides | Out-Null
Copy-Item -LiteralPath (Join-Path $root "Overrides\Assets\Pack\Data\Config\tbunit.json") -Destination $overrides -Force
Copy-Item -LiteralPath (Join-Path $src "model.mesh") -Destination $pkg -Force
Copy-Item -LiteralPath (Join-Path $src "model.jpg") -Destination $pkg -Force
Copy-Item -LiteralPath (Join-Path $src "punch.pose") -Destination $pkg -Force
Copy-Item -LiteralPath (Join-Path $src "punch_verts.bin") -Destination $pkg -Force
Copy-Item -LiteralPath (Join-Path $src "exercise_verts.bin") -Destination $pkg -Force
if (Test-Path (Join-Path $src "walk_verts.bin")) {
    Copy-Item -LiteralPath (Join-Path $src "walk_verts.bin") -Destination $pkg -Force
}
foreach ($fx in @("shark.mesh", "fish.mesh", "shield.mesh", "shark_tex.png", "fx_hex.png", "fx_noise.png",
        "fx_caustics.png", "fx_text.png", "fx_flame.png", "fx_flame2.png", "fx_flame3.png", "wufeng_fire", "fire_orb.bin", "fire_body.bin", "fire_hands.bin", "fire_anchors.bin")) {
    $p = Join-Path $src $fx
    if (Test-Path $p) {
        Copy-Item -LiteralPath $p -Destination $pkg -Force
    }
}
Copy-Item -LiteralPath (Join-Path $root "mod.json") -Destination $pkg -Force
Write-Host "mod package: $pkg"

if ($Deploy) {
    $gameMods = "D:\G\Worst Class Ever\Worst Class Ever\Mods"
    if (-not (Test-Path $gameMods)) {
        throw "未找到游戏 Mods 目录：$gameMods"
    }
    $target = Join-Path $gameMods "梁武锋老师"
    New-Item -ItemType Directory -Force -Path $target | Out-Null
    Copy-Item -Path (Join-Path $pkg "*") -Destination $target -Recurse -Force
    Write-Host "deployed to: $target"
}

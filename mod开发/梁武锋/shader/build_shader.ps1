param(
    [string]$UnityEditor = "D:\Unity\Program_files\unity\hub\editor\2021.3.45f2c1\Editor\Unity.exe",
    [string]$ProjectPath = "D:\G\WuFengShaderBuild"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path (Split-Path -Parent $root) "src"
$utf8 = New-Object System.Text.UTF8Encoding($false)

if (-not (Test-Path $UnityEditor)) {
    throw "Unity editor not found: $UnityEditor"
}

# Minimal project skeleton (keep existing files)
New-Item -ItemType Directory -Force -Path (Join-Path $ProjectPath "Assets\WuFengFire\Editor") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $ProjectPath "ProjectSettings") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $ProjectPath "Packages") | Out-Null
$versionFile = Join-Path $ProjectPath "ProjectSettings\ProjectVersion.txt"
if (-not (Test-Path $versionFile)) {
    [System.IO.File]::WriteAllText($versionFile, "m_EditorVersion: 2021.3.45f2c1`n", $utf8)
}
$manifestFile = Join-Path $ProjectPath "Packages\manifest.json"
if (-not (Test-Path $manifestFile)) {
    $manifest = "{`n  `"dependencies`": {`n    `"com.unity.modules.assetbundle`": `"1.0.0`",`n    `"com.unity.modules.imageconversion`": `"1.0.0`",`n    `"com.unity.modules.imgui`": `"1.0.0`",`n    `"com.unity.modules.jsonserialize`": `"1.0.0`",`n    `"com.unity.modules.physics`": `"1.0.0`",`n    `"com.unity.modules.ui`": `"1.0.0`"`n  }`n}`n"
    [System.IO.File]::WriteAllText($manifestFile, $manifest, $utf8)
}

Copy-Item -LiteralPath (Join-Path $root "WuFengFire.shader") -Destination (Join-Path $ProjectPath "Assets\WuFengFire") -Force
Copy-Item -LiteralPath (Join-Path $root "BuildFireBundle.cs") -Destination (Join-Path $ProjectPath "Assets\WuFengFire\Editor") -Force

$log = Join-Path $ProjectPath "build.log"
$outDir = Join-Path $ProjectPath "AssetBundles"
if (Test-Path $outDir) {
    Remove-Item -Recurse -Force $outDir
}
$proc = Start-Process -FilePath $UnityEditor -ArgumentList @(
    "-batchmode", "-nographics", "-quit",
    "-projectPath", $ProjectPath,
    "-executeMethod", "BuildFireBundle.Build",
    "-logFile", $log
) -Wait -PassThru -NoNewWindow
if ($proc.ExitCode -ne 0) {
    throw "AssetBundle build failed, log: $log"
}

$bundle = Join-Path $ProjectPath "AssetBundles\wufeng_fire"
if (-not (Test-Path $bundle)) {
    throw "AssetBundle not generated: $bundle (see $log)"
}
Copy-Item -LiteralPath $bundle -Destination (Join-Path $src "wufeng_fire") -Force
Write-Host "shader bundle: $bundle"

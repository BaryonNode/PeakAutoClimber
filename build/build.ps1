# Build PeakAutoClimber + NumberryHide for PEAK.
# Works with the offline .NET Framework compiler (C# 5) - no SDK required.
#
# Usage:
#   powershell -ExecutionPolicy Bypass -File build\build.ps1
#
# Requirements:
#   - PEAK installed (edit $gameDir if it is not at the default Steam path)
#   - BepInEx 5 installed in the PEAK folder (BepInEx\core\BepInEx.dll must exist)
#   - The "Numberry" (stamina numbers) mod installed in BepInEx\plugins
#     (only needed for the optional NumberryHide.dll companion build)
#   - .NET Framework 4.x csc.exe (ships with Windows)

param(
    [string]$gameDir = 'D:\steam\steamapps\common\PEAK'
)

$ErrorActionPreference = 'Stop'

$projRoot   = Split-Path $PSScriptRoot -Parent
$srcDir     = Join-Path $projRoot 'src'
$distDir    = Join-Path $projRoot 'dist'
$buildDir   = $PSScriptRoot
$csc        = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'

if (-not (Test-Path $csc)) { Write-Error "csc.exe not found: $csc"; exit 1 }
if (-not (Test-Path (Join-Path $gameDir 'BepInEx\core\BepInEx.dll'))) {
    Write-Error "BepInEx not found under $gameDir - edit `$gameDir or install BepInEx first."
    exit 1
}

function Build-Plugin([string]$src, [string]$dllName, [string[]]$extraRefs) {
    $out = Join-Path $distDir $dllName
    Remove-Item $out -ErrorAction SilentlyContinue
    $lines = New-Object System.Collections.Generic.List[string]
    $lines.Add('/nologo')
    $lines.Add('/target:library')
    $lines.Add('/langversion:5')
    $lines.Add('/optimize+')
    $lines.Add('/out:' + $out)
    $lines.Add('/r:' + (Join-Path $gameDir 'BepInEx\core\BepInEx.dll'))
    $lines.Add('/r:' + (Join-Path $gameDir 'BepInEx\core\0Harmony.dll'))
    foreach ($r in $extraRefs) { $lines.Add('/r:' + $r) }
    Get-ChildItem (Join-Path $gameDir 'PEAK_Data\Managed') -Filter *.dll | ForEach-Object {
        # Exclude framework assemblies that csc auto-references (CS1703 duplicates).
        # Keep netstandard.dll: game assemblies depend on it (CS0012 otherwise).
        if ($_.Name -notmatch '^(mscorlib|System).*\.dll$') { $lines.Add('/r:' + $_.FullName) }
    }
    $lines.Add($src)
    $rsp = Join-Path $buildDir ($dllName + '.rsp')
    [System.IO.File]::WriteAllLines($rsp, $lines, [System.Text.Encoding]::ASCII)
    Write-Output "=== building $dllName ==="
    & $csc "@$rsp" 2>&1 | Select-Object -First 60
    if (Test-Path $out) {
        Write-Output "BUILD_OK: $out ($((Get-Item $out).Length) bytes)"
    } else {
        Write-Error "BUILD_FAILED: $dllName"
        exit 1
    }
}

# Main mod - always built.
Build-Plugin (Join-Path $srcDir 'PeakAutoClimber.cs') 'PeakAutoClimber.dll' @()

# NumberryHide companion - optional; requires the Numberry mod to compile against.
# Match by assembly name (the file may be named in Chinese, e.g. "数字显示.dll").
$numberry = $null
Get-ChildItem (Join-Path $gameDir 'BepInEx\plugins') -Filter '*.dll' -ErrorAction SilentlyContinue | ForEach-Object {
    try {
        $an = [System.Reflection.AssemblyName]::GetAssemblyName($_.FullName)
        if ($an.Name -match 'numberry') { $numberry = $_ }
    } catch {}
}
if ($numberry) {
    $numberryCopy = Join-Path $buildDir 'numberry-ref.dll'
    Copy-Item $numberry.FullName $numberryCopy -Force
    Build-Plugin (Join-Path $srcDir 'NumberryHide.cs') 'NumberryHide.dll' @($numberryCopy)
} else {
    Write-Warning "Numberry mod not found in BepInEx\plugins - skipping NumberryHide build. Install the 'Numberry' mod to build it."
}

Write-Output "ALL_BUILDS_DONE - outputs in $distDir"

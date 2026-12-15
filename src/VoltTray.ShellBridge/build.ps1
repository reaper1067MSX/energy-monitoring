[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$Platform = "x64"
)

$ErrorActionPreference = "Stop"

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
if (-not (Test-Path $vswhere)) {
    throw "vswhere.exe not found. Visual Studio Build Tools with C++ workload are required."
}

$vsPath = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if ([string]::IsNullOrWhiteSpace($vsPath)) {
    throw "MSVC x64 C++ Build Tools not found via vswhere.exe."
}

$vcvars = Join-Path $vsPath "VC\Auxiliary\Build\vcvars64.bat"
if (-not (Test-Path $vcvars)) {
    throw "vcvars64.bat not found at $vcvars"
}

$outDir = Join-Path $PSScriptRoot "bin\$Platform\$Configuration"
$objDir = Join-Path $PSScriptRoot "obj\$Platform\$Configuration"
New-Item -ItemType Directory -Path $outDir -Force | Out-Null
New-Item -ItemType Directory -Path $objDir -Force | Out-Null

$outDll = Join-Path $outDir "VoltTray.ShellBridge.dll"
$defFile = Join-Path $PSScriptRoot "ShellBridge.def"
$sources = @(
    (Join-Path $PSScriptRoot "DllMain.cpp"),
    (Join-Path $PSScriptRoot "VisualTreeWatcher.cpp")
)

$optFlags = if ($Configuration -eq "Debug") { "/Od /Zi /MTd" } else { "/O2 /MT /DNDEBUG" }
$srcArgs = ($sources | ForEach-Object { "`"$_`"" }) -join " "
$cmd = "call `"$vcvars`" >nul && cl.exe /nologo /std:c++20 /EHsc /W4 /WX $optFlags /DWIN32_LEAN_AND_MEAN /DNOMINMAX /Fo`"$objDir\\`" /Fe`"$outDll`" $srcArgs /link /DLL /DEF:`"$defFile`" windowsapp.lib ole32.lib user32.lib"

Write-Host "Building VoltTray.ShellBridge.dll ($Configuration|$Platform)..."
& cmd.exe /c $cmd
if ($LASTEXITCODE -ne 0) {
    throw "VoltTray.ShellBridge.dll build failed with exit code $LASTEXITCODE"
}

Write-Host "Built: $outDll"

[CmdletBinding()]
param(
    [string]$Version = "1.0.0",
    [string]$OutputRoot = "artifacts/release",
    [switch]$SkipInstaller,
    [switch]$Velopack
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$resolvedOutputRoot = if ([System.IO.Path]::IsPathRooted($OutputRoot)) {
    $OutputRoot
} else {
    Join-Path $repoRoot $OutputRoot
}

$publishDir = Join-Path $resolvedOutputRoot "publish-win-x64"
if (Test-Path $publishDir) {
    Remove-Item -Path $publishDir -Recurse -Force
}

New-Item -ItemType Directory -Path $resolvedOutputRoot -Force | Out-Null

$shellBridgeBuild = Join-Path $repoRoot "src\VoltTray.ShellBridge\build.ps1"
$shellBridgeDll = Join-Path $repoRoot "src\VoltTray.ShellBridge\bin\x64\Release\VoltTray.ShellBridge.dll"
if (Test-Path $shellBridgeBuild) {
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path $vswhere) {
        $hasVcTools = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
        if (-not [string]::IsNullOrWhiteSpace($hasVcTools)) {
            & $shellBridgeBuild -Configuration Release -Platform x64
        }
    }
}

$csproj = Join-Path $repoRoot "src\VoltTray\VoltTray.csproj"
Write-Host "Publishing VoltTray v$Version (win-x64, self-contained ReadyToRun) to $publishDir..."
& dotnet publish $csproj `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishReadyToRun=true `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -p:Version=$Version `
    -o $publishDir

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

Get-ChildItem -Path $publishDir -Filter "*.pdb" -Recurse -File | Remove-Item -Force

$exePath = Join-Path $publishDir "VoltTray.exe"
if (-not (Test-Path $exePath)) {
    throw "Expected published binary not found: $exePath"
}

$signThumbprint = $env:VOLTTRAY_SIGN_CERT_THUMBPRINT
if (-not [string]::IsNullOrWhiteSpace($signThumbprint)) {
    $signtool = Get-Command signtool.exe -ErrorAction SilentlyContinue
    if ($null -eq $signtool) {
        throw "VOLTTRAY_SIGN_CERT_THUMBPRINT is set, but signtool.exe was not found on PATH."
    }

    & $signtool.Source sign /sha1 $signThumbprint /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 $exePath
    if ($LASTEXITCODE -ne 0) {
        throw "signtool failed for $exePath with exit code $LASTEXITCODE"
    }
}

$checksumTargets = @($exePath)

$vpk = Get-Command vpk -ErrorAction SilentlyContinue
if ($Velopack -and $null -eq $vpk) {
    throw "Velopack CLI (vpk) not found. Install via 'dotnet tool install -g vpk'."
}

if ($Velopack -or $null -ne $vpk) {
    $velopackDir = Join-Path $resolvedOutputRoot "velopack"
    $iconPath = Join-Path $repoRoot "Assets\icons\volttray.ico"
    $splashPath = Join-Path $repoRoot "Assets\icons\volttray-splash.png"
    New-Item -ItemType Directory -Path $velopackDir -Force | Out-Null
    Write-Host "Packing Velopack release VoltTray.App v$Version to $velopackDir..."
    & $vpk.Source pack `
        --packId "VoltTray.App" `
        --packTitle "VoltTray" `
        --packVersion $Version `
        --packDir $publishDir `
        --mainExe "VoltTray.exe" `
        --icon $iconPath `
        --splashImage $splashPath `
        --splashProgressColor "#4EC49A" `
        --outputDir $velopackDir

    if ($LASTEXITCODE -ne 0) {
        throw "vpk pack failed with exit code $LASTEXITCODE"
    }

    $checksumTargets += Get-ChildItem -Path $velopackDir -File | Where-Object {
        $_.Extension -in @(".exe", ".nupkg", ".json")
    } | Select-Object -ExpandProperty FullName
}

if (-not $SkipInstaller) {
    $iscc = Get-Command iscc.exe -ErrorAction SilentlyContinue
    if ($null -eq $iscc) {
        $isccCandidates = @(
            "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
            "${env:ProgramFiles}\Inno Setup 6\ISCC.exe",
            "${env:LOCALAPPDATA}\Programs\Inno Setup 6\ISCC.exe"
        )
        foreach ($candidate in $isccCandidates) {
            if (Test-Path $candidate) {
                $iscc = Get-Command $candidate
                break
            }
        }
    }

    if ($null -eq $iscc) {
        throw "Inno Setup compiler (iscc.exe) not found. Install Inno Setup 6 or pass -SkipInstaller."
    }

    $issPath = Join-Path $PSScriptRoot "VoltTray.iss"
    Write-Host "Building Inno Setup installer from $issPath..."
    & $iscc.Source "/DMyAppVersion=$Version" "/DPublishDir=$publishDir" "/DOutputDir=$resolvedOutputRoot" $issPath
    if ($LASTEXITCODE -ne 0) {
        throw "iscc.exe failed with exit code $LASTEXITCODE"
    }

    $installerExe = Join-Path $resolvedOutputRoot "VoltTray-Setup-$Version-win-x64.exe"
    if (Test-Path $installerExe) {
        if (-not [string]::IsNullOrWhiteSpace($signThumbprint) -and $null -ne $signtool) {
            & $signtool.Source sign /sha1 $signThumbprint /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 $installerExe
            if ($LASTEXITCODE -ne 0) {
                throw "signtool failed for $installerExe with exit code $LASTEXITCODE"
            }
        }
        $checksumTargets += $installerExe
    }
}

$checksumPath = Join-Path $resolvedOutputRoot "SHA256SUMS.txt"
$checksumLines = foreach ($target in $checksumTargets) {
    $hash = (Get-FileHash -Path $target -Algorithm SHA256).Hash.ToLowerInvariant()
    $name = Split-Path -Leaf $target
    "$hash  $name"
}
$checksumLines | Set-Content -Path $checksumPath -Encoding ASCII

Write-Host "Release artifacts ready in $resolvedOutputRoot"
Get-Content $checksumPath

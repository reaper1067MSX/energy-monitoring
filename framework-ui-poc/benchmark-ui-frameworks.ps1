[CmdletBinding()]
param(
    [int]$StandbySeconds = 600,
    [int]$Cycles = 20,
    [int]$SettleSeconds = 30,
    [string[]]$Targets = @('Baseline', 'Avalonia-Software', 'Avalonia-GPU', 'WebView2-OnDemand', 'WPF-Fluent'),
    [switch]$SkipPublish,
    [string]$OutputDir = '',
    [string]$DemoDate = (Get-Date -Format 'yyyy-MM-dd')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $PSScriptRoot 'benchmarks'
}

if (-not ([System.Management.Automation.PSTypeName]'Win32.GuiCounters').Type) {
    Add-Type -Namespace Win32 -Name GuiCounters -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern uint GetGuiResources(System.IntPtr hProcess, uint uiFlags);
'@
}

$PocRoot = $PSScriptRoot
$CpuCoreCount = [Math]::Max(1, [Environment]::ProcessorCount)
$CanonicalOrder = @('Baseline', 'Avalonia-Software', 'Avalonia-GPU', 'WebView2-OnDemand', 'WPF-Fluent', 'MewUI-MewCharts', 'MewUI-ScottPlot')

New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

function Get-TargetConfig {
    param([string]$TargetName)

    switch ($TargetName) {
        'Baseline' {
            return [ordered]@{
                Name = 'Baseline'
                ProjectPath = Join-Path $PocRoot 'VoltTray.Poc.Baseline\VoltTray.Poc.Baseline.csproj'
                PublishDir = Join-Path $PocRoot 'VoltTray.Poc.Baseline\bin\publish'
                PublishDirSecondary = $null
                ExeName = 'VoltTray.Poc.Baseline.exe'
                ExtraArgs = @()
                PublishMode = 'Baseline'
                PackagingNote = 'Self-contained single-file (uncompressed; wraps src/VoltTray.UI Win32 + SkiaSharp)'
                HasExternalRuntime = $false
                IsNativeAot = $false
            }
        }
        'Avalonia-Software' {
            return [ordered]@{
                Name = 'Avalonia-Software'
                ProjectPath = Join-Path $PocRoot 'VoltTray.Poc.Avalonia\VoltTray.Poc.Avalonia.csproj'
                PublishDir = Join-Path $PocRoot 'VoltTray.Poc.Avalonia\bin\publish-trimmed'
                PublishDirSecondary = Join-Path $PocRoot 'VoltTray.Poc.Avalonia\bin\publish-untrimmed'
                ExeName = 'VoltTray.Poc.Avalonia.exe'
                ExtraArgs = @('--software')
                PublishMode = 'Avalonia'
                PackagingNote = 'Self-contained trimmed single-file (EnableAotAnalyzer=true; PublishAot skipped on host without MSVC link.exe)'
                HasExternalRuntime = $false
                IsNativeAot = $false
            }
        }
        'Avalonia-GPU' {
            return [ordered]@{
                Name = 'Avalonia-GPU'
                ProjectPath = Join-Path $PocRoot 'VoltTray.Poc.Avalonia\VoltTray.Poc.Avalonia.csproj'
                PublishDir = Join-Path $PocRoot 'VoltTray.Poc.Avalonia\bin\publish-trimmed'
                PublishDirSecondary = Join-Path $PocRoot 'VoltTray.Poc.Avalonia\bin\publish-untrimmed'
                ExeName = 'VoltTray.Poc.Avalonia.exe'
                ExtraArgs = @('--gpu')
                PublishMode = 'Avalonia'
                PackagingNote = 'Self-contained trimmed single-file (same binary as Avalonia-Software; Win32RenderingMode.AngleEgl)'
                HasExternalRuntime = $false
                IsNativeAot = $false
            }
        }
        'WebView2-OnDemand' {
            return [ordered]@{
                Name = 'WebView2-OnDemand'
                ProjectPath = Join-Path $PocRoot 'VoltTray.Poc.WebView2\VoltTray.Poc.WebView2.csproj'
                PublishDir = Join-Path $PocRoot 'VoltTray.Poc.WebView2\bin\publish'
                PublishDirSecondary = $null
                ExeName = 'VoltTray.Poc.WebView2.exe'
                ExtraArgs = @()
                PublishMode = 'WebView2'
                PackagingNote = 'Self-contained compressed single-file + external Evergreen Edge WebView2 Runtime dependency'
                HasExternalRuntime = $true
                IsNativeAot = $false
            }
        }
        'WPF-Fluent' {
            return [ordered]@{
                Name = 'WPF-Fluent'
                ProjectPath = Join-Path $PocRoot 'VoltTray.Poc.Wpf\VoltTray.Poc.Wpf.csproj'
                PublishDir = Join-Path $PocRoot 'VoltTray.Poc.Wpf\bin\publish'
                PublishDirSecondary = $null
                ExeName = 'VoltTray.Poc.Wpf.exe'
                ExtraArgs = @()
                PublishMode = 'Wpf'
                PackagingNote = 'Self-contained compressed single-file (PublishAot/PublishTrimmed unsupported in WPF)'
                HasExternalRuntime = $false
                IsNativeAot = $false
            }
        }
        'MewUI-MewCharts' {
            return [ordered]@{
                Name = 'MewUI-MewCharts'
                ProjectPath = Join-Path $PocRoot 'VoltTray.Poc.MewUI\VoltTray.Poc.MewUI.csproj'
                PublishDir = Join-Path $PocRoot 'VoltTray.Poc.MewUI\bin\publish-mewcharts'
                PublishDirSecondary = $null
                ExeName = 'VoltTray.Poc.MewUI.exe'
                ExtraArgs = @()
                PublishMode = 'MewUiMewCharts'
                PackagingNote = 'Self-contained trimmed single-file (MewCharts + zero SkiaSharp; EnableAotAnalyzer=true)'
                HasExternalRuntime = $false
                IsNativeAot = $false
            }
        }
        'MewUI-ScottPlot' {
            return [ordered]@{
                Name = 'MewUI-ScottPlot'
                ProjectPath = Join-Path $PocRoot 'VoltTray.Poc.MewUI\VoltTray.Poc.MewUI.csproj'
                PublishDir = Join-Path $PocRoot 'VoltTray.Poc.MewUI\bin\publish-scottplot'
                PublishDirSecondary = $null
                ExeName = 'VoltTray.Poc.MewUI.exe'
                ExtraArgs = @()
                PublishMode = 'MewUiScottPlot'
                PackagingNote = 'Self-contained trimmed single-file (ScottPlot 5 + SkiaSharp; EnableAotAnalyzer=true)'
                HasExternalRuntime = $false
                IsNativeAot = $false
            }
        }
        default {
            throw "Unknown target '$TargetName'. Valid targets: $($CanonicalOrder -join ', ')"
        }
    }
}

$PublishedCache = @{}

function Invoke-TargetPublish {
    param([System.Collections.IDictionary]$Config)

    $cacheKey = $Config.PublishMode
    if (-not $SkipPublish -and -not $PublishedCache.ContainsKey($cacheKey)) {
        Write-Host "[Phase A] Publishing $($Config.Name) ($($Config.PublishMode))..." -ForegroundColor Cyan
        if (Test-Path $Config.PublishDir) {
            Remove-Item -Path $Config.PublishDir -Recurse -Force
        }

        switch ($Config.PublishMode) {
            'Baseline' {
                & dotnet publish $Config.ProjectPath -c Release -r win-x64 --self-contained true `
                    -p:PublishSingleFile=true -p:DebugType=none -p:CopyOutputSymbolsToPublishDirectory=false `
                    -o $Config.PublishDir | Out-Host
                if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed for $($Config.Name) (exit $LASTEXITCODE)" }
            }
            'Avalonia' {
                & dotnet publish $Config.ProjectPath -c Release -r win-x64 --self-contained true `
                    -p:PublishSingleFile=true -p:PublishTrimmed=true -p:IncludeNativeLibrariesForSelfExtract=true `
                    -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:CopyOutputSymbolsToPublishDirectory=false `
                    -p:EnableAotAnalyzer=true -o $Config.PublishDir | Out-Host
                if ($LASTEXITCODE -ne 0) { throw "dotnet publish (trimmed) failed for $($Config.Name) (exit $LASTEXITCODE)" }

                if ($Config.PublishDirSecondary) {
                    if (Test-Path $Config.PublishDirSecondary) {
                        Remove-Item -Path $Config.PublishDirSecondary -Recurse -Force
                    }
                    & dotnet publish $Config.ProjectPath -c Release -r win-x64 --self-contained true `
                        -p:PublishSingleFile=true -p:DebugType=none -p:CopyOutputSymbolsToPublishDirectory=false `
                        -o $Config.PublishDirSecondary | Out-Host
                    if ($LASTEXITCODE -ne 0) { throw "dotnet publish (untrimmed) failed for $($Config.Name) (exit $LASTEXITCODE)" }
                }
            }
            'MewUiMewCharts' {
                & dotnet publish $Config.ProjectPath -c Release -r win-x64 --self-contained true `
                    -p:ChartEngine=MewCharts -p:PublishSingleFile=true -p:PublishTrimmed=true -p:IncludeNativeLibrariesForSelfExtract=true `
                    -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:CopyOutputSymbolsToPublishDirectory=false `
                    -p:EnableAotAnalyzer=true -o $Config.PublishDir | Out-Host
                if ($LASTEXITCODE -ne 0) { throw "dotnet publish (MewCharts) failed for $($Config.Name) (exit $LASTEXITCODE)" }
            }
            'MewUiScottPlot' {
                & dotnet publish $Config.ProjectPath -c Release -r win-x64 --self-contained true `
                    -p:ChartEngine=ScottPlot -p:PublishSingleFile=true -p:PublishTrimmed=true -p:IncludeNativeLibrariesForSelfExtract=true `
                    -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:CopyOutputSymbolsToPublishDirectory=false `
                    -p:EnableAotAnalyzer=true -o $Config.PublishDir | Out-Host
                if ($LASTEXITCODE -ne 0) { throw "dotnet publish (ScottPlot) failed for $($Config.Name) (exit $LASTEXITCODE)" }
            }
            default {
                & dotnet publish $Config.ProjectPath -c Release -r win-x64 --self-contained true -o $Config.PublishDir | Out-Host
                if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed for $($Config.Name) (exit $LASTEXITCODE)" }
            }
        }

        $PublishedCache[$cacheKey] = $true
    }

    $exePath = Join-Path $Config.PublishDir $Config.ExeName
    if (-not (Test-Path $exePath)) {
        throw "Published executable not found at '$exePath'. Run without -SkipPublish first."
    }

    $exeBytes = (Get-Item $exePath).Length
    $totalBytes = (Get-ChildItem -Path $Config.PublishDir -Recurse -File | Where-Object { $_.Extension -ne '.pdb' } | Measure-Object -Property Length -Sum).Sum
    if ($null -eq $totalBytes) { $totalBytes = 0L }

    $secondaryExeMB = $null
    $secondaryTotalMB = $null
    if ($Config.PublishDirSecondary -and (Test-Path $Config.PublishDirSecondary)) {
        $secExe = Join-Path $Config.PublishDirSecondary $Config.ExeName
        if (Test-Path $secExe) {
            $secondaryExeMB = [Math]::Round(((Get-Item $secExe).Length / 1MB), 2)
        }
        $secTotal = (Get-ChildItem -Path $Config.PublishDirSecondary -Recurse -File | Where-Object { $_.Extension -ne '.pdb' } | Measure-Object -Property Length -Sum).Sum
        if ($null -ne $secTotal) {
            $secondaryTotalMB = [Math]::Round(($secTotal / 1MB), 2)
        }
    }

    return [ordered]@{
        ExePath = $exePath
        MainExeBytes = [long]$exeBytes
        MainExeMB = [Math]::Round(($exeBytes / 1MB), 2)
        TotalPublishBytes = [long]$totalBytes
        TotalPublishMB = [Math]::Round(($totalBytes / 1MB), 2)
        SecondaryUntrimmedExeMB = $secondaryExeMB
        SecondaryUntrimmedTotalMB = $secondaryTotalMB
    }
}

function Get-ProcessTreeInfo {
    param([int]$RootPid)

    $allProcs = Get-CimInstance -ClassName Win32_Process -Property ProcessId, ParentProcessId, Name, CommandLine -ErrorAction SilentlyContinue
    if ($null -eq $allProcs) {
        return [ordered]@{
            Pids = @()
            TreeCount = 0
            ChildCount = 0
            Wv2ChildCount = 0
            ExplicitGpuChildCount = 0
            GpuOrWv2Count = 0
        }
    }

    $byPid = @{}
    $childrenByParent = @{}
    foreach ($p in $allProcs) {
        $pidInt = [int]$p.ProcessId
        $ppidInt = [int]$p.ParentProcessId
        $byPid[$pidInt] = $p
        if (-not $childrenByParent.ContainsKey($ppidInt)) {
            $childrenByParent[$ppidInt] = [System.Collections.Generic.List[object]]::new()
        }
        $childrenByParent[$ppidInt].Add($p)
    }

    $visited = [System.Collections.Generic.HashSet[int]]::new()
    $queue = [System.Collections.Generic.Queue[int]]::new()
    if ($byPid.ContainsKey($RootPid)) {
        [void]$visited.Add($RootPid)
        $queue.Enqueue($RootPid)
    }

    while ($queue.Count -gt 0) {
        $curr = $queue.Dequeue()
        if ($childrenByParent.ContainsKey($curr)) {
            foreach ($child in $childrenByParent[$curr]) {
                $childPid = [int]$child.ProcessId
                if ($visited.Add($childPid)) {
                    $queue.Enqueue($childPid)
                }
            }
        }
    }

    # Safeguard: catch any reparented msedgewebview2.exe tied to this root PID's userDataFolder
    $wv2Tag = "VoltTray.Poc.WebView2.$RootPid"
    foreach ($p in $allProcs) {
        if ($p.Name -ieq 'msedgewebview2.exe' -and $p.CommandLine -and $p.CommandLine.Contains($wv2Tag)) {
            [void]$visited.Add([int]$p.ProcessId)
        }
    }

    $wv2Count = 0
    $gpuCount = 0
    $gpuOrWv2Count = 0
    foreach ($tPid in $visited) {
        if ($tPid -eq $RootPid) { continue }
        $proc = $byPid[$tPid]
        $isWv2 = $proc.Name -ieq 'msedgewebview2.exe'
        $isGpuFlag = $proc.CommandLine -and ($proc.CommandLine -match '--type=gpu-process')
        if ($isWv2) { $wv2Count++ }
        if ($isGpuFlag) { $gpuCount++ }
        if ($isWv2 -or $isGpuFlag) { $gpuOrWv2Count++ }
    }

    $pidsArray = @($visited)
    $treeCount = $pidsArray.Count
    $childCount = [Math]::Max(0, $treeCount - ($(if ($visited.Contains($RootPid)) { 1 } else { 0 })))

    return [ordered]@{
        Pids = $pidsArray
        TreeCount = $treeCount
        ChildCount = $childCount
        Wv2ChildCount = $wv2Count
        ExplicitGpuChildCount = $gpuCount
        GpuOrWv2Count = $gpuOrWv2Count
    }
}

function Sample-TreeCounters {
    param([int[]]$Pids)

    if ($null -eq $Pids -or $Pids.Count -eq 0) {
        return $null
    }

    $filter = ($Pids | ForEach-Object { "IDProcess=$_" }) -join ' OR '
    $perfRows = @(Get-CimInstance -ClassName Win32_PerfFormattedData_PerfProc_Process -Filter $filter `
        -Property IDProcess, WorkingSetPrivate, WorkingSet, PrivateBytes, HandleCount -ErrorAction SilentlyContinue)

    $privateWsBytes = 0L
    $workingSetBytes = 0L
    $privateCommitBytes = 0L
    $handles = 0L

    foreach ($row in $perfRows) {
        $privateWsBytes += [long]$row.WorkingSetPrivate
        $workingSetBytes += [long]$row.WorkingSet
        $privateCommitBytes += [long]$row.PrivateBytes
        $handles += [long]$row.HandleCount
    }

    $gdiObjects = 0L
    $userObjects = 0L
    $cpuByPid = @{}
    foreach ($targetPid in $Pids) {
        try {
            $proc = Get-Process -Id $targetPid -ErrorAction SilentlyContinue
            if ($null -ne $proc -and -not $proc.HasExited) {
                $cpuByPid[$targetPid] = $proc.TotalProcessorTime.TotalSeconds
                $handle = $proc.Handle
                if ($handle -ne [IntPtr]::Zero) {
                    $gdiObjects += [long][Win32.GuiCounters]::GetGuiResources($handle, 0)
                    $userObjects += [long][Win32.GuiCounters]::GetGuiResources($handle, 1)
                }
            }
        }
        catch {
            # Process may have exited mid-sample; ignore safely.
        }
    }

    return [ordered]@{
        PerfRowCount = $perfRows.Count
        PrivateWsBytes = $privateWsBytes
        WorkingSetBytes = $workingSetBytes
        PrivateCommitBytes = $privateCommitBytes
        Handles = $handles
        GdiObjects = $gdiObjects
        UserObjects = $userObjects
        CpuByPid = $cpuByPid
    }
}

function Get-ToleranceBand {
    param(
        [string]$Metric,
        [double]$Value,
        [System.Collections.IDictionary]$Config = $null,
        [bool]$CompletedAll = $true
    )

    switch ($Metric) {
        'StandbyPrivateWsMB' {
            if ($Value -le 45.0) { return 'Target' }
            if ($Value -le 65.0) { return 'Acceptable' }
            return 'Kill'
        }
        'IdleCpuPct' {
            if ($Value -lt 0.5) { return 'Target' }
            if ($Value -le 2.0) { return 'Acceptable' }
            return 'Kill'
        }
        'IdleGpuProcesses' {
            if ($Value -eq 0) { return 'Target' }
            return 'Kill'
        }
        'FluencyMs' {
            if (-not $CompletedAll) { return 'Kill' }
            if ($Value -lt 50.0) { return 'Target' }
            if ($Value -le 120.0) { return 'Acceptable' }
            return 'Kill'
        }
        'Packaging' {
            if ($Config -and $Config.HasExternalRuntime) { return 'Kill' }
            if ($Config -and $Config.IsNativeAot) { return 'Target' }
            if ($Value -lt 35.0) { return 'Target' }
            return 'Acceptable'
        }
        default { return 'Unknown' }
    }
}

function Invoke-ColdStartPhase {
    param(
        [System.Collections.IDictionary]$Config,
        [string]$ExePath
    )

    Write-Host "[Phase B] Cold Start probes for $($Config.Name)..." -ForegroundColor Cyan
    $coldJson1 = Join-Path $OutputDir "$($Config.Name)-cold1.json"
    $coldJson2 = Join-Path $OutputDir "$($Config.Name)-cold2.json"
    $stdout1 = Join-Path $OutputDir "$($Config.Name)-cold1.stdout.log"
    $stderr1 = Join-Path $OutputDir "$($Config.Name)-cold1.stderr.log"
    $stdout2 = Join-Path $OutputDir "$($Config.Name)-cold2.stdout.log"
    $stderr2 = Join-Path $OutputDir "$($Config.Name)-cold2.stderr.log"

    $baseArgs = @($Config.ExtraArgs + @('--benchmark-cycles', '1', '--settle-seconds', '0', '--demo-date', $DemoDate))

    # Run 1 (cold / initial extract if first ever run)
    $sw1 = [Diagnostics.Stopwatch]::StartNew()
    $p1 = Start-Process -FilePath $ExePath -ArgumentList ($baseArgs + @('--output', $coldJson1)) -PassThru -RedirectStandardOutput $stdout1 -RedirectStandardError $stderr1
    $null = $p1.WaitForExit(120000)
    $sw1.Stop()
    if (-not $p1.HasExited) { $p1.Kill(); throw "Cold start run 1 timed out for $($Config.Name)" }
    $p1.WaitForExit()

    # Run 2 (warm extract cache, fresh cold process)
    $sw2 = [Diagnostics.Stopwatch]::StartNew()
    $p2 = Start-Process -FilePath $ExePath -ArgumentList ($baseArgs + @('--output', $coldJson2)) -PassThru -RedirectStandardOutput $stdout2 -RedirectStandardError $stderr2
    $null = $p2.WaitForExit(120000)
    $sw2.Stop()
    if (-not $p2.HasExited) { $p2.Kill(); throw "Cold start run 2 timed out for $($Config.Name)" }
    $p2.WaitForExit()

    $c1Open = $null
    if (Test-Path $coldJson1) {
        $j1 = Get-Content $coldJson1 -Raw | ConvertFrom-Json
        if (@($j1.cycles).Count -ge 1) { $c1Open = [double]$j1.cycles[0].openMs }
    }
    $c2Open = $null
    if (Test-Path $coldJson2) {
        $j2 = Get-Content $coldJson2 -Raw | ConvertFrom-Json
        if (@($j2.cycles).Count -ge 1) { $c2Open = [double]$j2.cycles[0].openMs }
    }

    return [ordered]@{
        FirstLaunchWallMs = [Math]::Round($sw1.Elapsed.TotalMilliseconds, 2)
        FirstLaunchCycle1OpenMs = $c1Open
        WarmExtractWallMs = [Math]::Round($sw2.Elapsed.TotalMilliseconds, 2)
        WarmExtractCycle1OpenMs = $c2Open
    }
}

function Invoke-StandbyPhase {
    param(
        [System.Collections.IDictionary]$Config,
        [string]$ExePath
    )

    Write-Host "[Phase C] Standby ${StandbySeconds}s for $($Config.Name)..." -ForegroundColor Cyan
    $standbyJson = Join-Path $OutputDir "$($Config.Name)-standby.json"
    $stdoutPath = Join-Path $OutputDir "$($Config.Name)-standby.stdout.log"
    $stderrPath = Join-Path $OutputDir "$($Config.Name)-standby.stderr.log"

    $argsList = @($Config.ExtraArgs + @('--standby', '--duration-seconds', "$StandbySeconds", '--interval-ms', '2000', '--demo-date', $DemoDate, '--output', $standbyJson))
    $swStart = [Diagnostics.Stopwatch]::StartNew()
    $proc = Start-Process -FilePath $ExePath -ArgumentList $argsList -PassThru -RedirectStandardOutput $stdoutPath -RedirectStandardError $stderrPath

    $waitIdleMs = $null
    try {
        if ($proc.WaitForInputIdle(10000)) {
            $waitIdleMs = [Math]::Round($swStart.Elapsed.TotalMilliseconds, 2)
        }
    }
    catch {
        $waitIdleMs = $null
    }

    $samples = [System.Collections.Generic.List[object]]::new()
    $prevCpuByPid = @{}
    $prevSampleSec = $null
    $watchdogSec = $StandbySeconds + 90
    $timedOut = $false

    while (-not $proc.HasExited) {
        $loopSw = [Diagnostics.Stopwatch]::StartNew()
        $elapsedSec = $swStart.Elapsed.TotalSeconds

        if ($elapsedSec -gt $watchdogSec) {
            $timedOut = $true
            try { $proc.Kill() } catch { }
            break
        }

        $tree = Get-ProcessTreeInfo -RootPid $proc.Id
        if ($tree.Pids.Count -gt 0) {
            $counters = Sample-TreeCounters -Pids $tree.Pids
            if ($null -ne $counters -and $counters.PerfRowCount -gt 0) {
                $intervalCpuPct = $null
                if ($null -ne $prevSampleSec) {
                    $dt = $elapsedSec - $prevSampleSec
                    if ($dt -gt 0.05) {
                        $deltaCpuSec = 0.0
                        foreach ($kv in $counters.CpuByPid.GetEnumerator()) {
                            $prevVal = if ($prevCpuByPid.ContainsKey($kv.Key)) { [double]$prevCpuByPid[$kv.Key] } else { 0.0 }
                            $diff = [double]$kv.Value - $prevVal
                            if ($diff -gt 0.0) { $deltaCpuSec += $diff }
                        }
                        $intervalCpuPct = ($deltaCpuSec / ($dt * $CpuCoreCount)) * 100.0
                    }
                }

                $prevCpuByPid = $counters.CpuByPid
                $prevSampleSec = $elapsedSec

                $totalCpuSec = 0.0
                foreach ($v in $counters.CpuByPid.Values) { $totalCpuSec += [double]$v }

                $samples.Add([pscustomobject]@{
                    ElapsedSec = [Math]::Round($elapsedSec, 2)
                    TreeCount = $tree.TreeCount
                    ChildCount = $tree.ChildCount
                    Wv2ChildCount = $tree.Wv2ChildCount
                    ExplicitGpuChildCount = $tree.ExplicitGpuChildCount
                    GpuOrWv2Count = $tree.GpuOrWv2Count
                    PrivateWsMB = [Math]::Round($counters.PrivateWsBytes / 1MB, 3)
                    TotalWsMB = [Math]::Round($counters.WorkingSetBytes / 1MB, 3)
                    PrivateCommitMB = [Math]::Round($counters.PrivateCommitBytes / 1MB, 3)
                    Handles = $counters.Handles
                    GdiObjects = $counters.GdiObjects
                    UserObjects = $counters.UserObjects
                    TotalCpuSec = $totalCpuSec
                    IntervalCpuPct = if ($null -ne $intervalCpuPct) { [Math]::Round($intervalCpuPct, 4) } else { $null }
                })
            }
        }

        $sleepMs = [Math]::Max(200, 2000 - [int]$loopSw.ElapsedMilliseconds)
        $null = $proc.WaitForExit($sleepMs)
    }

    $swStart.Stop()
    if (-not $timedOut) { $proc.WaitForExit() }
    $exitCode = if ($timedOut) { -1 } else { [int]$proc.ExitCode }

    $steadyWarmupCutoff = if ($StandbySeconds -ge 10) { 4.0 } else { 0.0 }
    $steadySamples = @($samples | Where-Object { $_.ElapsedSec -ge $steadyWarmupCutoff })
    if ($steadySamples.Count -eq 0) { $steadySamples = @($samples) }

    $avgPrivateWsMB = if ($steadySamples.Count -gt 0) { [Math]::Round((($steadySamples | Measure-Object -Property PrivateWsMB -Average).Average), 2) } else { 0.0 }
    $peakPrivateWsMB = if ($samples.Count -gt 0) { [Math]::Round((($samples | Measure-Object -Property PrivateWsMB -Maximum).Maximum), 2) } else { 0.0 }
    $endPrivateWsMB = if ($samples.Count -gt 0) { [Math]::Round($samples[-1].PrivateWsMB, 2) } else { 0.0 }
    $avgTotalWsMB = if ($steadySamples.Count -gt 0) { [Math]::Round((($steadySamples | Measure-Object -Property TotalWsMB -Average).Average), 2) } else { 0.0 }
    $avgPrivateCommitMB = if ($steadySamples.Count -gt 0) { [Math]::Round((($steadySamples | Measure-Object -Property PrivateCommitMB -Average).Average), 2) } else { 0.0 }

    $cpuSamples = @($steadySamples | Where-Object { $null -ne $_.IntervalCpuPct })
    $avgSampledCpuPct = if ($cpuSamples.Count -gt 0) { [Math]::Round((($cpuSamples | Measure-Object -Property IntervalCpuPct -Average).Average), 3) } else { 0.0 }
    $peakCpuPct = if ($cpuSamples.Count -gt 0) { [Math]::Round((($cpuSamples | Measure-Object -Property IntervalCpuPct -Maximum).Maximum), 3) } else { 0.0 }

    $cumulativeCpuPct = 0.0
    if ($steadySamples.Count -ge 2) {
        $dtSteady = $steadySamples[-1].ElapsedSec - $steadySamples[0].ElapsedSec
        if ($dtSteady -gt 0.5) {
            $dCpu = [Math]::Max(0.0, ($steadySamples[-1].TotalCpuSec - $steadySamples[0].TotalCpuSec))
            $cumulativeCpuPct = [Math]::Round((($dCpu / ($dtSteady * $CpuCoreCount)) * 100.0), 3)
        }
    }

    $peakChildCount = if ($samples.Count -gt 0) { [int]($samples | Measure-Object -Property ChildCount -Maximum).Maximum } else { 0 }
    $endChildCount = if ($samples.Count -gt 0) { [int]$samples[-1].ChildCount } else { 0 }
    $peakGpuOrWv2Count = if ($samples.Count -gt 0) { [int]($samples | Measure-Object -Property GpuOrWv2Count -Maximum).Maximum } else { 0 }
    $endGpuOrWv2Count = if ($samples.Count -gt 0) { [int]$samples[-1].GpuOrWv2Count } else { 0 }
    $endHandles = if ($samples.Count -gt 0) { [int]$samples[-1].Handles } else { 0 }
    $peakHandles = if ($samples.Count -gt 0) { [int]($samples | Measure-Object -Property Handles -Maximum).Maximum } else { 0 }
    $endGdi = if ($samples.Count -gt 0) { [int]$samples[-1].GdiObjects } else { 0 }
    $peakGdi = if ($samples.Count -gt 0) { [int]($samples | Measure-Object -Property GdiObjects -Maximum).Maximum } else { 0 }
    $endUser = if ($samples.Count -gt 0) { [int]$samples[-1].UserObjects } else { 0 }

    $appStandbyJson = $null
    if (Test-Path $standbyJson) {
        $appStandbyJson = Get-Content $standbyJson -Raw | ConvertFrom-Json
    }

    $samplesPath = Join-Path $OutputDir "$($Config.Name)-standby-samples.json"
    ConvertTo-Json -InputObject @($samples) -Depth 4 | Set-Content -Path $samplesPath -Encoding UTF8

    return [ordered]@{
        ExitCode = $exitCode
        TimedOut = $timedOut
        WaitForInputIdleMs = $waitIdleMs
        SampleCount = $samples.Count
        ElapsedWallSec = [Math]::Round($swStart.Elapsed.TotalSeconds, 2)
        AvgPrivateWsMB = $avgPrivateWsMB
        PeakPrivateWsMB = $peakPrivateWsMB
        EndPrivateWsMB = $endPrivateWsMB
        AvgTotalWsMB = $avgTotalWsMB
        AvgPrivateCommitMB = $avgPrivateCommitMB
        AvgIdleCpuPct = $cumulativeCpuPct
        AvgSampledIdleCpuPct = $avgSampledCpuPct
        PeakIdleCpuPct = $peakCpuPct
        PeakChildCount = $peakChildCount
        EndChildCount = $endChildCount
        PeakGpuOrWv2Count = $peakGpuOrWv2Count
        EndGpuOrWv2Count = $endGpuOrWv2Count
        EndHandles = $endHandles
        PeakHandles = $peakHandles
        EndGdiObjects = $endGdi
        PeakGdiObjects = $peakGdi
        EndUserObjects = $endUser
        AppReportedJson = $standbyJson
        AppNotes = if ($appStandbyJson) { $appStandbyJson.notes } else { $null }
    }
}

function Invoke-CyclesPhase {
    param(
        [System.Collections.IDictionary]$Config,
        [string]$ExePath
    )

    Write-Host "[Phase D] Cycles ($Cycles cycles + ${SettleSeconds}s settle) for $($Config.Name)..." -ForegroundColor Cyan
    $cyclesJson = Join-Path $OutputDir "$($Config.Name)-cycles.json"
    $stdoutPath = Join-Path $OutputDir "$($Config.Name)-cycles.stdout.log"
    $stderrPath = Join-Path $OutputDir "$($Config.Name)-cycles.stderr.log"

    $argsList = @($Config.ExtraArgs + @('--benchmark-cycles', "$Cycles", '--settle-seconds', "$SettleSeconds", '--demo-date', $DemoDate, '--output', $cyclesJson))
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $proc = Start-Process -FilePath $ExePath -ArgumentList $argsList -PassThru -RedirectStandardOutput $stdoutPath -RedirectStandardError $stderrPath

    $watchdogSec = [Math]::Max(300, ($Cycles * 20) + $SettleSeconds + 120)
    $timedOut = $false
    $peakActiveChildCount = 0
    $peakActiveWv2Count = 0
    $peakActiveGpuFlagCount = 0
    $peakActivePrivateWsMB = 0.0
    $lastTree = $null
    $lastCounters = $null
    $pollIndex = 0

    while (-not $proc.HasExited) {
        $pollSw = [Diagnostics.Stopwatch]::StartNew()
        if ($sw.Elapsed.TotalSeconds -gt $watchdogSec) {
            $timedOut = $true
            try { $proc.Kill() } catch { }
            break
        }

        $tree = Get-ProcessTreeInfo -RootPid $proc.Id
        if ($tree.Pids.Count -gt 0) {
            $lastTree = $tree
            if ($tree.ChildCount -gt $peakActiveChildCount) { $peakActiveChildCount = $tree.ChildCount }
            if ($tree.Wv2ChildCount -gt $peakActiveWv2Count) { $peakActiveWv2Count = $tree.Wv2ChildCount }
            if ($tree.ExplicitGpuChildCount -gt $peakActiveGpuFlagCount) { $peakActiveGpuFlagCount = $tree.ExplicitGpuChildCount }

            if (($pollIndex % 4) -eq 0) {
                $counters = Sample-TreeCounters -Pids $tree.Pids
                if ($null -ne $counters -and $counters.PerfRowCount -gt 0) {
                    $lastCounters = $counters
                    $currPrivateWsMB = [Math]::Round($counters.PrivateWsBytes / 1MB, 2)
                    if ($currPrivateWsMB -gt $peakActivePrivateWsMB) { $peakActivePrivateWsMB = $currPrivateWsMB }
                }
            }
        }

        $pollIndex++
        $sleepMs = [Math]::Max(50, 250 - [int]$pollSw.ElapsedMilliseconds)
        $null = $proc.WaitForExit($sleepMs)
    }

    $sw.Stop()
    if (-not $timedOut) { $proc.WaitForExit() }
    $exitCode = if ($timedOut) { -1 } else { [int]$proc.ExitCode }

    $appData = $null
    if (Test-Path $cyclesJson) {
        $appData = Get-Content $cyclesJson -Raw | ConvertFrom-Json
    }

    $completedCycles = if ($appData) { [int]$appData.cycleCount } else { 0 }
    $minOpenMs = $null
    $avgTooltipMs = $null
    $maxTooltipMs = $null
    $avgThemeMs = $null
    $maxThemeMs = $null
    $avgCloseMs = $null
    $maxCloseMs = $null

    if ($appData -and @($appData.cycles).Count -gt 0) {
        $minOpenMs = [Math]::Round((($appData.cycles | Measure-Object -Property openMs -Minimum).Minimum), 3)
        $avgTooltipMs = [Math]::Round((($appData.cycles | Measure-Object -Property tooltipHoverMs -Average).Average), 3)
        $maxTooltipMs = [Math]::Round((($appData.cycles | Measure-Object -Property tooltipHoverMs -Maximum).Maximum), 3)
        $avgThemeMs = [Math]::Round((($appData.cycles | Measure-Object -Property themeToggleMs -Average).Average), 3)
        $maxThemeMs = [Math]::Round((($appData.cycles | Measure-Object -Property themeToggleMs -Maximum).Maximum), 3)
        $avgCloseMs = [Math]::Round((($appData.cycles | Measure-Object -Property closeMs -Average).Average), 3)
        $maxCloseMs = [Math]::Round((($appData.cycles | Measure-Object -Property closeMs -Maximum).Maximum), 3)
    }

    $meanOpenMs = if ($appData) { [double]$appData.meanOpenLatencyMs } else { 0.0 }
    $p95OpenMs = if ($appData) { [double]$appData.p95OpenLatencyMs } else { 0.0 }
    $maxOpenMs = if ($appData) { [double]$appData.maxOpenLatencyMs } else { 0.0 }
    $meanTabMs = if ($appData) { [double]$appData.meanTabSwitchLatencyMs } else { 0.0 }
    $p95TabMs = if ($appData) { [double]$appData.p95TabSwitchLatencyMs } else { 0.0 }
    $maxTabMs = if ($appData) { [double]$appData.maxTabSwitchLatencyMs } else { 0.0 }

    $postSettleTreePrivateWsMB = if ($lastCounters) { [Math]::Round($lastCounters.PrivateWsBytes / 1MB, 2) } else { $null }
    $postSettleTreeTotalWsMB = if ($lastCounters) { [Math]::Round($lastCounters.WorkingSetBytes / 1MB, 2) } else { $null }
    $postSettleTreeCommitMB = if ($lastCounters) { [Math]::Round($lastCounters.PrivateCommitBytes / 1MB, 2) } else { $null }
    $postSettleHandles = if ($lastCounters) { [int]$lastCounters.Handles } else { $null }
    $postSettleGdi = if ($lastCounters) { [int]$lastCounters.GdiObjects } else { $null }
    $postSettleUser = if ($lastCounters) { [int]$lastCounters.UserObjects } else { $null }
    $postSettleChildCount = if ($lastTree) { [int]$lastTree.ChildCount } else { $null }
    $postSettleWv2Count = if ($lastTree) { [int]$lastTree.Wv2ChildCount } else { $null }

    return [ordered]@{
        ExitCode = $exitCode
        TimedOut = $timedOut
        ElapsedWallSec = [Math]::Round($sw.Elapsed.TotalSeconds, 2)
        CompletedCycles = $completedCycles
        RequestedCycles = $Cycles
        MinOpenLatencyMs = $minOpenMs
        MeanOpenLatencyMs = $meanOpenMs
        P95OpenLatencyMs = $p95OpenMs
        MaxOpenLatencyMs = $maxOpenMs
        MeanTabSwitchLatencyMs = $meanTabMs
        PerSwitchMeanTabLatencyMs = [Math]::Round(($meanTabMs / 2.0), 3)
        P95TabSwitchLatencyMs = $p95TabMs
        MaxTabSwitchLatencyMs = $maxTabMs
        MeanTooltipHoverMs = $avgTooltipMs
        MaxTooltipHoverMs = $maxTooltipMs
        MeanThemeToggleMs = $avgThemeMs
        MaxThemeToggleMs = $maxThemeMs
        MeanCloseLatencyMs = $avgCloseMs
        MaxCloseLatencyMs = $maxCloseMs
        PreBenchmarkWorkingSetMB = if ($appData) { [Math]::Round(($appData.preBenchmarkWorkingSetBytes / 1MB), 2) } else { $null }
        PreBenchmarkPrivateCommitMB = if ($appData) { [Math]::Round(($appData.preBenchmarkPrivateMemoryBytes / 1MB), 2) } else { $null }
        PostGcWorkingSetMB = if ($appData) { [Math]::Round(($appData.postGcWorkingSetBytes / 1MB), 2) } else { $null }
        PostGcPrivateCommitMB = if ($appData) { [Math]::Round(($appData.postGcPrivateMemoryBytes / 1MB), 2) } else { $null }
        PostGcManagedHeapMB = if ($appData) { [Math]::Round(($appData.postGcManagedHeapBytes / 1MB), 2) } else { $null }
        AppMemoryDeltaMB = if ($appData) { [Math]::Round(($appData.memoryDeltaBytes / 1MB), 2) } else { $null }
        GcGen0Count = if ($appData) { [int]$appData.gcGen0Count } else { $null }
        GcGen1Count = if ($appData) { [int]$appData.gcGen1Count } else { $null }
        GcGen2Count = if ($appData) { [int]$appData.gcGen2Count } else { $null }
        PeakActiveChildCount = $peakActiveChildCount
        PeakActiveWv2Count = $peakActiveWv2Count
        PeakActiveGpuFlagCount = $peakActiveGpuFlagCount
        PeakActivePrivateWsMB = $peakActivePrivateWsMB
        PostSettleTreePrivateWsMB = $postSettleTreePrivateWsMB
        PostSettleTreeTotalWsMB = $postSettleTreeTotalWsMB
        PostSettleTreeCommitMB = $postSettleTreeCommitMB
        PostSettleChildCount = $postSettleChildCount
        PostSettleWv2Count = $postSettleWv2Count
        PostSettleHandles = $postSettleHandles
        PostSettleGdiObjects = $postSettleGdi
        PostSettleUserObjects = $postSettleUser
        AppReportedJson = $cyclesJson
        Notes = if ($appData) { $appData.notes } else { "No output JSON written (exit $exitCode)." }
    }
}

function Merge-BenchmarkSummaries {
    $summaryFiles = Get-ChildItem -Path $OutputDir -Filter '*.summary.json' -File
    $loaded = @{}
    foreach ($f in $summaryFiles) {
        $obj = Get-Content $f.FullName -Raw | ConvertFrom-Json
        $loaded[$obj.target] = $obj
    }

    $orderedSummaries = [System.Collections.Generic.List[object]]::new()
    foreach ($name in $CanonicalOrder) {
        if ($loaded.ContainsKey($name)) {
            $orderedSummaries.Add($loaded[$name])
            $loaded.Remove($name) | Out-Null
        }
    }
    foreach ($remaining in $loaded.Values) {
        $orderedSummaries.Add($remaining)
    }

    $mergedJsonPath = Join-Path $OutputDir 'benchmark-summary.json'
    ConvertTo-Json -InputObject @($orderedSummaries) -Depth 8 | Set-Content -Path $mergedJsonPath -Encoding UTF8

    $csvRows = foreach ($s in $orderedSummaries) {
        [pscustomobject]@{
            Target = $s.target
            DemoDate = $s.demoDate
            StandbySeconds = $s.standbySeconds
            CyclesCompleted = "$($s.cycles.CompletedCycles)/$($s.cycles.RequestedCycles)"
            MainExeMB = $s.packaging.MainExeMB
            TotalPublishMB = $s.packaging.TotalPublishMB
            FirstColdWallMs = $s.coldStart.FirstLaunchWallMs
            WarmColdWallMs = $s.coldStart.WarmExtractWallMs
            Cycle1OpenMs = $s.coldStart.WarmExtractCycle1OpenMs
            AvgStandbyPrivateWsMB = $s.standby.AvgPrivateWsMB
            PeakStandbyPrivateWsMB = $s.standby.PeakPrivateWsMB
            EndStandbyPrivateWsMB = $s.standby.EndPrivateWsMB
            AvgTotalWsMB = $s.standby.AvgTotalWsMB
            AvgPrivateCommitMB = $s.standby.AvgPrivateCommitMB
            AvgIdleCpuPct = $s.standby.AvgIdleCpuPct
            PeakIdleCpuPct = $s.standby.PeakIdleCpuPct
            EndIdleChildCount = $s.standby.EndChildCount
            EndIdleGpuOrWv2Count = $s.standby.EndGpuOrWv2Count
            StandbyGdiObjects = $s.standby.EndGdiObjects
            StandbyHandles = $s.standby.EndHandles
            MeanOpenMs = $s.cycles.MeanOpenLatencyMs
            P95OpenMs = $s.cycles.P95OpenLatencyMs
            MaxOpenMs = $s.cycles.MaxOpenLatencyMs
            MeanTabSwitchMs = $s.cycles.MeanTabSwitchLatencyMs
            PerSwitchMeanTabMs = $s.cycles.PerSwitchMeanTabLatencyMs
            P95TabSwitchMs = $s.cycles.P95TabSwitchLatencyMs
            MaxTabSwitchMs = $s.cycles.MaxTabSwitchLatencyMs
            MeanThemeToggleMs = $s.cycles.MeanThemeToggleMs
            PeakActiveChildCount = $s.cycles.PeakActiveChildCount
            PeakActivePrivateWsMB = $s.cycles.PeakActivePrivateWsMB
            PostSettleTreePrivateWsMB = $s.cycles.PostSettleTreePrivateWsMB
            PostGcPrivateCommitMB = $s.cycles.PostGcPrivateCommitMB
            AppMemoryDeltaMB = $s.cycles.AppMemoryDeltaMB
            PostSettleGdiObjects = $s.cycles.PostSettleGdiObjects
            PostSettleHandles = $s.cycles.PostSettleHandles
            BandStandbyRam = $s.bands.StandbyPrivateWs
            BandIdleCpu = $s.bands.IdleCpu
            BandIdleGpu = $s.bands.IdleGpuProcesses
            BandFluency = $s.bands.Fluency
            BandPackaging = $s.bands.Packaging
            OverallVerdict = $s.bands.OverallVerdict
        }
    }

    $mergedCsvPath = Join-Path $OutputDir 'benchmark-summary.csv'
    $csvRows | Export-Csv -Path $mergedCsvPath -NoTypeInformation -Encoding UTF8
    Write-Host "`nMerged summary written to:`n  $mergedJsonPath`n  $mergedCsvPath" -ForegroundColor Green
}

foreach ($targetName in $Targets) {
    $cfg = Get-TargetConfig -TargetName $targetName
    Write-Host "`n============================================================" -ForegroundColor Yellow
    Write-Host "Target: $($cfg.Name) | Standby=${StandbySeconds}s | Cycles=${Cycles} | Settle=${SettleSeconds}s | DemoDate=${DemoDate}" -ForegroundColor Yellow
    Write-Host "============================================================" -ForegroundColor Yellow

    $pkg = Invoke-TargetPublish -Config $cfg
    $cold = Invoke-ColdStartPhase -Config $cfg -ExePath $pkg.ExePath
    $standby = Invoke-StandbyPhase -Config $cfg -ExePath $pkg.ExePath
    $cyclesRes = Invoke-CyclesPhase -Config $cfg -ExePath $pkg.ExePath

    $completedAll = ($cyclesRes.ExitCode -eq 0) -and ($cyclesRes.CompletedCycles -ge $Cycles) -and (-not $cyclesRes.TimedOut)
    $fluencyWorstMs = [Math]::Max(
        [Math]::Max($cyclesRes.MeanOpenLatencyMs, $cyclesRes.P95OpenLatencyMs),
        [Math]::Max($cyclesRes.MeanTabSwitchLatencyMs, $cyclesRes.P95TabSwitchLatencyMs))

    $bandRam = Get-ToleranceBand -Metric 'StandbyPrivateWsMB' -Value $standby.AvgPrivateWsMB
    $bandCpu = Get-ToleranceBand -Metric 'IdleCpuPct' -Value $standby.AvgIdleCpuPct
    $bandGpu = Get-ToleranceBand -Metric 'IdleGpuProcesses' -Value $standby.EndGpuOrWv2Count
    $bandFluency = Get-ToleranceBand -Metric 'FluencyMs' -Value $fluencyWorstMs -CompletedAll $completedAll
    $bandPackaging = Get-ToleranceBand -Metric 'Packaging' -Value $pkg.TotalPublishMB -Config $cfg

    $allBands = @($bandRam, $bandCpu, $bandGpu, $bandFluency, $bandPackaging)
    $overall = if ($allBands -contains 'Kill') { 'Kill' } elseif ($allBands -contains 'Acceptable') { 'Acceptable' } else { 'Target' }

    $deltaVsStandbyMB = if ($null -ne $cyclesRes.PostSettleTreePrivateWsMB) {
        [Math]::Round(($cyclesRes.PostSettleTreePrivateWsMB - $standby.EndPrivateWsMB), 2)
    }
    else {
        $null
    }

    $cyclesRes['MemoryDeltaVsStandbyMB'] = $deltaVsStandbyMB

    $pkg['Note'] = $cfg.PackagingNote
    $pkg['HasExternalRuntime'] = $cfg.HasExternalRuntime
    $pkg['IsNativeAot'] = $cfg.IsNativeAot

    $summary = [ordered]@{
        target = $cfg.Name
        demoDate = $DemoDate
        standbySeconds = $StandbySeconds
        cyclesRequested = $Cycles
        settleSeconds = $SettleSeconds
        capturedUtc = [DateTimeOffset]::UtcNow.ToString('o')
        hostInfo = [ordered]@{
            osVersion = [Environment]::OSVersion.VersionString
            processorCount = $CpuCoreCount
            dotnetSdk = (& dotnet --version).Trim()
        }
        packaging = $pkg
        coldStart = $cold
        standby = $standby
        cycles = $cyclesRes
        bands = [ordered]@{
            StandbyPrivateWs = $bandRam
            IdleCpu = $bandCpu
            IdleGpuProcesses = $bandGpu
            Fluency = $bandFluency
            Packaging = $bandPackaging
            OverallVerdict = $overall
        }
    }

    $summaryPath = Join-Path $OutputDir "$($cfg.Name).summary.json"
    $summary | ConvertTo-Json -Depth 8 | Set-Content -Path $summaryPath -Encoding UTF8
    Write-Host "[Done] $($cfg.Name) => Overall: $overall | StandbyAvg: $($standby.AvgPrivateWsMB) MB | IdleCPU: $($standby.AvgIdleCpuPct)% | OpenMean/P95: $($cyclesRes.MeanOpenLatencyMs)/$($cyclesRes.P95OpenLatencyMs) ms | TabMean/P95: $($cyclesRes.MeanTabSwitchLatencyMs)/$($cyclesRes.P95TabSwitchLatencyMs) ms" -ForegroundColor Green
}

Merge-BenchmarkSummaries

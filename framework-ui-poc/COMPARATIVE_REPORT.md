# R5 Comparative Report — .NET 10 Windows UI Framework Evaluation for VoltTray

> **Branch**: `spike/ui-framework-eval` (branched from `origin/main` @ `3d74834`)  
> **Scope**: Evidence-backed comparison of `.NET 10` (`net10.0-windows`) Windows UI frameworks against VoltTray's production `Win32 + SkiaSharp` baseline (`src/VoltTray.UI`) across measured Release performance, presentation fidelity, declarative syntax cleanliness, packaging, and hexagonal port fit.

---

## 1. Executive Verdict

**Recommended Path for VoltTray v2: Adopt `Avalonia UI 12.2.1` (`Win32RenderingMode.Software`) behind VoltTray's hexagonal UI ports — while preserving `TaskbarPillWindow` (`ITaskbarPillView`) as a Win32 `CsWin32` micro-adapter.** *(If scope remains permanently frozen on the single-UPS v1 Layout A cockpit with zero new screens, retaining the existing `Win32 + SkiaSharp` baseline remains viable and unmatched on raw footprint.)*

Across genuine Windows 11 x64 `Release` benchmarks (`600s` standby at `2s` polling + `20` open/tab/tooltip/theme/close cycles + `30s` post-GC settle) over all **5 evaluated targets**:

| Target | Standby RAM (Avg) | Idle CPU | Idle GPU / Child | Warm Open P95 / Mean | Tab Switch (2-Tab P95 / Per-Switch Mean) | Single-File Pkg | Overall Band | Verdict |
|---|---:|---:|---:|---:|---:|---:|---|---|
| **`Baseline` (`Win32 + SkiaSharp`)** | **11.71 MB** *(Target)* | **0.011%** *(Target)* | **0 / 0** *(Target)* | **9.11 ms** / 13.38 ms *(Target)* | **23.95 ms** / **9.93 ms** *(Target)* | 90.71 MB uncomp. *(Acceptable)* | **Acceptable** | Reference baseline; lowest RAM/latency, highest UI code debt (`5,950` nb / `6,812` raw lines) |
| **`Avalonia-Software` (`12.2.1`)** | **22.75 MB** *(Target)* | **0.010%** *(Target)* | **0 / 0** *(Target)* | **31.97 ms** / 39.08 ms *(Target)* | **56.95 ms** / **19.43 ms** *(Acceptable)* | **20.28 MB** trimmed *(Target)* | **Acceptable** | **Winner for v2 declarative migration**: 0 Kill bands, ~59% less UI slice code, AOT-clean |
| **`Avalonia-GPU` (`12.2.1` ANGLE)** | 32.83 MB *(Target)* | 0.050% *(Target)* | 0 / 0 *(Target)* | **28.21 ms** / 37.87 ms *(Target)* | 55.54 ms / 17.99 ms *(Acceptable)* | 20.28 MB trimmed *(Target)* | **Acceptable** | Strictly dominated by `Avalonia-Software` (`+42.66 MB` post-settle commit overhead for ~1–4 ms) |
| **`WebView2-OnDemand` (`1.0.4370.26`)** | 47.99 MB *(Acceptable)* | 0.004% *(Target)* | 0 / 0 idle *(6 active)* | 5,472.37 ms / 4,676.90 ms *(Kill)* | 199.80 ms / 94.16 ms *(Kill)* | 55.59 MB + Edge RT *(Kill)* | **Kill** | Disqualified: ~4.7–5.5 s reopen latency (`CoreWebView2Environment` cold spin-up) + external runtime |
| **`WPF-Fluent` (`.NET 10`)** | **79.83 MB** *(Kill)* | 0.007% *(Target)* | 0 / 0 *(Target)* | 73.92 ms / 70.72 ms *(Acceptable)* | **141.45 ms** / 53.52 ms *(Kill)* | 75.62 MB *(Acceptable)* | **Kill** | Disqualified: exceeds `65 MB` standby Kill, `120 ms` tab P95 Kill, and leaks `+612` GDI / `+94.18 MB` commit |

> **Key takeaway:** Only **`Avalonia-Software`** clears every Kill criterion while delivering full declarative AXAML/MVVM, native tooltips, `ScottPlot.Avalonia`, `20.28 MB` trimmed single-file packaging, `0` resident GPU/child processes, and `22.75 MB` standby RAM (half the `45 MB` Target ceiling, drifting only `+0.57 MB` over 10 minutes).

---

## 2. Full R2–R4 Candidate Funnel (All 13 Options Evaluated)

During R2 (`FRAMEWORK_RESEARCH.md`), **13 candidate options** were audited against `.NET 10` (`SDK 10.0.203`), live NuGet `.nuspec` TFM compatibility, `ScottPlot 5.1.59` support, declarative syntax, `TrayIcon` support, and hexagonal port fit:

### 2.1 R3 Finalists + Baseline (Built & Benchmarked in R4)
1. **`Baseline` (`Win32 + SkiaSharp`, `VoltTray.Poc.Baseline`)**: Thin host wrapping production `src/VoltTray.UI` (`AddVoltTrayUi(enableTaskbarPill: false, showTrayIcon: true)`). Measures the exact `SkiaSharp 4.158.0` + `ScottPlot 5.1.59` + `CsWin32 0.3.371` baseline without altering `src/`.
2. **`Avalonia UI 12.2.1` (`VoltTray.Poc.Avalonia`)**: `Avalonia.Desktop 12.2.1` + `Avalonia.Themes.Fluent2 12.2.1` + `ScottPlot.Avalonia 5.1.59`, tested in both **`--software`** (`Win32RenderingMode.Software`) and **`--gpu`** (`Win32RenderingMode.AngleEgl`) modes, compiled with `EnableAotAnalyzer=true`, `EnableTrimAnalyzer=true`, `IsAotCompatible=true`.
3. **`WebView2 On-Demand` (`VoltTray.Poc.WebView2`)**:
   - **Empirical disqualification of `PhotinoX.Blazor 5.5.0`**: While `Photino.Blazor 4.0.13` failed R2 due to stopping at `net9.0`, live `.NET 10` testing also disqualified `PhotinoX.Blazor 5.5.0` for VoltTray's tray lifecycle (`VoltTray.Poc.WebView2/README.md`): (1) `PhotinoApplication` enforces a process-wide singleton so closing and reopening throws `InvalidOperationException`; (2) `PhotinoBlazorApp.Run()` eagerly creates `MainWindow` on startup, spawning `msedgewebview2.exe` during standby; and (3) `PhotinoShutdownMode.OnExplicitShutdown` hung when shutting down from dispatcher after `MainWindow.Close()`.
   - **Implemented path**: Raw `Microsoft.Web.WebView2 1.0.4370.26` + `ScottPlot 5.1.59` (`Plot.GetSvgXml`) + WinForms `NotifyIcon` (`ApplicationContext`) with embedded offline `Assets/popover.html`, strict on-demand `CoreWebView2Environment` creation on open, and `BrowserProcessExited` awaiting full teardown on close.
4. **`WPF (.NET 10 Fluent)` (`VoltTray.Poc.Wpf`)**: Selected over WinUI 3 as the native Windows XAML finalist because `.NET 10` built-in `ThemeMode`, `ScottPlot.WPF 5.1.59`, and `H.NotifyIcon.Wpf 2.4.1` all target `net10.0-windows7.0` with zero Windows App SDK skew.

### 2.2 R2 Eliminated Non-Finalists (9 Candidates)
- **WinUI 3 + `WinUIEx`**: Eliminated due to severe `Microsoft.WindowsAppSDK` dependency pin skew (`ScottPlot.WinUI 5.1.59` pins WASDK `1.5`, `H.NotifyIcon.WinUI 2.4.1` pins `1.6`, `WinUIEx 2.9.3` pins `1.8`, vs `2.7.0`), missing built-in `TrayIcon`, and heavy `130–200+ MB` runtime/packaging overhead.
- **WinForms (`.NET 10`)**: Eliminated because layout is imperative C# (`Designer.cs`), dark-mode theming is partial/experimental, and `NotifyIcon` lacks `TryGetIconRect()`.
- **Uno Platform**: Eliminated due to package pin skew (`ScottPlot.WinUI 5.1.59` pins `Uno.WinUI 6.2.58` vs `Uno.WinUI.Runtime.Skia.Win32 6.7.424` vs `Uno.WinUI 7.0.65`) and multi-platform abstraction overhead for a Windows-only tray utility.
- **.NET MAUI / Blazor Hybrid**: Eliminated due to missing local `maui-windows` workload, lack of a first-party `ScottPlot.Maui` control, and compounding WinUI + WASDK + WebView2 memory overhead.
- **Eto.Forms**: Eliminated because layout is imperative C# (no declarative XAML) and `ScottPlot.Eto 5.1.59` pins stale `Eto.Forms 2.8.3` vs `2.13.0`.
- **WPF/WinForms `BlazorWebView`**: Eliminated as strictly dominated by raw `WebView2 On-Demand` (adds full `WindowsDesktop` + `AspNetCore.Components.WebView 10.0.130` host overhead on top of `msedgewebview2.exe`).
- **XAML Islands**: Eliminated due to legacy HWND/focus interop complexity, lack of `.NET 10` AOT support, and supersession by WPF `.NET 10` Fluent / WinUI 3.
- **ImGui / Silk.NET**: Eliminated due to continuous immediate-mode GPU frame loops (incompatible with `0` idle GPU/CPU goals), no `ScottPlot`, and no `net10.0` TFM (`ImGui.NET 1.91.6.1` `net8.0`, `Hexa.NET.ImGui 2.2.9` `net9.0`).
- **VelloSharp**: Eliminated as a pre-alpha (`0.5.0-alpha.3`, `net8.0`) 2D GPU renderer rather than a declarative UI framework.

---

## 3. Benchmark Methodology & Normalization Notes

All 5 targets ran via `framework-ui-poc/benchmark-ui-frameworks.ps1` in Windows 11 x64 (`Microsoft Windows NT 10.0.26300.0`, 16 logical cores, `.NET SDK 10.0.203`) in **`Release` (`win-x64`)** with `DemoDate = 2026-12-01` (whose December 2026 calendar spans 5 rows dynamically via `MonthRows`), zero concurrent builds, and production `VoltTray.exe` (`PID 6436`) untouched:

1. **Phase A (Packaging)**: `dotnet publish -c Release -r win-x64 --self-contained true` measuring primary `.exe` and total non-`.pdb` publish directory size.
   - *Host Toolchain Caveat*: MSVC C++ linker (`link.exe`) / VS "Desktop development with C++" workload is **not** installed on this machine, so `PublishAot=true` fails at native link (`Platform linker not found`). `VoltTray.Poc.Avalonia` therefore ships a **`PublishTrimmed=true` compressed single-file (`20.28 MB`) verified AOT/trim-clean (`EnableAotAnalyzer=true`, `0` warnings)** alongside an untrimmed single-file reference (`81.04 MB` exe / `99.01 MB` dir).
2. **Phase B (Cold Start)**: Two consecutive launches (`--benchmark-cycles 1 --settle-seconds 0`), capturing first-launch wall time (includes single-file extraction if any) and warm-extract launch wall time + cycle-1 open time.
3. **Phase C (10-Minute Standby)**: `--standby --duration-seconds 600 --interval-ms 2000` with Popover closed and `2s` simulated telemetry + `TrayIcon` updates. Full process tree (`root PID` + recursive `Win32_Process` descendants + `msedgewebview2.exe` tag match) sampled every `2s` (`298–299` samples over `600.37–601.18s`), excluding initial `4s` warmup for steady-state averages.
4. **Phase D (20-Cycle Interaction Fluency & Post-GC Settle)**: `--benchmark-cycles 20 --settle-seconds 30`: each cycle opens the Popover on `5 Days`, switches `5 Days -> Month`, opens/renders/closes `5` day tooltips, switches `Month -> Outage Days`, toggles Dark/Light theme, and closes the Popover (resetting to `5 Days` outside the timed tab-switch metric on `Baseline`/`Avalonia`/`WPF`), followed by `GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();` and a `30s` settle window.
5. **Latency Normalization Notes (Reported Transparently)**:
   - **`TabSwitchMs` (2-Switch Sum vs Per-Switch Mean)**: All 4 POCs record `TabSwitchMs` as the sum of **two** tab transitions per cycle (`5 Days -> Month` + `Month -> Outage Days`). The harness's automated `Fluency` band compares `max(MeanOpen, P95Open, MeanTabSwitch, P95TabSwitch)` directly against `< 50 ms / 50–120 ms / > 120 ms` — which puts `Avalonia-Software`'s 2-tab P95 (`56.949 ms`) in `Acceptable` even though its **per-switch mean is `19.434 ms`** (~`28.5 ms` per switch at P95). Both raw 2-tab sums and per-switch means are reported below.
   - **Cycle-1 Cold Open vs Warm P95 (Cycles 2–20)**: Cycle 1 incurs one-time JIT/font/Skia/XAML initialization (`147.24 ms` Baseline, `456.75 ms` Avalonia-SW, `529.12 ms` Avalonia-GPU, `426.69 ms` WPF-Fluent), pulling up `MeanOpenMs` and `MaxOpenMs`, whereas **warm Cycles 2–20** (`P95` of 20 samples excludes only Cycle 1) reflect interactive steady-state user clicks (`9.11 ms` Baseline, `31.97 ms` Avalonia-SW, `28.21 ms` Avalonia-GPU, `73.92 ms` WPF-Fluent).

---

## 4. Five-Target Three-Tier Tolerance-Band Scorecard

Tolerance bands from `ORIGINAL_REQUEST.md` / `rfc-ui-framework-evaluation.md`:
- **Standby Private Working Set (full process tree, 600s)**: **Target** `<= 45 MB` | **Acceptable** `45–65 MB` | **Kill** `> 65 MB`
- **Idle CPU % (2s polling)**: **Target** `< 0.5%` | **Acceptable** `0.5%–2.0%` | **Kill** `> 2.0%` sustained
- **Idle GPU / Child Processes (Popover closed)**: **Target** `0` resident | **Acceptable** `0` idle (transient only while open) | **Kill** Chromium/GPU resident 24/7
- **Interaction Fluency & Leak Check (20 cycles + 30s settle)**: **Target** `< 50 ms`, flat post-GC memory/GDI | **Acceptable** `50–120 ms`, bounded post-GC | **Kill** `> 120 ms` lag/flicker or unbounded memory/GDI growth
- **Packaging & Cold Start (`Release` `win-x64`)**: **Target** Native AOT or `< 35 MB` single-file | **Acceptable** `35–90 MB` self-contained single-file (0 external installers) | **Kill** external runtime dependency or `> 120 MB` unpackaged bloat

### 4.1 Standby, Idle Resource & Process Tree (Phase C — 600s)

| Metric | `Baseline` | `Avalonia-Software` | `Avalonia-GPU` | `WebView2-OnDemand` | `WPF-Fluent` |
|---|---:|---:|---:|---:|---:|
| **Standby Samples / Wall Time** | 299 / 600.43s | 299 / 600.83s | 299 / 601.18s | 299 / 600.37s | 298 / 600.79s |
| **Avg Standby Private WS (MB)** | **11.71** | **22.75** | 32.83 | 47.99 | **79.83** |
| **Peak / End Standby Private WS (MB)** | 12.92 / 12.92 | 23.03 / 23.03 | 33.16 / 33.16 | 48.95 / 48.95 | 80.76 / 80.76 |
| **10-Min Steady Drift (First -> End)** | +3.30 MB | **+0.57 MB** | +0.75 MB | +4.89 MB | +4.76 MB |
| **Avg Total WS / Private Commit (MB)** | 51.95 / 14.80 | 62.60 / 25.34 | 98.78 / 79.40 | 113.77 / 50.50 | 172.81 / 82.34 |
| **Avg / Peak Idle CPU (%)** | **0.011 / 0.389** | **0.010 / 0.193** | 0.050 / 0.195 | **0.004 / 0.193** | 0.007 / 0.242 |
| **End / Peak Idle Child & GPU Procs** | **0 / 0** | **0 / 0** | **0 / 0** *(in-proc ANGLE)* | **0 / 0** *(0 created)* | **0 / 0** |
| **Standby Handles / GDI Objects** | 298 / 7 | 324 / 21 | 544 / 21 | 299 / 16 | 355 / 11 |
| **Standby RAM Band** | **Target** | **Target** | **Target** | **Acceptable** | **Kill** (`> 65 MB`) |
| **Idle CPU Band** | **Target** | **Target** | **Target** | **Target** | **Target** |
| **Idle GPU Band** | **Target** | **Target** | **Target** | **Target** | **Target** |

### 4.2 Interaction Fluency, Cycle-1 vs Warm Latency & Leak Check (Phase D — 20 Cycles + 30s Settle)

| Metric | `Baseline` | `Avalonia-Software` | `Avalonia-GPU` | `WebView2-OnDemand` | `WPF-Fluent` |
|---|---:|---:|---:|---:|---:|
| **Completed Cycles / ExitCode** | 20/20 (`0`) | 20/20 (`0`) | 20/20 (`0`) | 20/20 (`0`) | 20/20 (`0`) |
| **Cycle-1 Cold Open (ms)** | 147.24 | 456.75 | 529.12 | 1,610.03 | 426.69 |
| **Warm Open C2–20 Mean / P95 (ms)** | **6.34 / 9.11** | **17.10 / 31.97** | **12.01 / 28.21** | 4,838.32 / 5,631.88 | 51.98 / 73.92 |
| **All-20 Open Mean / P95 / Max (ms)** | **13.38 / 9.11 / 147.24** | 39.08 / 31.97 / 456.75 | 37.87 / 28.21 / 529.12 | **4,676.90 / 5,472.37 / 5,631.88** | 70.72 / 73.92 / 426.69 |
| **2-Tab Switch Mean / P95 / Max (ms)** | **19.86 / 23.95 / 26.09** | 38.87 / 56.95 / 74.80 | 35.98 / 55.54 / 64.68 | **188.32 / 199.80 / 204.45** | **107.04 / 141.45 / 143.74** |
| **Per-Switch Mean Tab Latency (ms)** | **9.93** | **19.43** | **17.99** | 94.16 | 53.52 |
| **5-Day Tooltip Hover Sum Mean / Max (ms)** | **13.53 / 16.81** | 158.59 / 228.69 | 67.93 / 147.41 | 80.06 / 85.62 | 75.07 / 111.93 |
| **Theme Toggle Mean / Max (ms)** | **2.10 / 3.34** | 19.39 / 41.58 | 15.72 / 26.02 | 11.14 / 11.75 | 75.11 / 104.99 |
| **Close Mean / Max (ms)** | **0.38 / 0.58** | 0.73 / 1.13 | 0.78 / 1.74 | 275.10 / 364.89 | 8.98 / 14.34 |
| **Peak Active Child / GPU Procs** | 0 / 0 | 0 / 0 | 0 / 0 | **6** *(1 GPU)* | 0 / 0 |
| **Peak Active Private WS (MB)** | **24.16** | 59.15 | 82.84 | 147.54 | 163.29 |
| **Post-Settle Tree Private WS (MB)** | **21.04** | **50.21** | 75.82 | 62.88 *(0 children)* | **158.16** |
| **Post-GC Private Commit / Managed Heap (MB)** | 19.20 / 0.43 | 53.73 / 5.49 | 141.75 / 5.51 | 68.64 / 0.62 | 195.20 / 11.02 |
| **App Commit Delta / vs Standby End WS** | +5.32 / +8.12 MB | +25.65 / +27.18 MB | +59.62 / +42.66 MB | +20.75 / +13.93 MB | **+94.18 / +77.40 MB** |
| **Post-Settle Handles / GDI Objects** | 559 / 45 | **398 / 24** | 704 / 23 | 744 / 56 | 697 / **623** |
| **Fluency & Leak Band** | **Target** | **Acceptable** *(2-tab P95 56.95 ms)* | **Acceptable** *(2-tab P95 55.54 ms)* | **Kill** | **Kill** |

*Leak check insights:*
- **`Baseline`** and **`Avalonia-Software`** show bounded, flat post-settle state (`24` GDI objects in `Avalonia-Software` vs `21` standby = `+3`; `398` handles vs `324`).
- **`Avalonia-GPU`** retains `+42.66 MB` Private WS and `141.75 MB` Private Commit after 30s settle due to ANGLE/EGL driver surfaces (`704` handles).
- **`WebView2-OnDemand`** successfully tears down all `6` `msedgewebview2.exe` processes (`PostSettleChildCount = 0`), but pays `4.68 s` mean / `5.47 s` P95 to re-create `CoreWebView2Environment` on every open.
- **`WPF-Fluent`** leaks/retains `+612` GDI objects (`11 -> 623`) and `+94.18 MB` Private Commit (`101.02 -> 195.20 MB`, `158.16 MB` Private WS) after 20 cycles + 30s post-GC settle, alongside `141.45 ms` P95 2-tab-switch latency (`53.52 ms` per-switch mean).

### 4.3 Packaging & Cold Start (Phases A & B — `Release` `win-x64`)

| Metric | `Baseline` | `Avalonia-Software` | `Avalonia-GPU` | `WebView2-OnDemand` | `WPF-Fluent` |
|---|---|---|---|---|---|
| **Main Exe / Total Publish Size (MB)** | 90.71 / 90.71 *(uncomp.)* | **20.28 / 20.28** *(trimmed)* | **20.28 / 20.28** *(trimmed)* | 55.59 / 55.59 *(comp.)* | 75.62 / 75.62 *(comp.)* |
| **Untrimmed Reference (Exe / Dir MB)** | — | 81.04 / 99.01 | 81.04 / 99.01 | — | — |
| **External Runtime Dependency** | None | None | None | **Evergreen Edge WebView2** | None |
| **AOT / Trim Status** | Untrimmed | `EnableAotAnalyzer=true` + `PublishTrimmed=true` (`0` warns) | Same binary | Untrimmed | Unsupported (`PublishTrimmed` / `PublishAot`) |
| **Cold Start #1 Wall / Cycle-1 Open (ms)** | **952.90 / 154.88** | 2,122.16 / 443.86 | 3,254.35 / 519.11 | 3,475.89 / 1,553.36 | 4,427.62 / 384.50 |
| **Warm Extract #2 Wall / Cycle-1 Open (ms)** | **657.89 / 153.17** | 2,063.65 / 490.64 | 2,305.03 / 538.04 | 1,639.84 / 643.42 | 1,667.19 / 438.29 |
| **Packaging Band** | **Acceptable** | **Target** | **Target** | **Kill** *(External RT)* | **Acceptable** |

---

## 5. Code Footprint, Declarative Syntax & Presentation Comparison

### 5.1 Exact Verified File & LOC Footprint (Excluding `bin/` and `obj/`)

| Scope / Project | Files | Raw Physical Lines | Non-Blank Lines | Breakdown by Extension / Slice |
|---|---:|---:|---:|---|
| **`src/VoltTray.UI` (Full Assembly)** | **72** | **6,812** | **5,950** | `.cs`: 72f / 6,812r / 5,950nb |
| — *Replaceable Layout A / Popover / Tray Slice* | *53* | *5,039* | *4,426* | `Popover/` (20f/3,023r/2,668nb) + `Tray/` (16f/1,265r/1,098nb) + `Tokens/` (8f/423r/380nb) + `Atoms/` (5f/297r/253nb) + `Models/` (4f/31r/27nb) |
| — *Preserved Win32 Adapter (`TaskbarPill/`)* | *14* | *1,542* | *1,320* | `TaskbarPill/` (14f/1,542r/1,320nb) — stays Win32 `CsWin32` |
| — *Other (`Dialogs/`, `Interop/`, `DI/`)* | *5* | *231* | *204* | `Dialogs/` (3f/106r/91nb) + `Interop/` (1f/67r/61nb) + `DependencyInjection/` (1f/58r/52nb) |
| **`VoltTray.Poc.Shared`** | **33** | **2,027** | **1,786** | `.cs`: 33f / 2,027r / 1,786nb *(simulation, Layout A DTOs, benchmark harness)* |
| **`VoltTray.Poc.Baseline`** | **11** | **970** | **831** | `.cs`: 11f / 970r / 831nb *(excl. `BaselineBenchmarkRunner.cs` [318r/268nb]: 10f / 652r / 563nb)* |
| **`VoltTray.Poc.Avalonia`** | **16** | **2,297** | **2,048** | `.axaml`: 2f / 806r / 752nb · `.cs`: 14f / 1,491r / 1,296nb *(excl. `AvaloniaBenchmarkRunner.cs` [231r/198nb]: 15f / 2,066r / 1,850nb)* |
| **`VoltTray.Poc.WebView2`** | **14** | **2,657** | **2,341** | `.html` (HTML+CSS+JS): 1f / 1,267r / 1,127nb · `.cs`: 13f / 1,390r / 1,214nb *(excl. `WebView2BenchmarkRunner.cs` [163r/143nb]: 13f / 2,494r / 2,198nb)* |
| **`VoltTray.Poc.Wpf`** | **21** | **2,485** | **2,216** | `.xaml`: 3f / 988r / 926nb · `.cs`: 18f / 1,497r / 1,290nb *(excl. `WpfBenchmarkRunner.cs` [194r/164nb]: 20f / 2,291r / 2,052nb)* |

**Maintainability Impact:** Replacing the `53`-file (`5,039` raw / `4,426` non-blank line) Popover/Tray/Tokens/Atoms slice of `src/VoltTray.UI` with `VoltTray.Poc.Avalonia`'s declarative structure (`2,066` raw / `1,850` non-blank lines excluding the benchmark runner) cuts the UI slice footprint by **~59%** (`-2,973` raw / `-2,576` non-blank lines) while removing `100%` of manual coordinate hit-testing (`PopoverHitTestLayout`), manual tooltip bounding boxes (`PopoverTooltipLayout`, `PopoverOverlayRenderer`), manual calendar cell drawing (`HistoryCardRenderer`), and `WM_PAINT`/`BitBlt` buffer management (`PopoverPainter`, `SkiaPopoverSurfaceRenderer`).

### 5.2 Declarative Syntax Cleanliness
- **Avalonia UI (`PopoverWindow.axaml`, `App.axaml`)**: Cleanest XAML dialect tested. Supports concise `RowDefinitions="48,12,186,12,98,12,252,14,44"`, `Spacing="5"` on `StackPanel`/`UniformGrid`, compiled bindings (`x:CompileBindings="True"`), inline boolean negation (`IsVisible="{Binding !IsPcOff}"`) without `IValueConverter` boilerplate, `ToolTip.Tip="{Binding TooltipText}"`, and native `ThemeDictionaries` (`Dark`/`Light`).
- **WPF `.NET 10` (`PopoverWindow.xaml`, `ThemeResources.xaml`, `WpfThemeService.cs`)**: Noticeably more verbose (`+182` raw XAML lines and `+5` files over Avalonia): requires `<Grid.RowDefinitions>` XML element trees, `BooleanToVisibilityConverter` / dedicated `Visibility` properties on view models, manual `Margin` spacing on every stacked element, `#pragma warning disable WPF0001` for experimental `.NET 10` `Application.ThemeMode`, and imperative `ResourceDictionary` brush reassignment in `WpfThemeService.cs` to synchronize custom hex tokens.
- **WebView2 (`Assets/popover.html`)**: Clean CSS Grid/Flexbox and CSS custom properties (`:root` variables), **but** duplicates state synchronization across an imperative JSON/DOM bridge (`PostWebMessageAsJson` + `WebView2JsonContext` + `432`-line inline `<script>`) and sacrifices type-safe compiled bindings.
- **Baseline (`src/VoltTray.UI`)**: Pure imperative C# (`SKCanvas.DrawText`, `DrawRoundRect`, manual `SKRect` coordinate math, `Win32User32Methods`/`GdiNative`). Fast at runtime, brittle to extend with Settings, Multi-UPS selectors, or multi-chart views.

### 5.3 Presentation Quality, `TryGetIconRect()` & Hexagonal Port Fit

| Aspect | `Baseline` (`src/VoltTray.UI`) | `Avalonia-Software` | `WPF-Fluent` | `WebView2-OnDemand` |
|---|---|---|---|---|
| **Win11 Acrylic / Backdrop** | Native DWM `DWMSBT_TRANSIENTWINDOW` + rounded corners (`DwmSetWindowAttribute`) | `TransparencyLevelHint="AcrylicBlur"` + `Background="Transparent"` (`CornerRadius="16"`) | `AllowsTransparency="True"` disables hardware DWM blur (`SurfaceBrush` fallback unless custom `DwmSetWindowAttribute` interop added) | Opaque CSS surface (`border-radius: 16px` inside WinForms `Form`) |
| **Dynamic `MonthRows` (`5`/`6`) & Tooltips** | Manual `SKCanvas` grid + `PopoverTooltipLayout` / `PopoverOverlayRenderer` | Declarative `UniformGrid Rows="{Binding MonthRows}"` + native `ToolTip.Tip` | Declarative `UniformGrid Rows="{Binding MonthRows}"` + native `ToolTip` | CSS Grid + DOM hover tooltip |
| **`ScottPlot 5` Integration** | Direct `SKCanvas` (`ScottPlotHistoryBarRenderer`) | Native `ScottPlot.Avalonia` (`AvaPlot`, CPU Skia) | `ScottPlot.WPF` (`WpfPlot`, SkiaSharp CPU `SKElement`) | Server-side `Plot.GetSvgXml()` over `PostWebMessageAsJson` |
| **Dark / Light Toggling** | Immediate re-render (`2.10 ms`) | Dynamic `RequestedThemeVariant` (`19.39 ms`) | `ThemeMode` + `WpfThemeService` (`75.11 ms`) | CSS class toggle (`11.14 ms`) |
| **`TryGetIconRect()` Parity** | Implemented (`Shell_NotifyIconGetRect` in `TrayRenderer`) | **POC gap** (currently anchors to work-area bottom-right; ~20-line Win32 `Shell_NotifyIconGetRect` helper needed in production `ITrayIconView`) | **POC gap** (cursor-monitor work-area bottom-right; needs `Shell_NotifyIconGetRect`) | **POC gap** (cursor-monitor work-area bottom-right; needs `Shell_NotifyIconGetRect`) |
| **Hexagonal Port Fit** | Implements `IPopoverView`, `ITrayIconView`, `IExitDialogView`, `IContextMenuView`, `ITaskbarPillView` | 1:1 clean fit behind `IPopoverView`, `ITrayIconView`, `IExitDialogView`, `IContextMenuView`; preserves `ITaskbarPillView` (`TaskbarPill/`). Enables `Avalonia.Headless.XUnit` | Clean XAML fit behind non-pill ports, but fails RAM/Fluency/GDI gates | Requires WinForms/Win32 `ITrayIconView` + async teardown `IPopoverView` |

---

## 6. Architectural Recommendation & Migration Scope

### 6.1 Decision
- **Adopt `Avalonia UI 12.2.1` (`Win32RenderingMode.Software`)** inside `src/VoltTray.UI` for VoltTray v2 (Settings, Multi-UPS, 24h charts), keeping `VoltTray.Core`, `VoltTray.Infrastructure`, and `VoltTray.Shared` **100% untouched** and retaining `VoltTray.UI/TaskbarPill/` (`1,542` raw / `1,320` non-blank lines) as the Win32 `CsWin32` micro-adapter behind `ITaskbarPillView`.
- **Do NOT adopt `WebView2` (`PhotinoX.Blazor` or raw `WebView2`) or `WPF (.NET 10 Fluent)`** — both triggered multiple `Kill` bands (`4.68 s` reopen latency + external runtime for `WebView2`; `79.83 MB` standby RAM + `141.45 ms` 2-tab P95 + `+612` GDI object growth for `WPF-Fluent`).

### 6.2 Production Migration Considerations (3 Concrete Items)
1. **Tray Anchor Parity (`ITrayIconView.TryGetIconRect()`)**: Pair Avalonia `TrayIcon` (or keep `TrayRenderer`) with a ~20-line Win32 `Shell_NotifyIconGetRect` `[LibraryImport]` helper so Popover placement anchors directly above the system tray icon / Taskbar Pill on multi-monitor / top / side taskbar layouts.
2. **Standby Memory SLA Alignment (`22.75 MB` vs v1 `25 MB` test)**: `Avalonia-Software` averaged `22.75 MB` in 10-minute standby (passing the RFC's `<= 45 MB` target by `> 22 MB`, and under `25 MB` by `2.25 MB`). During production integration, instantiate `PopoverWindow` lazily on first open (and verify post-close backing-store trim) and align `MemorySLA` thresholds with v2 budgets so `testhost` variance does not flake.
3. **Native AOT Tooling**: `VoltTray.Poc.Avalonia` is already verified `EnableAotAnalyzer=true` / `EnableTrimAnalyzer=true` clean (`0` warnings) and trims to **`20.28 MB`**. Installing the Visual Studio "Desktop development with C++" workload (`link.exe`) enables full `PublishAot=true` builds in CI/release pipelines.

---

## 7. Acceptance Criteria Checklist (`ORIGINAL_REQUEST.md`)

- [x] **Branch isolation & untouched core/infra/UI**: All spike code lives on `spike/ui-framework-eval` (from `origin/main` @ `3d74834`); `git diff origin/main -- src/ tests/ VoltTray.sln` is empty; `Mockups/` and `Execute/` remain untracked and uncommitted.
- [x] **Production solution hygiene**: `dotnet build VoltTray.sln -c Release --no-incremental` passes with `0` warnings and `dotnet test VoltTray.sln -c Release --no-build` passes (`MemorySLA` verified both excluded and isolated).
- [x] **All POC projects compile & publish (`Release` `win-x64`)**: `FrameworkUiPoc.sln` compiles with `0` warnings/errors and produces `dotnet publish -c Release -r win-x64` artifacts for `Baseline`, `Avalonia` (trimmed & untrimmed), `WebView2`, and `Wpf`.
- [x] **Reproducible full-tree Release benchmark (`600s` + `20` cycles + `30s` settle)**: `benchmark-ui-frameworks.ps1` executed against all **5** targets (`Baseline`, `Avalonia-Software`, `Avalonia-GPU`, `WebView2-OnDemand`, `WPF-Fluent`) measuring full process tree standby RAM/CPU/GPU, 20 cycles with `Stopwatch` latencies, post-GC RAM/GDI/handles, publish size, and cold start.
- [x] **Three-tier Tolerance-Band evaluation**: All 5 targets explicitly scored against **Target / Acceptable Tolerance / Kill** in both `benchmarks/benchmark-summary.{json,csv}` and §4 above.
- [x] **Layout A declarative parity & R5 decision**: Each finalist POC implements the Layout A slice (`5 Days` `ScottPlot 5`, dynamic `Month` grid with per-day tooltips, `Outage Days`, Dark/Light toggle, `TrayIcon`, `2s` polling) using its native declarative syntax, contrasted against `src/VoltTray.UI` LOC/architecture with a clear evidence-backed recommendation.

---

## 8. Addendum (`spike/mewui-poc`): MewUI `0.22.1` (`MewCharts` vs `ScottPlot 5`) vs Avalonia `12.2.1` (`Software`)

> **Measurement Note**: Both `MewUI` variants were measured on branch `spike/mewui-poc` in `Release` `win-x64` (`PublishTrimmed=true`, `PublishSingleFile=true`, `MewUIBackend=Gdi`, `EnableAotAnalyzer=true`) with **`120s` standby** (vs `600s` for the initial 5 targets), **`20` interaction cycles**, and **`30s` post-GC settle**.
> **NuGet `0.22.1` Gap**: Contrary to upstream GitHub `main` docs, `Aprillz.MewUI` `0.22.1` on NuGet does **not** yet ship `TrayIcon` (requiring `Win32TrayHost` via `Shell_NotifyIconW` `[LibraryImport]`, and explicit `Win32Platform.Register()` / `GdiBackend.Register()` calls so trimming preserves platform/backend initialization).

### 8.1 Measured Comparison vs `Baseline` & `Avalonia-Software`

| Metric | `Baseline` (`Win32 + SkiaSharp`) | `Avalonia-Software` (`12.2.1`) | `MewUI-MewCharts` (`0.22.1`) | `MewUI-ScottPlot` (`0.22.1`) |
|---|---:|---:|---:|---:|
| **Standby Private WS (`MB`)** | `11.71` *(Target)* | `22.75` *(Target)* | **`5.85`** *(Target)* | **`5.92`** *(Target)* |
| **Idle CPU (`%`)** | `0.011%` *(Target)* | `0.010%` *(Target)* | `0.018%` *(Target)* | **`0.009%`** *(Target)* |
| **Idle GPU Processes** | `0` *(Target)* | `0` *(Target)* | `0` *(Target)* | `0` *(Target)* |
| **Warm Open Mean / P95 (`ms`)** | `13.38 / 9.11` *(Target)* | `39.08 / 31.97` *(Target)* | `32.10 / 42.06` *(Target)* | `32.88 / 16.73` *(Target)* |
| **2-Tab Switch Mean / P95 (`ms`)** | `19.86 / 23.95` *(Target)* | `38.87 / 56.95` *(Acceptable)* | `35.15 / 51.98` *(Acceptable)* | **`31.25 / 35.55`** *(Target)* |
| **Post-Settle Tree Private WS (`MB`)** | `21.04` | `50.21` | `32.80` | `37.20` |
| **Post-Settle GDI Objects** | `45` | `24` | `27` | `27` |
| **Cold Start Warm (`ms`)** | `657.89` | `2,063.65` | `1,060.52` | `1,060.41` |
| **Published `win-x64` Exe (`MB`)** | `90.71` *(Acceptable)* | `20.28` *(Target, trimmed)* | **`11.53`** *(Target, zero Skia)* | `16.89` *(Target, trimmed)* |
| **Authored UI LOC (excl. runner)** | `5,039` raw | `2,066` raw | **~820** raw | **~843** raw |
| **Overall Tolerance Verdict** | **Acceptable** | **Acceptable** | **Acceptable** | **Target** |

### 8.2 Chart Engine Delimitation: `ScottPlot 5` vs `Aprillz.MewUI.MewCharts`

| Criterion | `Aprillz.MewUI.MewCharts` (`0.22.1`) | `ScottPlot 5.1.59` (`SkiaSharp` / `AvaPlot`) |
|---|---|---|
| **SkiaSharp Dependency** | **None** (`0` native `libSkiaSharp.dll`) | Requires `SkiaSharp` (`+5.36 MB` exe: `16.89 MB` vs `11.53 MB`) |
| **Standby RAM Impact** | `5.85 MB` | `5.92 MB` (`+0.07 MB` — negligible in standby) |
| **Warm Tab-Switch P95 Latency** | `51.98 ms` *(Acceptable)* | **`35.55 ms`** *(Target — 16.4 ms faster)* |
| **API Ergonomics & Layout A Parity** | `LiveChartsCore` Cartesian wrapper (`ColumnSeries<double>`); built for animated series rather than static rounded bar pills + dashed PC-off markers | Full pixel/axis control (`BarPlot`, `NumericManual` ticks, frameless layout, exact severity colors, shared directly with existing `VoltTray` logic) |
| **v2 Readiness (24h Zoom / Pan)** | Built-in interactive hover tooltips & zoom via `LiveChartsCore` | Built-in zoom/pan + consistent rendering across `SkiaSharp` / `Avalonia` / `MewUI` |

**Delimitation Verdict**:
- **Inside `MewUI`**: `MewUI-ScottPlot` actually achieved the **only `Target` overall score** across all 7 targets (`5.92 MB` standby, `0.009%` CPU, `16.73 ms` P95 open, `35.55 ms` P95 tab switch, `16.89 MB` trimmed exe). Removing `SkiaSharp` via `MewCharts` saves **`5.36 MB`** on disk (`11.53 MB` vs `16.89 MB`), at the cost of `16.4 ms` slower P95 tab-switch (`51.98 ms`) and less direct control over VoltTray's custom bar/PC-off styling. Unless strict `< 12 MB` binary size is mandatory, **`ScottPlot 5` remains the cleaner chart engine** (and avoids rewriting existing `ScottPlot` chart code).
- **MewUI vs Avalonia for Production v2**: Empirically, **MewUI `0.22.1` (`Gdi`) beats Avalonia on raw footprint** (`5.9 MB` vs `22.75 MB` standby; `~820–843` vs `2,066` LOC; `11.5–16.9 MB` vs `20.28 MB` binary). However, **Avalonia `12.2.1` (`Software`)** still wins on **production maturity & ecosystem safety** (`TrayIcon`, XAML/AXAML tooling, `Avalonia.Headless.XUnit`, Win11 `AcrylicBlur`, and commercial/multi-maintainer backing vs MewUI `0.22.1` pre-1.0 API churn, missing `TrayIcon` in `0.22.1` NuGet, and single-maintainer bus factor). Choose **Avalonia (`Software`)** for low-risk maintainability, or **MewUI + `ScottPlot 5`** only if extreme `< 10 MB` standby RAM is prioritized over framework maturity.

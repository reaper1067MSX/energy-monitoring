# VoltTray UI Framework Evaluation Spike (`framework-ui-poc`)

> **Branch**: `spike/ui-framework-eval` (branched from `origin/main` @ `3d74834`)  
> **Isolation Invariant**: `src/VoltTray.Core`, `src/VoltTray.Infrastructure`, `src/VoltTray.UI`, `tests/`, and `VoltTray.sln` remain **100% unmodified**. Local `Mockups/` and `Execute/` folders remain untracked and uncommitted.

## Purpose

This directory houses the self-contained `.NET 10` (`net10.0-windows`) proof-of-concept implementations, reproducible Release benchmark harness, and comparative architectural analysis evaluating Windows UI frameworks against VoltTray's current `Win32 + SkiaSharp` baseline across:

- **Standby Private Working Set** (full process tree over 10 minutes with `2s` polling)
- **Idle CPU % & Idle GPU / Child Process Hygiene**
- **Interaction Fluency & Leak Check** (`20` open / tab / tooltip / theme / close cycles + `30s` post-GC settle)
- **Packaging & Cold Start** (`dotnet publish -c Release -r win-x64`)
- **Presentation Quality, Declarative Syntax Cleanliness & Hexagonal Port Fit**

## Directory Layout

| Path | Role |
|---|---|
| [`FRAMEWORK_RESEARCH.md`](FRAMEWORK_RESEARCH.md) | R2 research matrix evaluating 13 `.NET 10` Windows UI candidates and NuGet/toolchain findings |
| [`COMPARATIVE_REPORT.md`](COMPARATIVE_REPORT.md) | R5 full 5-target Tolerance-Band Scorecard, LOC/syntax comparison, and architectural recommendation |
| [`benchmark-ui-frameworks.ps1`](benchmark-ui-frameworks.ps1) | Reproducible Release `win-x64` benchmark runner measuring full process trees across all 5 targets |
| [`FrameworkUiPoc.sln`](FrameworkUiPoc.sln) | Isolated solution containing `Shared`, `Baseline`, `Avalonia`, `WebView2`, `Wpf`, and `MewUI` |
| [`VoltTray.Poc.Shared/`](VoltTray.Poc.Shared/) | Deterministic `2s` simulated UPS telemetry, 30-day/5-day/outage history, Layout A DTOs, palette tokens, and CLI benchmark contracts |
| [`VoltTray.Poc.Baseline/`](VoltTray.Poc.Baseline/) | Thin benchmark host wrapping production `src/VoltTray.UI` (`Win32 + SkiaSharp`) without modifying `src/` |
| [`VoltTray.Poc.Avalonia/`](VoltTray.Poc.Avalonia/) | Finalist 1: `Avalonia UI 12.2.1` (`Fluent2`) + `ScottPlot.Avalonia 5.1.59`, supporting `--software` and `--gpu` (`AngleEgl`) |
| [`VoltTray.Poc.WebView2/`](VoltTray.Poc.WebView2/) | Finalist 2: On-demand `Microsoft.Web.WebView2 1.0.4370.26` + `ScottPlot 5.1.59` SVG + WinForms `NotifyIcon` (with `PhotinoX.Blazor` empirical notes in [`VoltTray.Poc.WebView2/README.md`](VoltTray.Poc.WebView2/README.md)) |
| [`VoltTray.Poc.Wpf/`](VoltTray.Poc.Wpf/) | Finalist 3: `WPF (.NET 10)` Fluent `ThemeMode` + `ScottPlot.WPF 5.1.59` + `H.NotifyIcon.Wpf 2.4.1` |
| [`VoltTray.Poc.MewUI/`](VoltTray.Poc.MewUI/) | `Aprillz.MewUI 0.22.1` (`Gdi`) + `Win32TrayHost`, supporting conditional `ChartEngine=MewCharts` vs `ChartEngine=ScottPlot` (`spike/mewui-poc`) |
| [`benchmarks/`](benchmarks/) | Committed raw and merged 5-target benchmark artifacts ([`benchmark-summary.csv`](benchmarks/benchmark-summary.csv), [`benchmark-summary.json`](benchmarks/benchmark-summary.json)) |

## Build, Run & Benchmark Commands

### 1. Build All Spike Projects (`Release`)
```powershell
dotnet build framework-ui-poc/FrameworkUiPoc.sln -c Release -m:1 --no-incremental
```

### 2. Launch Interactive Mode (Tray Icon + Layout A Popover)
```powershell
# Baseline (Win32 + SkiaSharp)
dotnet run --project framework-ui-poc/VoltTray.Poc.Baseline -c Release -- --demo-date 2026-12-01

# Avalonia Software (CPU Skia) or GPU (AngleEgl)
dotnet run --project framework-ui-poc/VoltTray.Poc.Avalonia -c Release -- --software --demo-date 2026-12-01
dotnet run --project framework-ui-poc/VoltTray.Poc.Avalonia -c Release -- --gpu --demo-date 2026-12-01

# WebView2 On-Demand
dotnet run --project framework-ui-poc/VoltTray.Poc.WebView2 -c Release -- --demo-date 2026-12-01

# WPF (.NET 10 Fluent)
dotnet run --project framework-ui-poc/VoltTray.Poc.Wpf -c Release -- --demo-date 2026-12-01
```

### 3. Run the Reproducible Release Benchmark Suite
```powershell
# Full 5-target 10-minute standby + 20-cycle run (~55 minutes total)
powershell -NoProfile -ExecutionPolicy Bypass -File .\framework-ui-poc\benchmark-ui-frameworks.ps1 -StandbySeconds 600 -Cycles 20 -SettleSeconds 30 -DemoDate 2026-12-01

# Single target or smoke run
powershell -NoProfile -ExecutionPolicy Bypass -File .\framework-ui-poc\benchmark-ui-frameworks.ps1 -Targets Avalonia-Software -StandbySeconds 60 -Cycles 5 -SettleSeconds 5 -DemoDate 2026-12-01
```

## Key Outputs
- **Full R2 Research**: [`FRAMEWORK_RESEARCH.md`](FRAMEWORK_RESEARCH.md)
- **Final R5 Comparative Report & Recommendation**: [`COMPARATIVE_REPORT.md`](COMPARATIVE_REPORT.md)
- **5-Target Consolidated Metrics**: [`benchmarks/benchmark-summary.csv`](benchmarks/benchmark-summary.csv) & [`benchmarks/benchmark-summary.json`](benchmarks/benchmark-summary.json)

## Deferred Post-Selection Investigation (Next Phase Once UI Engine Is Chosen)
Tracked for execution after finalizing the **Avalonia UI `12.2.1` vs MewUI `0.22.1`** decision (`EVALUACION_UI_AOT_SKIA_TRA-PAR-2.md`):

1. **Design System Plugins & `PublishAot=true` Warnings (`IL2026` / `IL3050`)**:
   - **Avalonia path**: Audit `FluentAvaloniaUI`, `Semi.Avalonia` / `Ursa.Avalonia` (`DatePicker`, `TimePicker`, `DataGrid`, `Toast`, `Drawer`), and `SukiUI` under `PublishAot=true` + `PublishTrimmed=true` on `win-x64` (requires VS C++ `link.exe`).
   - **MewUI path**: Scope engineering effort for custom `DatePicker` / popup / overlay controls not included in third-party libraries.
2. **Existing `SKCanvas` Interop**:
   - Validate `ICustomDrawOperation` + `ISkiaSharpApiLeaseFeature` (Avalonia) vs `Aprillz.MewUI.Skia` (`SkiaCanvasView`) for reusing custom SkiaSharp gauges/glyphs without rewriting drawings.
3. **Zero-Leak Native System Tray Stress Test**:
   - Validate `SKBitmap (Bgra8888)` -> `CreateIconIndirect` (`[LibraryImport]`) -> `Shell_NotifyIconW` (`NIM_ADD`/`NIM_MODIFY`) + `DestroyIcon(oldHIcon)` (or AOT-safe `H.NotifyIcon` core) across `1,000` consecutive telemetry updates with constant Windows GDI Object count.
   - *(Note: `native-sdk.dev` was ruled out as incompatible — TypeScript/Zig toolkit with no .NET/SkiaSharp interop.)*

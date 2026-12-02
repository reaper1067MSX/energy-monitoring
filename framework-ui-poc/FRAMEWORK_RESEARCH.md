# R2 Framework Research — .NET 10 Windows UI Evaluation for VoltTray

> **Spike Branch**: `spike/ui-framework-eval` (branched from `origin/main` @ `3d74834`)  
> **Scope**: Evaluate `.NET 10` (`net10.0-windows`) UI frameworks against VoltTray's current `Win32 + SkiaSharp` baseline across resource budgets, GPU hygiene, interaction fluency, declarative maintainability, packaging, and hexagonal port fit.

---

## 1. Executive Summary & R2 Decision

VoltTray's current UI (`src/VoltTray.UI`) cleanly isolates `VoltTray.Core` and `VoltTray.Infrastructure` behind five hexagonal ports (`IPopoverView`, `ITrayIconView`, `IExitDialogView`, `IContextMenuView`, `ITaskbarPillView`), yet its internal implementation relies on manual `SKCanvas` painting, coordinate hit-testing, and `WM_PAINT`/`BitBlt` plumbing (**72 authored `.cs` files / 5,950 non-blank lines, 6,812 raw physical lines**; **78 files / 6,016 non-blank lines** including `obj/` generated files).

After auditing **13 candidate options** (`1` Baseline + `3` Finalists + `9` Eliminated = `13` matrix rows in §4) and verifying live NuGet `.nuspec` dependency graphs and `.NET 10` (`SDK 10.0.203`) compatibility on Windows 11 x64:

- **Baseline Retained for Reference**: **`Win32 + SkiaSharp` (`src/VoltTray.UI`)** — establishes the low-memory, zero-GPU, instant-start baseline against which every declarative framework must justify its overhead.
- **3 R3 Finalists Selected for POC Implementation & R4 Benchmarking**:
  1. **Avalonia UI `12.2.1`** (`Avalonia.Desktop 12.2.1` + `Avalonia.Themes.Fluent2 12.2.1` + `ScottPlot.Avalonia 5.1.59`) — native `net10.0` TFM, official `PublishAot=true`, built-in `TrayIcon`, Skia-backed rendering with explicit `Win32RenderingMode.Software` vs `AngleEgl` control to test zero-GPU standby directly.
  2. **WebView2 On-Demand (`PhotinoX.Blazor 5.5.0` / `Microsoft.Web.WebView2 1.0.4370.26` + `ScottPlot.Blazor 5.1.59`)** — `.NET 10` successor path after eliminating upstream `Photino.Blazor 4.0.13` (which stops at `net9.0` with no `net10.0` TFM), enabling near-direct reuse of `Mockups/volttray_ui_studio.html` HTML/CSS while strictly testing whether full WebView2 create/destroy teardown on Popover close achieves `0` resident GPU processes and `< 120 ms` reopen latency.
  3. **WPF (`.NET 10` Fluent)** (`net10.0-windows` built-in `ThemeMode` + `ScottPlot.WPF 5.1.59` + `H.NotifyIcon.Wpf 2.4.1`) — selected over **WinUI 3 + WinUIEx** as the native Windows XAML finalist because all key packages natively target `net10.0-windows7.0` with zero WASDK version skew, `0` Chromium/external runtime processes, mature XAML/tooltips, and predictable standby footprint in the target/acceptable tolerance range.
- **9 Candidates Eliminated in R2** *(matching rows #4–#12 in §4; `Photino.Blazor 4.0.13` is already accounted for inside Finalist 2 above)*: `WinUI 3 + WinUIEx` (severe `Microsoft.WindowsAppSDK` version skew across `1.5`/`1.6`/`1.8` vs `2.7.0`, no native `TrayIcon`, heavy unpackaged runtime/size), `WinForms (.NET 10)` (imperative layout only), `Uno Platform` (`ScottPlot.WinUI` pins `Uno.WinUI 6.2.58` vs `6.7.424` Skia Win32 vs `7.0.65`), `.NET MAUI / Blazor Hybrid` (missing `maui-windows` workload + combines WinUI + WebView2 overhead), `Eto.Forms` (imperative UI + `ScottPlot.Eto` pins `2.8.3` vs `2.13.0`), `WPF/WinForms BlazorWebView` (combines WPF/WinForms host + WebView2 weight), `XAML Islands` (legacy HWND/focus interop, no `.NET 10` AOT), `ImGui / Silk.NET` (no `net10.0` TFM, immediate-mode loop, no `ScottPlot`), and `VelloSharp` (`0.5.0-alpha.3` pre-alpha 2D engine, `net8.0`).

---

## 2. Baseline & Design-System Context

### 2.1 `src/VoltTray.UI` Footprint & Build Profile
- **Verified Codebase Size**:
  - **Authored source (excluding `obj/` and `bin/`)**: **`72` `.cs` files / `5,950` non-blank lines (`6,812` raw physical lines)**.
  - **All `.cs` files (including `obj/` generated `CsWin32`/assembly files)**: **`78` `.cs` files / `6,016` non-blank lines** (the RFC cited an earlier `78` files / `6,886` raw-lines snapshot prior to slice refactoring).
- **Project Configuration (`src/VoltTray.UI/VoltTray.UI.csproj`)**:
  - `TargetFramework`: `net10.0-windows`, `Nullable=enable`, `ImplicitUsings=enable`, `TreatWarningsAsErrors=true`, `AllowUnsafeBlocks=true`, `CsWin32PlatformTarget=x64`.
  - Packages: `SkiaSharp 4.158.0`, `ScottPlot 5.1.59`, `Svg.Skia 5.2.4`, `Microsoft.Windows.CsWin32 0.3.371`.
  - Host (`src/VoltTray/VoltTray.csproj`): `OutputType=WinExe`, `net10.0-windows`, `Microsoft.Extensions.DependencyInjection 10.0.0` (AOT not enabled in v1).
- **Verified Host Toolchain Constraint (M1 Empirical Probe)**:
  - **MSVC C++ linker (`link.exe`) / Visual Studio "Desktop development with C++" workload is NOT installed on this host**: `dotnet publish -c Release -r win-x64 -p:PublishAot=true` fails at native link time with `error : Platform linker not found` (`Microsoft.NETCore.Native.Windows.targets`).
  - Conversely, `EnableAotAnalyzer=true` (`IsAotCompatible=true`, `IsTrimmable=true`, `JsonSerializerIsReflectionEnabledByDefault=false`) and `dotnet publish -c Release -r win-x64 -p:PublishTrimmed=true -p:SelfContained=true` succeed with `0` warnings.
  - **M2/R4 Implication**: Unless the VS "Desktop development with C++" workload is installed on this host, `VoltTray.Poc.Avalonia` evaluates **AOT-clean static analysis (`EnableAotAnalyzer=true`) + trimmed self-contained single-file (`PublishTrimmed=true`, `SelfContained=true`)** on this machine rather than native MSVC-linked `PublishAot=true` binaries.
- **Maintenance Hotspots Identified by RFC & Code Inspection**:
  - `SkiaPopoverSurfaceRenderer.cs` (~732 lines): pixel-by-pixel manual card, typography, progress bar, and button painting.
  - `PopoverPainter.cs` (~607 lines): Win32 `HWND`, `WM_PAINT`/`BitBlt`, acrylic backdrop P/Invoke, and mouse hit-testing.
  - `HistoryCardRenderer.cs` (413 lines) + `PopoverTooltipLayout.cs` (155 lines): manual 7×`MonthRows` (legacy `7×5` in RFC) calendar drawing, legend placement, outage rows, and custom tooltip hitboxes.
  - `TaskbarPillWindow.cs` (686 lines) + `Win32TrackingTooltipProvider.cs` (~276 lines): layered Win11 window anchored to `Shell_TrayWnd`. **Architectural invariant**: `ITaskbarPillView` stays a Win32 `CsWin32` micro-adapter regardless of which UI framework replaces the Popover, Tray, Menu, and Exit Dialog.

### 2.2 Reconciling Design Assets (`Assets/volttray-handoff/` vs Layout A)
- **`Assets/volttray-handoff/` (v1 alpha spec)**: Defines a `372 px` popover width, `#2B2B2B`/`#202020` dark palette (`tokens/design-tokens.json`), `trayIconPx: [16, 20, 24, 32]`, `DWMSBT_TRANSIENTWINDOW` transient Acrylic (Win11 build `22621+` with opaque + `SPI_GETHIGHCONTRAST` fallbacks), `AppsUseLightTheme` vs `SystemUsesLightTheme`, `26` SVG icons (`assets/icons/*.svg`), and `i18n/strings.{en,es}.json`.
- **`Mockups/volttray_ui_studio.html` & Production `src/VoltTray.UI` (Layout A)**: Evolved to the **`400 × 708`** Split-Cockpit + Energy & Grid History layout:
  - Dark surface `#1B1D24` / inset `#262933` / border `#323644` / accent `#38BDF8` (`DarkThemeTokens.cs`) and Light surface `#F8FAFC` / inset `#FFFFFF` / border `#DCE2EC` / accent `#0369A1` (`LightThemeTokens.cs`).
  - Five vertical bands: Header (`48 px`), `Grid & Inverter` | `Battery` split cards (`186 px`), `Active Load` band with 3 KPIs (`98 px`), `Energy & Grid History` card (`252 px` with `5 Days` `ScottPlot 5` bars + PC-off pill, `Month` calendar grid with outage dots & per-day tooltips, `Outage Days` list, and 4-column KPI footer), and 44 px bottom action dock (`Battery test` / `Mute alarm`), plus 14 metric tooltips.
  - **Dynamic `MonthRows` (`5` or `6` rows)**: Production `HistoryCardRenderer` and `PopoverPresentationBuilder` compute `MonthRows` dynamically (`5` or `6`, e.g., Sunday-start months such as November 2026 span `6` rows). All M2/M3 UI POCs MUST render `MonthRows` dynamically (e.g., variable-row grid) rather than hardcoding 5 rows / 35 cells.
  - Note: `Mockups/volttray_ui_studio.html` uses CDN Tailwind/Google Fonts; any WebView2 POC must inline/bundle local CSS/assets so cold start and offline behavior remain self-contained and fair.

### 2.3 Hexagonal UI Port Blast Radius
| Port Contract (`src/VoltTray.UI`) | External Callers | Replacement Impact Behind Port |
|---|---|---|
| `IPopoverView` | 6 (`HostLifecycle`, `SplitCockpitPresenter`) | Low — 1:1 replacement with framework Popover window/flyout |
| `ITrayIconView` | 8 (`TrayMonitorBootstrapper`, `HostLifecycle`, `TrayStatusSubscriber`, `SplitCockpitPresenter`) | Low — requires `UpdateIcon(state, pct, dpi)`, `SetTooltip`, `Recreate`, `OnTaskbarCreated`, and `TryGetIconRect()` (`Shell_NotifyIconGetRect`) |
| `IExitDialogView` | 2 (`HostLifecycle`) | Trivial — 3-action dialog (`Pause monitoring`, `Close completely`, `Cancel`) |
| `IContextMenuView` | 2 (`HostLifecycle`) | Trivial — native/custom tray context menu |
| `ITaskbarPillView` | 6 (`HostLifecycle`, `TaskbarPillSubscriber`) | Preserved — Win32 layered micro-adapter over `Shell_TrayWnd` |

---

## 3. R4 Three-Tier Tolerance Bands & Evaluation Criteria

All R3 POCs and the Baseline harness share identical Layout A contracts and CLI automation flags via `VoltTray.Poc.Shared` and are evaluated on Windows 11 x64 (`Release`) across the **full process tree** (parent + any child/WebView2/GPU processes):

| Dimension | Target (Green) | Acceptable Tolerance (Yellow) | Kill (Red) | Measurement Method |
|---|---|---|---|---|
| **Standby Private Working Set** *(10-min standby, 2s polling, Popover closed)* | `<= 45 MB` | `45–65 MB` | `> 65 MB` | Sum of Private Working Set across full PID tree (`--standby`) |
| **Idle CPU** *(2s polling, Popover closed)* | `< 0.5%` | `0.5%–2.0%` | `> 2.0%` sustained | Process-tree CPU% sampled over 600s standby window |
| **Idle GPU Processes** *(Popover closed)* | `0` resident GPU processes | `0` resident in standby; transient GPU only while Popover open | Any Chromium/GPU child process resident 24/7 while closed | Process tree inspection (`msedgewebview2.exe`, GPU child processes) |
| **Interaction Fluency & Leak Check** *(20 open/tab/hover/theme/close cycles + 30s post-GC settle)* | `< 50 ms` open & tab switch; ~0 delta | `50–120 ms`; bounded/flat post-GC memory | `> 120 ms` visible lag/flicker or unbounded memory/GDI growth | High-resolution `Stopwatch` (`BenchmarkCycleMetrics`) + post-GC `WorkingSet64`/`PrivateMemorySize64` & GDI handle count |
| **Packaging & Cold Start** *(`dotnet publish -c Release -r win-x64`)* | Native AOT or `< 35 MB` single-file | Self-contained single-file `35–90 MB` with zero external installers | Heavy external runtime dependency or `> 120 MB` unpackaged bloat | Published artifact size on disk + cold-start time to tray ready |
| **Maintainability & Headless Testing** | Declarative XAML/Razor + native tooltips/theming + headless UI tests | Declarative layout with thin Win32 interop helper (`TryGetIconRect`) | Manual coordinate math, hit-testing, or `WM_PAINT`/`BitBlt` | Authored UI LOC vs `5,950`-line baseline + testability |

---

## 4. Comprehensive 13-Candidate Comparison Matrix

NuGet package versions and Target Framework Monikers (TFMs) below were verified against live `api.nuget.org` `.nuspec` manifests on `2026-12-01` under `.NET SDK 10.0.203` (local workloads: none installed).

| # | Candidate | Verified NuGet Packages & `net10` TFM | Declarative UI & Tooltips | Theming & Win11 Acrylic | `TrayIcon` & `TryGetIconRect` | `ScottPlot 5` | AOT / Single-File / External Runtime | Hexagonal Fit | R2 Verdict |
|---:|---|---|---|---|---|---|---|---|---|
| 1 | **Avalonia UI** | `Avalonia` / `Avalonia.Desktop` / `Avalonia.Themes.Fluent2` **`12.2.1`** (`net10.0`), `ScottPlot.Avalonia` **`5.1.59`** (`net10.0`) | AXAML + compiled bindings; native `ToolTip.Tip` | Dynamic `ThemeVariant` (`Dark`/`Light`); `WindowTransparencyLevelHint` AcrylicBlur | Built-in `TrayIcon`; ~20-line Win32 `Shell_NotifyIconGetRect` helper for rect | `ScottPlot.Avalonia 5.1.59` (`AvaPlot`, SkiaSharp `3.119.4`) | Official **Native AOT** (`PublishAot=true`) + self-contained single-file | Excellent (`IPopoverView`, `IExitDialogView`, `Avalonia.Headless.XUnit 12.2.1`) | **Finalist 1 (R3)** |
| 2 | **WebView2 On-Demand** (`PhotinoX.Blazor` / `WebView2` vs `Photino.Blazor`) | `PhotinoX.Blazor` **`5.5.0`** (`net10.0`), `Microsoft.Web.WebView2` **`1.0.4370.26`** (`native0.0`), `ScottPlot.Blazor` **`5.1.59`** (`net10.0`). *(`Photino.Blazor 4.0.13` stops at `net9.0`)* | HTML/CSS/Razor (direct reuse of `volttray_ui_studio.html`); CSS/DOM or native HTML tooltips | CSS variables / `.dark` class; DWM transient acrylic behind transparent WebView | None built-in; requires Win32 `Shell_NotifyIcon` adapter (`ITrayIconView`) | `ScottPlot.Blazor 5.1.59` (SkiaSharp WASM/Blazor canvas) | Single-file host, **depends on Evergreen Edge WebView2 Runtime** (preinstalled Win11) + spawns `msedgewebview2.exe` | Good if WebView created/destroyed on demand; zero-resident-GPU must be proven | **Finalist 2 (R3)** |
| 3 | **WPF (`.NET 10` Fluent)** | Built-in `net10.0-windows` (`ThemeMode`), `ScottPlot.WPF` **`5.1.59`** (`net10.0-windows7.0`), `H.NotifyIcon.Wpf` **`2.4.1`** (`net10.0-windows7.0`) | Mature XAML + bindings; native `ToolTip` | Built-in `.NET 10` `ThemeMode` (`Dark`/`Light`) + DWM acrylic | `H.NotifyIcon.Wpf 2.4.1` (`TaskbarIcon`); `TryGetIconRect` via small P/Invoke | `ScottPlot.WPF 5.1.59` (`WpfPlot`, OpenTK + SkiaSharp) | **No Native AOT**; self-contained single-file (`~65–90 MB`) or framework-dependent (`Microsoft.WindowsDesktop.App 10`) | Very Good — clean XAML views behind all 4 non-pill ports | **Finalist 3 (R3)** |
| 4 | **WinUI 3 + `WinUIEx`** | `Microsoft.WindowsAppSDK` **`2.7.0`**, `WinUIEx` **`2.9.3`**, `H.NotifyIcon.WinUI` **`2.4.1`**, `ScottPlot.WinUI` **`5.1.59`** | WinUI XAML + `x:Bind`; native `ToolTipService` | Native Win11 Mica/Acrylic & `RequestedTheme` | `H.NotifyIcon.WinUI 2.4.1`; `Shell_NotifyIconGetRect` via P/Invoke | `ScottPlot.WinUI 5.1.59` (pins WASDK `1.5.240802000`) | **Severe WASDK pin skew** (`1.5`/`1.6`/`1.8` vs `2.7`); heavy WASDK runtime or `130–200+ MB` self-contained | Medium — packaging & dependency skew hurts tray-app footprint | **Eliminated** |
| 5 | **WinForms (`.NET 10`)** | Built-in `net10.0-windows`, `ScottPlot.WinForms` **`5.1.59`** (`net10.0-windows7.0`) | **Imperative C# Designer code**, no XAML/Razor; basic `ToolTip` | Poor built-in dark mode (`Application.SetColorMode` experimental/partial) | Built-in `NotifyIcon`; lacks `TryGetIconRect` | `ScottPlot.WinForms 5.1.59` | No Native AOT; framework-dependent or single-file desktop runtime | Poor — trades manual Skia code for imperative WinForms layout | **Eliminated** |
| 6 | **Uno Platform** | `Uno.WinUI` **`7.0.65`** (`net10.0`), `Uno.Sdk` **`7.0.22`**, `Uno.WinUI.Runtime.Skia.Win32` **`6.7.424`** | WinUI XAML; `ToolTipService` | WinUI `ThemeResource` / Fluent | No built-in Win32 tray; requires custom Win32 interop | `ScottPlot.WinUI 5.1.59` pins **`Uno.WinUI 6.2.58`** | **Package pin skew** (`6.2.58` vs `6.7.424` vs `7.0.65`); multi-platform abstraction overhead | Poor — cross-platform WinUI shim adds friction for Windows-only tray app | **Eliminated** |
| 7 | **.NET MAUI / Blazor Hybrid** | `Microsoft.Maui.Controls` **`10.0.130`** (`net10.0-windows10.0.19041`), `H.NotifyIcon.Maui` **`2.4.1`**, `ScottPlot.Maui` (`MauiPlot`) | XAML or Blazor Razor | MAUI `AppTheme` + WinUI backdrop | `H.NotifyIcon.Maui 2.4.1` | Official `ScottPlot.Maui` (`MauiPlot` on `SKCanvasView`) | Requires `maui-windows` workload (**not installed**); layers WinUI 3 + WASDK (+ WebView2 in Blazor Hybrid) | Poor — heaviest runtime stack of all candidates | **Eliminated** |
| 8 | **Eto.Forms** | `Eto.Forms` **`2.13.0`** (`net10.0`), `ScottPlot.Eto` **`5.1.59`** (`net10.0`) | **Imperative C# layout**, no declarative XAML | Basic OS theme wrapping; no Win11 Acrylic | Built-in `TrayIndicator`; lacks `TryGetIconRect` | `ScottPlot.Eto 5.1.59` pins `Eto.Forms 2.8.3` | Trim/AOT untested with WinForms/WPF backends; version lag | Poor — does not meet declarative UI objective | **Eliminated** |
| 9 | **WPF/WinForms `BlazorWebView`** | `Microsoft.AspNetCore.Components.WebView.Wpf` / `.WindowsForms` **`10.0.130`** (`net10.0-windows7.0`) | Blazor Razor + HTML/CSS | CSS + host window | Host `NotifyIcon` / `H.NotifyIcon.Wpf` | `ScottPlot.Blazor 5.1.59` | Pulls full `WindowsDesktop` + `AspNetCore.Components.WebView` + `WebView2 1.0.4314.35`; no Native AOT | Strictly dominated by raw WebView2 / `PhotinoX.Blazor` | **Eliminated** |
| 10 | **XAML Islands** | Legacy `Microsoft.Toolkit.Wpf.UI.XamlHost` / WASDK Islands | WinUI XAML inside Win32/WPF | Win11 controls inside legacy HWND | Host-dependent | Fragmented interop | No `.NET 10` AOT path; complex HWND focus/DPI bugs | Poor — superseded by WPF `.NET 10` Fluent or WinUI 3 | **Eliminated** |
| 11 | **ImGui / Silk.NET** | `ImGui.NET` **`1.91.6.1`** (`net8.0`), `Hexa.NET.ImGui` **`2.2.9`** (`net9.0`), `Silk.NET.OpenGL.Extensions.ImGui` **`2.23.0`** (`net5.0`) | **Immediate-mode render loop**, not declarative | Manual styling; continuous GPU frame loop | None | **None** | Continuous GPU/GL context violates `0` idle GPU goal; no `net10.0` TFM | Poor — wrong paradigm for desktop utility tray | **Eliminated** |
| 12 | **VelloSharp** | `VelloSharp` **`0.5.0-alpha.3`** (`net8.0`) | Not a UI framework (2D GPU renderer) | None | None | **None** | Pre-alpha (`0.5.0-alpha.3`), `net8.0`, GPU shader dependencies | Not applicable | **Eliminated** |
| 13 | **Baseline (`Win32 + SkiaSharp`)** | `SkiaSharp` **`4.158.0`**, `ScottPlot` **`5.1.59`**, `Svg.Skia` **`5.2.4`**, `CsWin32` **`0.3.371`** | **Manual `SKCanvas` + coordinate layout** (`5,950` authored lines) | Custom `DarkThemeTokens`/`LightThemeTokens` + Win11 DWM Acrylic | Custom `TrayRenderer` (`Shell_NotifyIcon` + `TryGetIconRect`) | Direct `ScottPlot 5.1.59` (`plot.Render(canvas)`) | Self-contained or framework-dependent (`net10.0-windows`); `0` GPU processes; `< 25 MB` target | Reference architecture (`src/VoltTray.UI`) | **Baseline** |

---

## 5. Candidate-by-Candidate Technical Notes & Hexagonal Port Mapping

### 5.1 Baseline (`Win32 + SkiaSharp`, `src/VoltTray.UI`)
- **Strengths**: Already satisfies memory (`~25 MB` standby target), `0` GPU processes, instant click-to-paint latency, and pixel-accurate DWM transient Acrylic.
- **Weaknesses**: High UI maintenance debt (`5,950` authored lines across `72` files; `> 2,200` lines dedicated to manual coordinates, hit-testing, custom `PopoverTooltipLayout`, and `BitBlt`). Adding Settings, Multi-UPS tabs, or 24h zoomable charts requires manual coordinate plumbing.
- **POC Role**: `VoltTray.Poc.Baseline` wraps production `VoltTray.UI` ports in M2 without modifying `src/` so every R4 metric has an apples-to-apples local measurement.

### 5.2 Finalist 1: Avalonia UI `12.2.1`
- **Verified Stack**: `Avalonia.Desktop 12.2.1` (`Avalonia.Win32` + `Avalonia.Skia` via `SkiaSharp 3.119.4`), `Avalonia.Themes.Fluent2 12.2.1`, `ScottPlot.Avalonia 5.1.59` — all cleanly target `net10.0` with zero dependency skew.
- **Declarative & Hexagonal Fit**:
  - `IPopoverView` -> AXAML `Window` (`SystemDecorations="None"`, `TransparencyLevelHint="AcrylicBlur"`, `ToolTip.Tip` on all 14 metrics, dynamic 7×`MonthRows` (`5` or `6` rows) calendar, `ItemsControl` outage rows, `AvaPlot` for `5 Days`).
  - `ITrayIconView` -> Avalonia `TrayIcon` paired with a ~20-line Win32 `Shell_NotifyIconGetRect` helper (`TryGetIconRect()`) to anchor the Popover precisely above the tray icon.
  - `IExitDialogView` & `IContextMenuView` -> AXAML dialog & `NativeMenu`.
  - **Testing**: `Avalonia.Headless.XUnit 12.2.1` enables fast headless UI behavior tests.
- **Key Risk Tested in R4**: Standby memory floor (`~40–60 MB`) and `Win32RenderingMode.Software` (`--software`, guaranteeing `0` GPU processes) vs `Win32RenderingMode.AngleEgl` (`--gpu`) fluency, plus `EnableAotAnalyzer=true` AOT-clean compilation and `PublishTrimmed=true` self-contained single-file size/compatibility with `ScottPlot.Avalonia` (since this host lacks MSVC `link.exe` for native `PublishAot=true` linking).

### 5.3 Finalist 2: WebView2 On-Demand (`PhotinoX.Blazor 5.5.0` / `Microsoft.Web.WebView2 1.0.4370.26`)
- **NuGet Reality Check**: Upstream `Photino.Blazor 4.0.13` only targets `net8.0` and `net9.0` (depends on `Microsoft.AspNetCore.Components.WebView 9.0.1`). On `.NET 10`, the viable paths are `PhotinoX.Blazor 5.5.0` (`net10.0`, `AspNetCore.Components.WebView 10.0.15`) or raw `Microsoft.Web.WebView2 1.0.4370.26` hosting self-contained local HTML/CSS derived from `Mockups/volttray_ui_studio.html` (plus `ScottPlot.Blazor 5.1.59` or local SVG/Canvas).
- **On-Demand Architecture**: A resident Win32 `TrayIcon` host stays alive at minimal RAM (`0` WebView2 or GPU processes during standby). Clicking the tray icon instantiates the WebView2 Popover window on demand; closing the Popover **disposes and tears down the entire WebView2 controller/environment** so `msedgewebview2.exe` exits completely.
- **Key Risk Tested in R4**:
  1. Does WebView2 teardown cleanly eliminate all `msedgewebview2.exe` child/GPU processes within seconds of Popover close?
  2. What is the **cold-reopen latency** (`Stopwatch` from click to first painted frame) under full create/destroy cycles — does it break the `> 120 ms` Kill threshold?

### 5.4 Finalist 3: WPF (`.NET 10` Fluent)
- **Why WPF over WinUI 3**: Every required package (`ScottPlot.WPF 5.1.59`, `H.NotifyIcon.Wpf 2.4.1`, and `.NET 10` built-in `ThemeMode="Dark" | "Light"`) natively targets `net10.0-windows7.0` without Windows App SDK pin conflicts (`1.5`/`1.6`/`1.8` vs `2.7.0`) or `130–200+ MB` unpackaged runtime distribution.
- **Declarative & Hexagonal Fit**:
  - `IPopoverView` -> borderless Fluent `Window` with `WindowChrome` / DWM transient Acrylic, `UniformGrid` dynamic 7×`MonthRows` (`5` or `6` rows) calendar, `ToolTip` bindings, and `WpfPlot` (`ScottPlot.WPF`).
  - `ITrayIconView` -> `H.NotifyIcon.Wpf 2.4.1` + Win32 `Shell_NotifyIconGetRect` helper.
- **Key Risk Tested in R4**: Standby Private Working Set (`45–75 MB` band), `0` external GPU processes (WPF uses in-process MIL/D3D9/software fallback), and `dotnet publish -c Release -r win-x64` self-contained single-file size vs `< 35 MB` target (`PublishAot` is unsupported in WPF).

### 5.5 Eliminated Candidates (Grouped Summary — Exact 9 Matrix Rows)
1. **WinUI 3 + `WinUIEx`** *(row #4)*: Eliminated due to severe `Microsoft.WindowsAppSDK` dependency skew (`ScottPlot.WinUI 5.1.59` pins WASDK `1.5`, `H.NotifyIcon.WinUI 2.4.1` pins `1.6`, `WinUIEx 2.9.3` pins `1.8`, while latest WASDK is `2.7.0`), missing native `TrayIcon`, and heavy packaging footprint. *(Note: `Photino.Blazor 4.0.13` is evaluated inside §5.3 `WebView2 On-Demand` and eliminated as a `.NET 10` sub-package because its `.nuspec` stops at `net9.0`.)*
2. **Imperative Desktop Frameworks (`WinForms (.NET 10)`, `Eto.Forms`)** *(rows #5, #8)*: Eliminated because both rely on imperative C# layout rather than declarative UI, and `ScottPlot.Eto` pins stale `Eto.Forms 2.8.3` vs `2.13.0`.
3. **Multi-Platform / Hybrid Wrappers (`Uno Platform`, `.NET MAUI / Blazor Hybrid`, `WPF/WinForms BlazorWebView`)** *(rows #6, #7, #9)*: Eliminated due to package pin skews (`Uno 6.2.58` vs `6.7.424` vs `7.0.65`), missing local `maui-windows` workload, or strict dominance by lighter finalists (`BlazorWebView` adds WPF/WinForms host overhead on top of WebView2).
4. **Legacy / Non-Declarative / Pre-Alpha (`XAML Islands`, `ImGui / Silk.NET`, `VelloSharp`)** *(rows #10, #11, #12)*: Eliminated because XAML Islands adds legacy interop without `.NET 10` AOT, ImGui runs a continuous immediate-mode GPU loop without `ScottPlot` or `net10.0`, and `VelloSharp 0.5.0-alpha.3` is a pre-alpha 2D renderer rather than a UI framework.

---

## 6. R3 Finalist Hypotheses & Benchmark Plan

1. **H1 — Avalonia UI `12.2.1` (`--software` vs `--gpu` + AOT-Clean Trimmed Single-File)**:
   - *Hypothesis*: Avalonia in `--software` mode achieves `0` GPU child processes and `< 50 ms` Popover open/tab switch, while `--standby` Private Working Set lands in the `45–65 MB` Acceptable Tolerance band. Because MSVC `link.exe` (VS Desktop development with C++) is absent on this host, M2/R4 verifies `EnableAotAnalyzer=true` (`0` warnings) + `PublishTrimmed=true` self-contained single-file on this machine (with `PublishAot=true` deferred unless C++ Build Tools are installed).
2. **H2 — WebView2 On-Demand (`PhotinoX.Blazor` / `Microsoft.Web.WebView2`)**:
   - *Hypothesis*: Standby RAM with Popover closed will remain minimal (`<= 35 MB`, `0` GPU processes), **but** full WebView2 create/destroy on every Popover open/close will either fail the `> 120 ms` Kill threshold on reopen latency or leave `msedgewebview2.exe` processes temporarily resident during rapid 20-cycle stress.
3. **H3 — WPF (`.NET 10` Fluent)**:
   - *Hypothesis*: WPF will hit `< 50 ms` fluency and `0` external GPU child processes, with standby RAM in the `45–65 MB` Yellow band and self-contained single-file publish size exceeding `35 MB` (Yellow trade-off due to lack of Native AOT).
4. **Shared Execution Harness (`VoltTray.Poc.Shared`)**:
   - Every POC (`Baseline`, `Avalonia`, `WebView2`, `Wpf`) consumes `VoltTray.Poc.Shared` (`SimulatedTelemetryProvider`, `PopoverPresentationBuilder`, `PocThemePalette`, `PocLayoutTokens`, `BenchmarkRunnerOptions`, `BenchmarkCycleMetrics`) and implements identical CLI flags:
     - `--standby [--duration-seconds <N>]` for 10-minute (`600s`) process-tree RAM/CPU/GPU sampling.
     - `--benchmark-cycles 20 --settle-seconds 30 --output <path>` for automated 20-cycle open / `5 Days` -> `Month` -> 5-day hover -> `Outage Days` -> Dark/Light -> close + post-GC leak verification.
     - `--software` / `--gpu` for Avalonia rendering-mode comparison.
     - `--demo-date <yyyy-MM-dd>` (optional, defaults to `null` -> `DateTimeOffset.Now` for 100% production parity; e.g., `--demo-date 2026-12-15` or `2026-11-30` for deterministic mid-month / end-of-month `Month` calendar inspection).
   - **Dynamic Calendar Layout Requirement**: All M2/M3 POC `Month` views MUST render `PopoverLayoutState.MonthRows` (`5` or `6` rows dynamically, e.g., `6` rows for Sunday-start months like November 2026) rather than hardcoding 5 rows.

# VoltTray.Poc.WebView2 (Finalist 2 — WebView2 On-Demand)

## Framework Selection & Empirical `PhotinoX.Blazor 5.5.0` Disqualification
The original R2 shortlist considered `PhotinoX.Blazor 5.5.0` alongside raw `Microsoft.Web.WebView2 1.0.4370.26`. Empirical testing on `.NET 10` (`net10.0-windows`, Windows 11 x64) disqualified `PhotinoX.Blazor 5.5.0` for VoltTray's strict on-demand TrayIcon lifecycle:

1. **Singleton `PhotinoApplication` restriction**: Closing `MainWindow` and attempting to open a second `PhotinoBlazorApp` throws `InvalidOperationException: Cannot create more than one Photino.NET.PhotinoApplication instance`.
2. **Eager startup window**: `PhotinoBlazorApp.Run()` initializes `MainWindow` immediately on launch, spawning a resident `msedgewebview2.exe` process even in `--standby`.
3. **Explicit shutdown hang**: Using `PhotinoShutdownMode.OnExplicitShutdown` and calling `Application.Shutdown()` via `app.Dispatcher.Invoke` after `MainWindow.Close()` hung inside `app.Run()`.

Therefore, `VoltTray.Poc.WebView2` uses **raw `Microsoft.Web.WebView2 1.0.4370.26` + `ScottPlot 5.1.59` (`Plot.GetSvgXml`) + WinForms `NotifyIcon` (`ApplicationContext`)**:
- **Standby (`--standby`)**: `0` `msedgewebview2.exe` child processes (no `WebView2` or `CoreWebView2Environment` created until the user opens the Popover).
- **Strict On-Demand Lifecycle**: On Popover open, creates a borderless `400×708` `Form` + `WebView2` with a per-PID `UserDataFolder` and awaits `CoreWebView2Environment.BrowserProcessExited` on every close (`0` `msedgewebview2.exe` child processes after close).
- **Offline Layout A HTML/CSS**: Embedded `Assets/popover.html` with zero external CDNs, synchronized over `PostWebMessageAsJson` via source-generated `WebView2JsonContext` (`System.Text.Json`).

## Build & Single-File `win-x64` Publish Notes
- **`RemoveUnusedWebView2Wpf` target**: `Microsoft.Web.WebView2` `Common.targets` adds `Microsoft.Web.WebView2.Wpf.dll` on `.NET 5+`, causing `MSB3277` (`WindowsBase 4.0 vs 5.0`) in WinForms-only builds under `TreatWarningsAsErrors=true`. Stripping `Microsoft.Web.WebView2.Wpf` in `BeforeTargets="ResolveAssemblyReferences"` yields `0` warnings.
- **Single-file self-contained publish (`win-x64`)**: `PublishSingleFile=true` + `IncludeNativeLibrariesForSelfExtract=true` + `EnableCompressionInSingleFile=true` bundles native `WebView2Loader.dll`, `libSkiaSharp.dll`, and `libHarfBuzzSharp.dll` into a single standalone executable while relying on the OS Evergreen WebView2 Runtime.

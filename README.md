<p align="center">
  <img src="Assets/icons/volttray-logo.png" alt="VoltTray Logo" width="72">
</p>

# VoltTray — Multi-UPS Energy Monitoring for Windows

**VoltTray** is a lightweight, native Uninterruptible Power Supply (**UPS**) monitor for **Windows 10 and Windows 11 (`win-x64`)**, built to replace legacy Java/Tomcat monitoring suites with direct USB HID communication (**Voltronic Protocol 'T' QS-Hex** and **Megatec ASCII**), a **Fluent 2** interface (automatic Light/Dark theme, EN/ES localization), local **SQLite** power history, and **Velopack** automatic remote updates.

It ships as a per-user installer (`VoltTray.App-win-Setup.exe`, no UAC required) that runs as **a single self-contained `VoltTray.exe` process** (zero external `dotnet.exe` processes, targeting `< 25 MB` standby RAM and `0` manual `[DllImport]` calls).

<p align="center">
  <img src="Assets/volttray-preview.png" alt="VoltTray v1.1.0 Preview: Split-Cockpit Popover, Settings, Critical Alert, and Clock-Adjacent Taskbar Pill" width="900">
</p>

<p align="center">
  <em>VoltTray v1.1.0 live UI renders: Split-Cockpit Popover, Settings, Critical Shutdown Alert, and Clock-Adjacent Taskbar Pill with update indicator.</em>
</p>

---

## What VoltTray Can Do

### 1. Clock-Adjacent Taskbar Pill & System Tray
- **Unified `28×16` 8-State Vector Icon (`TrayIconRasterizer`)**: visualizes *Online*, *Charging*, *AVR Active*, *On Battery*, *Critical Low*, *UPS Fault*, *No Communication*, and *Paused* with crisp SkiaSharp rendering across `100%`, `125%`, `150%`, and `200%` DPI scaling.
- **Two Display Modes**:
  - **Icon + % (Taskbar Pill — Default)**: docked directly **next to the Windows clock** via Windows UI Automation (`UiaTaskbarElementLocator`) and a native C++/WinRT taskbar spacer (`VoltTray.ShellBridge.dll`) with zero-overlap fallback to `TrayLeftMode`; automatically hides when a fullscreen app is active.
  - **Icon only (System Tray)**: compact icon in the Windows notification area.
- **Update Indicator Badge (`UpdateBadgePainter`)**: displays a crisp SkiaSharp accent dot on the tray icon or taskbar pill and appends the available version to the hover tooltip when a new release is ready.
- **Non-Redundant Tooltip**: in *Icon + %* mode, shows DC voltage and estimated runtime without repeating the percentage; in *Icon only* mode, includes `%` and runtime.

### 2. Split-Cockpit Popover (`400×708 px`)
Clicking the tray icon or Taskbar Pill opens the live Split-Cockpit Popover:
- **Header (`B1-Header`)**: UPS model and battery bank in monospace typography, status chip, `Simulation` badge when running under `--dry-run`, and quick theme toggle (`ThemeToggleBtn`).
- **Split Cards (`Grid & Inverter` | `Battery`)**:
  - Input AC voltage, frequency (`Hz`), output voltage, regulation mode (`Line-Int` / `AVR Boost` / `Inverter`), daily AC range, event counters (`AVR` / `Outages`), temperature, and fault threshold reference.
  - Total DC bank voltage, **Peukert runtime estimation** ($k = 1.25$, $\eta = 0.85$), capacity `%`, charge stage (*Float* / *Charging* / *Discharging*), per-cell voltages (`Bat 1` / `Bat 2`), and **auto-shutdown ETA** (`Shutdown ({pct}%): ~{min} min`) while running on battery.
- **Active Load Band**: load percentage and active watts against rated ceiling, `FREE` headroom, `SESSION MAX` peak, and `TODAY` energy usage.
- **Energy & Grid History**:
  - **5 Days**: native bar chart showing daily kWh consumption and dashed markers when the PC was off.
  - **Month**: 30-day calendar with consumption intensity and power-outage indicators.
  - **Outage Days**: detailed log with date, duration on battery, minimum battery voltage, and pre-outage AVR events.
- **Direct Actions & Recovery**:
  - **Battery test (`10 s`)** and **audible alarm mute/unmute (`Q\r`)**.
  - **Paused mode**: countdown banner with an instant `Resume` button.
  - **No communication mode**: replaces split cards with a USB disconnection view featuring **`Retry USB scan`** and **`Open Settings`**, while keeping cached history visible.

### 3. Automatic Protection & Critical Shutdown Alert (`420 px`)
- **Critical Battery Threshold (`5%–40%`)**: triggers after consecutive confirmed readings with `15 s` automatic immunity during self-tests.
- **Pre-Shutdown Countdown (`CriticalShutdownAlertWindow`, `0–300 s`)**: topmost alert displaying `00:SS` countdown, progress bar, live metrics (`INPUT AC`, `BATTERY`, `ACTIVE LOAD`), **`Postpone 5 min`**, and **`Shut down now`**.
- **Safe Simulation / Disabled-Shutdown Awareness**: when `--dry-run` or `AutoShutdownEnabled = false` is active, title, subtitle, and action button adapt to *dismiss alert* so it never promises an automatic Windows shutdown that will not occur.

### 4. Settings, Automatic Updates & Windows 11 Notifications
- **Resizable Settings Window (`SettingsWindow`, `600×720`)**:
  - **UPS Device & Polling**: UPS model preset (`Forza NT-2401PRO`, `Forza FX-2200 LCD`), polling interval (`0.5–30.0 s`), and **`Test connection`**.
  - **Automatic Protection**: automatic safe shutdown toggle, critical battery threshold (`%`), and pre-shutdown warning (`s`).
  - **Appearance & Tray**: Theme (**Auto**, **Dark**, **Light**), taskbar display mode, **`Anchor pill next to Windows clock`** toggle, Windows taskbar settings shortcut, **Start with Windows**, and **overnight auto-mute (`23:00–07:00`)**.
  - **Updates (`S5-UpdatesCard`)**: current version badge, automatic check toggle (`24 h` background schedule via `UpdateCheckScheduler`), channel selector (**Stable** / **Beta**), live download progress bar, and one-click **Check / Download / Restart to apply** powered by **Velopack** GitHub Releases.
- **Tray Context Menu (`232 px`) & Exit Dialog (`380 px`)**: keyboard shortcuts (`Click`, `T`, `M`, `Ctrl+,`), model/status header strip, and exit confirmation displaying the current UPS state.
- **Interactive Windows 11 Toasts**: native WinRT notifications with action buttons (`Open VoltTray`, `Mute alarm`, `Outage Days`, `Retry USB scan`, `Open Settings`) and automatic tray balloon fallback.
- **Automatic Bilingual & Live Reactivity**: detects Windows UI language (`EN`/`ES`) and reacts live to system theme and power broadcasts (`WM_SETTINGCHANGE`, `WM_THEMECHANGED`, `PBT_APMPOWERSTATUSCHANGE`).

---

## Installation & Package Contents

### For End Users (Recommended: Remote Auto-Updates)
1. Download **`VoltTray.App-win-Setup.exe`** (Velopack installer with branded update splash and automatic delta updates) and **`SHA256SUMS.txt`** from [GitHub Releases](https://github.com/reaper1067MSX/energy-monitoring/releases/latest).
   *(An alternative offline Inno Setup installer `VoltTray-Setup-<version>-win-x64.exe` is also attached to each release.)*
2. *(Optional)* Verify installer integrity before running:
   ```powershell
   Get-FileHash .\VoltTray.App-win-Setup.exe -Algorithm SHA256
   ```
3. Run `VoltTray.App-win-Setup.exe`. No administrator/UAC prompt is required (**per-user install**). If upgrading from a legacy `v1.0.0` Inno Setup installation, `InnoMigrationHelper` cleanly uninstalls the legacy copy on first launch while preserving your settings and SQLite history.

### What Gets Installed & How Processes and Data Work
| Area | Behavior |
|---|---|
| **Binary Install Path** | `%LOCALAPPDATA%\VoltTray.App\current\` (Velopack) or `%LOCALAPPDATA%\Programs\VoltTray\` (Inno Setup) |
| **Package Contents** | Self-contained ReadyToRun (`win-x64`) deployment bundling `VoltTray.exe`, embedded .NET runtime (`coreclr.dll`), `VoltTray.ShellBridge.dll` (native C++/WinRT taskbar spacer), **Avalonia UI 12.2.1**, **SkiaSharp 3.119.4**, **Velopack 1.2.161**, `e_sqlite3.dll`, and native libraries (`*.pdb` symbols stripped). |
| **Running Processes** | **1 single process (`VoltTray.exe`)**: requires no pre-installed .NET runtime and spawns zero `dotnet.exe` child processes. |
| **Start Menu & Notifications** | Creates a Start Menu shortcut tagged with `AppUserModelID: VoltTray.Desktop.Monitor` so unpackaged WinRT interactive toasts work on Windows 10/11. |
| **User Data (Preserved)** | `%LOCALAPPDATA%\VoltTray\` stores `settings.json`, the SQLite `WAL` history database, and `.jsonl` diagnostic logs. **Preserved untouched** across updates and default uninstalls. |
| **Safe Upgrade / Uninstall** | Sends `WM_CLOSE` to `VoltTray_TrayHostWindow` to stop polling, remove the tray icon (`NIM_DELETE`), release the taskbar spacer, flush the SQLite WAL, and release the single-instance mutex cleanly before modifying files. |

---

## Supported UPS Models & CLI Options

### Supported Models & Protocols
- **Forza NT-2401PRO** and compatible **Voltronic Protocol 'T' (QS-Hex)** units (9-byte Overlapped HID reports with `0x28` unescaping).
- **Forza FX-2200 LCD** and compatible **Megatec ASCII** (`Q1\r`) units.

### Command-Line Options (`VoltTray.exe`)

| Flag | Description |
|---|---|
| `--simulate`, `--sim`, `--mock` | Runs with simulated telemetry (`SimulatedUpsDevicePort`) without physical UPS hardware. |
| `--dry-run` | Monitors the real UPS while simulating OS shutdown (never powers off Windows). |
| `--interval <ms>` | Overrides the polling interval (`500`–`30000` ms). |
| `--model <nt2401\|fx2200>` | Selects the UPS preset for the session. |
| `--icon-mode <large\|short>` | Forces *Icon + %* (`large`, default) or *Icon only* (`short`) mode. |
| `--taskbar-pill` | Explicitly enables the Taskbar Pill. |
| `--mutex-name <name>` | Overrides the single-instance mutex name (used for isolated E2E testing). |
| `--inspect` | Read-only HID and protocol diagnostic mode (emits no mutating commands by default). |
| `--all-hid` *(with `--inspect`)* | Lists all detected HID devices. |
| `--cmd <qs\|q1\|f\|i>` *(with `--inspect`)* | Executes a specific read-only diagnostic inquiry. |
| `--export <path>` *(with `--inspect`)* | Exports diagnostic capture output as JSON. |

---

## Development, Testing & Packaging

### Prerequisites
- **OS:** Windows 10 (`19041+`) or Windows 11 (`win-x64`).
- **SDK:** [.NET 10 SDK](https://dotnet.microsoft.com/download).
- **Native ShellBridge (optional):** Visual Studio C++ x64 Build Tools + Windows 11 SDK (only needed when rebuilding `src/VoltTray.ShellBridge/`).
- **Packaging (optional):** Velopack CLI (`dotnet tool install -g vpk`) and [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`ISCC.exe`).

### Key Commands

```powershell
# Build entire solution (Release, 0 warnings)
dotnet build VoltTray.sln --no-incremental -c Release

# Run Avalonia headless UI test suite
dotnet test tests\VoltTray.UiTests\VoltTray.UiTests.csproj -c Release --no-build

# Run unit, domain, infrastructure, and architecture boundary tests
dotnet test tests\VoltTray.Tests\VoltTray.Tests.csproj -c Release --no-build --filter "FullyQualifiedName!~Win32UiIntegrationTests&FullyQualifiedName!~TaskbarPillDesktopSmokeTests&FullyQualifiedName!~MemorySLA"

# Run isolated Win32 UI integration, live desktop E2E, and Memory SLA (< 25 MB) tests
dotnet test tests\VoltTray.Tests\VoltTray.Tests.csproj -c Release --no-build --filter "FullyQualifiedName~Win32UiIntegrationTests|FullyQualifiedName~TaskbarPillDesktopSmokeTests"
dotnet test tests\VoltTray.Tests\VoltTray.Tests.csproj -c Release --no-build --filter "FullyQualifiedName~MemorySLA"

# Run in simulated mode from source
dotnet run --project src/VoltTray -- --simulate

# Read-only HID inspection
dotnet run --project src/VoltTray -- --inspect

# Publish self-contained win-x64 binary, pack Velopack release, build Inno Setup installer, and generate SHA256SUMS.txt
.\installer\publish.ps1 -Version "1.1.0" -OutputRoot "scratch\release" -Velopack
```

---

## Architecture (Hexagonal + Vertical Slices)

Dependencies always point inward (`Shared <- Core <- Infrastructure / UI <- VoltTray`) and are enforced automatically by `ArchitectureBoundaryTests`:

| Project / Directory | Role | Key Components |
|---|---|---|
| `VoltTray.Shared` | Shared Kernel (`0` internal dependencies) | `Result<T>`, `DomainError`, `ElectricalConstants`, `ApplicationDefaults`, `ApplicationExitCodes` |
| `VoltTray.Core` | Domain (Vertical Slices) | `Battery/` (`BatteryBankInference`, `PeukertEstimator`), `Telemetry/` (`UpsTelemetry`, `IUpsDevicePort`), `Safety/` (`ShutdownCoordinator`, `CriticalBatteryPercentRule`, `SelfTestImmunityTracker`, `NotificationKind`), `Updates/` (`IAppUpdateService`, `AppUpdateState`, `UpdateVersionComparer`), `History/` (`ITelemetryHistoryTracker`), `Events/` (`InProcessEventBus`, `AppUpdateStatusChanged`) |
| `VoltTray.Infrastructure` | Hardware, SQLite, Updates & OS Adapters | `Hid/` (`Win32HidUpsPort`, `AsyncRetryPolicy`, `SimulatedUpsDevicePort`), `Protocol/` (`ProtocolNegotiator`, `VoltronicParser`, `MegatecAsciiProtocol`), `Updates/` (`VelopackAppUpdateService`, `VelopackBootstrap`, `InnoMigrationHelper`), `History/` (`SqliteTelemetryHistoryStore`), `Settings/` (`JsonUserSettingsStore`), `Diagnostics/` (`InProcessTelemetryProbe`, `SafeExecutionMiddleware`), `OS/` (`WindowsShutdownPort`, `WindowsNotificationPort`, `WinRtToastDispatcher`, `WindowsStartupRegistrationPort`) |
| `VoltTray.UI` | Avalonia 12 + SkiaSharp + Win32 Interop | `Tokens/` (`ThemePalette`, `LayoutTokens`, `LocalizationConstants`, `Vt*Brush`), `Atoms/` (`UpdateBadgePainter`), `Interop/` (`GdiNative` `[LibraryImport]` + CsWin32), `Tray/` (`TrayRenderer`, `TrayIconRasterizer`, `ContextMenuWindow`), `Popover/` (`PopoverWindow`, `AvaloniaPopoverViewModel`), `Settings/` (`SettingsWindow`, `SettingsViewModel`), `TaskbarPill/` (`TaskbarPillWindow`, `UiaTaskbarElementLocator`, `Win32ShellSpacerBridge`), `Dialogs/` (`ExitDialogWindow`, `CriticalShutdownAlertWindow`) |
| `VoltTray.ShellBridge` | Native C++/WinRT Taskbar Spacer | `VisualTreeWatcher` (Win11 XAML island spacer inside `Shell_TrayWnd` for clock-adjacent pill docking) |
| `VoltTray` | Composition Root & CLI | `Program`, `Hosting/` (`TrayMonitorBootstrapper`, `ApplicationOptionsParser`), `HostLifecycle`, `Subscribers/` (`ShutdownSubscriber`, `TrayStatusSubscriber`, `TooltipSubscriber`, `TaskbarPillSubscriber`, `UpdateCheckScheduler`), `Cli/` (`InspectModeStrategy`) |
| `tests/` | Automated Test Suites | `VoltTray.Tests` (domain, adapters, boundaries, Win32, live desktop E2E, memory SLA) and `VoltTray.UiTests` (Avalonia headless UI tests) |
| `installer/` & `.github/workflows/` | Packaging & Release Automation | `publish.ps1` (ReadyToRun + `vpk pack` + Inno Setup), `VoltTray.iss`, and `release.yml` (automated CI release on `v*` tags) |

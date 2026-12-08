# VoltTray — Multi-UPS Energy Monitoring for Windows

Monitor nativo y ligero para la bandeja del sistema de **Windows 10 y Windows 11 (`win-x64`)** construido sobre **.NET 10 (`net10.0-windows10.0.19041.0`)**, **Avalonia UI 12.2.1 (`Win32RenderingMode.Software`) + SkiaSharp 3.119.4**, comunicación USB HID directa (**Voltronic Protocol 'T' QS-Hex** y **Megatec ASCII** con `ProtocolNegotiator`) y **Arquitectura Hexagonal + Vertical Slices**. Se distribuye como un único proceso `VoltTray.exe` *self-contained* ReadyToRun (sin procesos `dotnet.exe` externos) bajo un SLA de memoria en reposo `< 25 MB` y `0` `[DllImport]` manuales en `src/` (`[LibraryImport]` / CsWin32).

<p align="center">
  <img src="Assets/volttray-preview.png" alt="VoltTray Windows 11 System Tray & Split-Cockpit Preview" width="850">
</p>

---

## Instalación (Usuarios)

1. Descarga **`VoltTray-Setup-*-win-x64.exe`** y **`SHA256SUMS.txt`** desde [GitHub Releases](https://github.com/reaper1067MSX/energy-monitoring/releases/latest).
2. Ejecuta el instalador (instalación *per-user* sin UAC en `%LOCALAPPDATA%\Programs\VoltTray\`).
3. Tu configuración (`settings.json`), logs diagnósticos y base de datos SQLite del historial se conservan intactos en **`%LOCALAPPDATA%\VoltTray\`** durante actualizaciones y desinstalación.

> [!NOTE]
> Al actualizar o desinstalar, el instalador envía `WM_CLOSE` a `VoltTray_TrayHostWindow` después de que confirmes el asistente para detener el sondeo, quitar el ícono de bandeja (`NIM_DELETE`), vaciar el WAL de SQLite y liberar el mutex de instancia única limpiamente.

---

## Desarrollo, Pruebas y Empaquetado

### Requisitos
- **SO:** Windows 10 (`19041+`) o Windows 11 (`win-x64`).
- **SDK:** [.NET 10 SDK](https://dotnet.microsoft.com/download).
- **Empaquetado (opcional):** [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`ISCC.exe`) para generar el instalador `.exe`.

### Comandos principales

```powershell
# Compilar toda la solución (Release, 0 warnings)
dotnet build VoltTray.sln --no-incremental -c Release

# Pruebas de interfaz Avalonia (Headless)
dotnet test tests\VoltTray.UiTests\VoltTray.UiTests.csproj -c Release --no-build

# Pruebas unitarias, dominio, infraestructura y fronteras de arquitectura
dotnet test tests\VoltTray.Tests\VoltTray.Tests.csproj -c Release --no-build --filter "FullyQualifiedName!~Win32UiIntegrationTests&FullyQualifiedName!~MemorySLA"

# Pruebas aisladas de integración Win32 y SLA de memoria (< 25 MB)
dotnet test tests\VoltTray.Tests\VoltTray.Tests.csproj -c Release --no-build --filter "FullyQualifiedName~Win32UiIntegrationTests"
dotnet test tests\VoltTray.Tests\VoltTray.Tests.csproj -c Release --no-build --filter "FullyQualifiedName~MemorySLA"

# Ejecutar en modo simulado (sin UPS físico)
dotnet run --project src/VoltTray -- --simulate

# Ejecutar contra UPS real simulando únicamente el apagado del SO
dotnet run --project src/VoltTray -- --dry-run

# Inspección de solo lectura sobre HID y protocolo
dotnet run --project src/VoltTray -- --inspect

# Publicar binario self-contained win-x64, compilador Inno Setup 6 y SHA256SUMS.txt
.\installer\publish.ps1 -Version "1.0.0" -OutputRoot "scratch\release"
```

---

## Arquitectura (Hexagonal + Vertical Slices)

Las dependencias apuntan siempre hacia el núcleo (`Shared <- Core <- Infrastructure / UI <- VoltTray`) y se validan automáticamente en `ArchitectureBoundaryTests`:

| Proyecto / Carpeta | Rol | Componentes clave |
|---|---|---|
| `VoltTray.Shared` | Shared Kernel (`0` dependencias internas) | `Result<T>`, `DomainError`, `ElectricalConstants`, `ApplicationDefaults`, `ApplicationExitCodes` |
| `VoltTray.Core` | Dominio (Vertical Slices) | `Battery/` (`BatteryBankInference`, `PeukertEstimator`), `Telemetry/` (`UpsTelemetry`, `IUpsDevicePort`), `Safety/` (`ShutdownCoordinator`, `CriticalBatteryPercentRule`, `SelfTestImmunityTracker`, `NotificationKind`), `History/` (`ITelemetryHistoryTracker`), `Events/` (`InProcessEventBus`) |
| `VoltTray.Infrastructure` | Adaptadores de Hardware, SQLite y SO | `Hid/` (`Win32HidUpsPort`, `AsyncRetryPolicy`, `SimulatedUpsDevicePort`), `Protocol/` (`ProtocolNegotiator`, `VoltronicParser`, `MegatecAsciiProtocol`), `History/` (`SqliteTelemetryHistoryStore`), `Settings/` (`JsonUserSettingsStore`), `Diagnostics/` (`InProcessTelemetryProbe`, `SafeExecutionMiddleware`), `OS/` (`WindowsShutdownPort`, `WindowsNotificationPort`, `WinRtToastDispatcher`, `WindowsStartupRegistrationPort`) |
| `VoltTray.UI` | Interfaz Avalonia 12 + SkiaSharp + Interop Win32 | `Tokens/` (`ThemePalette`, `LayoutTokens`, `LocalizationConstants`, `Vt*Brush`), `Interop/` (`GdiNative` `[LibraryImport]` + CsWin32), `Tray/` (`TrayRenderer`, `TrayIconRasterizer`, `TrayVisualStateResolver`, `ContextMenuWindow`), `Popover/` (`PopoverWindow`, `AvaloniaPopoverViewModel`), `Settings/` (`SettingsWindow`, `SettingsViewModel`), `TaskbarPill/` (`TaskbarPillWindow`, `FluentBatteryCanvasRenderer`), `Dialogs/` (`ExitDialogWindow`, `CriticalShutdownAlertWindow`) |
| `VoltTray` | Composition Root y CLI | `Program`, `Hosting/` (`TrayMonitorBootstrapper`, `ApplicationOptionsParser`), `HostLifecycle`, `Subscribers/` (`ShutdownSubscriber`, `TrayStatusSubscriber`, `TooltipSubscriber`, `TaskbarPillSubscriber`), `Cli/` (`InspectModeStrategy`) |
| `tests/` | Suites automatizadas | `VoltTray.Tests` (dominio, adaptadores, fronteras, Win32, SLA memoria) y `VoltTray.UiTests` (tests headless de vistas Avalonia) |
| `installer/` | Empaquetado y distribución | `VoltTray.iss` (Inno Setup 6 *per-user* con `AppUserModelID` y cierre `WM_CLOSE`) y `publish.ps1` |

---

## Capacidades Implementadas

### Protocolo, Seguridad y Persistencia
| Capacidad | Detalle |
|---|---|
| **Negociación multi-UPS** | `ProtocolNegotiator` detecta **Voltronic Protocol 'T' (QS-Hex)** (reportes Overlapped de 9 bytes con desescape `0x28`) y **Megatec ASCII** (`Q1\r`), con soporte de presets (`Forza NT-2401PRO`, `Forza FX-2200 LCD`). |
| **Control de hardware** | Comandos `Q\r` (alarma sonora, con silenciado nocturno automático configurable `23:00–07:00`) y `T\r` (autodiagnóstico de 10 s con inmunidad de 15 s). |
| **Autonomía Peukert** | Inferencia de bancos `12V–48V` y estimación no lineal ($k = 1.25$, $\eta = 0.85$). |
| **Protección crítica y Dry-Run** | Umbral crítico configurable (`5%–40%`), aviso previo configurable (`0–300 s`) con alerta topmost (`CriticalShutdownAlertWindow`, posponer `5 min` o apagar ahora) y adaptación explícita cuando `AutoShutdownEnabled = false` o `--dry-run`. |
| **Historial SQLite (`WAL`)** | Registro en `%LOCALAPPDATA%\VoltTray\` de consumo diario (`kWh`), picos de sesión, eventos AVR y cortes reales (`5 Days`, `Month` 30 días, `Outage Days`). |

### Interfaz Fluent 2 y Notificaciones Windows 11
| Superficie | Especificación |
|---|---|
| **Ícono de bandeja y Taskbar Pill** | Glifo unificado `28×16` de 8 estados (`TrayVisualStateResolver`), DPI-aware (`16/20/24/32 px`), modo *Solo ícono* o *Ícono + % (Taskbar Pill)* anclado a `Shell_TrayWnd`, y tooltip no redundante. |
| **Popover (`400×708 px`)** | Diseño Split-Cockpit con `ThemeToggleBtn`, `ShutdownEtaRow` en batería, tarjeta `No communication` con `Retry USB scan` / `Open Settings`, gráficos nativos de 5 días y calendario mensual. |
| **Ventanas secundarias** | `SettingsWindow` responsive y redimensionable (`600×720`, `MinWidth 520`, scroll + footer fijo), `ContextMenuWindow` (`232 px`, filas `32 px`, atajos), `ExitDialogWindow` (`380 px` con resumen del estado del UPS) y `CriticalShutdownAlertWindow` (`420 px`). |
| **Toasts Win11 interactivos** | Notificaciones `WinRT` con acciones (`Open VoltTray`, `Mute alarm`, `Outage Days`, `Retry USB scan`, `Open Settings`) conectadas al `HostLifecycle` vía `NotificationActivated` y fallback automático a globo de bandeja. |
| **Localización y temas** | Inglés y español automáticos según idioma de Windows (`GetUserPreferredUILanguages`), y temas **Dark**, **Light** o **Auto** con reactividad en vivo a `WM_SETTINGCHANGE` / `WM_THEMECHANGED`. |

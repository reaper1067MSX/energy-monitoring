# VoltTray — Multi-UPS Energy Monitoring for Windows

**VoltTray** es un monitor nativo y ligero para sistemas de alimentación ininterrumpida (**UPS**) en **Windows 10 y Windows 11 (`win-x64`)**, diseñado para reemplazar las suites heredadas pesadas basadas en Java/Tomcat con comunicación USB HID directa (**Voltronic Protocol 'T' QS-Hex** y **Megatec ASCII**), interfaz **Fluent 2** (tema claro/oscuro automático, bilingüe EN/ES) e historial eléctrico persistido localmente en **SQLite**.

Se distribuye como un instalador *per-user* sin UAC (`~46 MB`) que ejecuta **un único proceso `VoltTray.exe` *self-contained*** (sin procesos `dotnet.exe` externos, con un consumo objetivo `< 25 MB` de RAM en reposo y `0` `[DllImport]` manuales).

<p align="center">
  <img src="Assets/volttray-preview.png" alt="VoltTray Windows 11 System Tray & Split-Cockpit Preview" width="850">
</p>

<p align="center">
  <em>Vista previa de VoltTray en Windows 11: píldora en barra de tareas / ícono de bandeja, Popover Split-Cockpit e historial de energía.</em>
</p>

---

## Qué puedes hacer con VoltTray

### 1. Monitoreo en bandeja y barra de tareas
- **Ícono vectorial `28×16` de 8 estados (`TrayVisualStateResolver`)**: distingue en tiempo real *Online*, *Charging*, *AVR Active*, *On Battery*, *Critical Low*, *UPS Fault*, *No Communication* y *Paused*, con soporte nítido para DPI de `100%`, `125%`, `150%` y `200%`.
- **Dos modos de visualización**:
  - **Icon + % (Taskbar Pill)**: píldora anclada en `Shell_TrayWnd` con batería + porcentaje y ocultamiento automático ante aplicaciones en pantalla completa.
  - **Icon only (System Tray)**: ícono compacto en el área de notificación.
- **Tooltip no redundante**: en modo *Icon + %* muestra tensión DC y autonomía estimada sin repetir el porcentaje; en modo *Solo ícono* muestra `%` y autonomía.

### 2. Panel Split-Cockpit (`400×708 px`)
Al hacer clic en el ícono o la píldora se abre el Popover con cuatro bloques en vivo:
- **Encabezado (`B1-Header`)**: modelo del UPS y banco de baterías en fuente monoespacio, chip de estado, badge `Simulation` si corre en `--dry-run` y botón de cambio rápido de tema (`ThemeToggleBtn`).
- **Tarjetas Split (`Grid & Inverter` | `Battery`)**:
  - Tensión AC de entrada, frecuencia (`Hz`), tensión de salida, modo de regulación (`Line-Int` / `AVR Boost` / `Inverter`), rango AC del día, conteo de eventos (`AVR` / `Cortes`), temperatura y referencia de umbral.
  - Tensión total DC del banco, autonomía estimada mediante **ley de Peukert** ($k = 1.25$, $\eta = 0.85$), capacidad `%`, etapa de carga (*Float* / *Charging* / *Discharging*), tensión por celda (`Bat 1` / `Bat 2`) y **ETA hasta apagado automático** (`Shutdown ({pct}%): ~{min} min`) mientras opera en batería.
- **Carga Activa (`Active Load`)**: porcentaje y vatios consumidos sobre la capacidad nominal, potencia libre (`FREE`), pico de sesión (`SESSION MAX`) y energía acumulada hoy (`TODAY`).
- **Historial de Energía y Red (`Energy & Grid History`)**:
  - **5 Días**: gráfico de barras nativo con kWh por día y marcadores para días con el PC apagado.
  - **Mes**: calendario de 30 días con intensidad por consumo e indicador de días con cortes.
  - **Días con cortes (`Outage Days`)**: detalle de fecha, duración en batería, voltaje mínimo y eventos AVR previos.
- **Acciones directas y recuperación**:
  - **Prueba de batería (`10 s`)** y **silenciar/activar alarma sonora (`Q\r`)**.
  - **Modo `Paused`**: banner con cuenta regresiva y botón `Resume` para retomar el puerto USB al instante.
  - **Modo `No communication`**: reemplaza las tarjetas por una vista de desconexión USB con botones **`Retry USB scan`** y **`Open Settings`**, conservando visible el historial guardado.

### 3. Protección automática y alerta crítica (`420 px`)
- **Apagado seguro por umbral crítico (`5%–40%`)**: confirmación tras lecturas consecutivas con inmunidad automática de `15 s` durante autodiagnósticos.
- **Alerta crítica previa (`CriticalShutdownAlertWindow`, `0–300 s`)**: ventana topmost con cuenta regresiva (`00:SS`), barra de progreso, métricas (`INPUT AC`, `BATTERY`, `ACTIVE LOAD`), botón **`Postpone 5 min`** y **`Shut down now`**.
- **Modo seguro en simulación (`--dry-run` / apagado deshabilitado)**: adapta el título, subtítulo y botón a *descartar alerta*, evitando prometer un apagado automático que no se ejecutará.

### 4. Configuración, menú contextual y notificaciones Windows 11
- **Ventana de Configuración (`SettingsWindow`, `600×720` redimensionable)**:
  - Selector de modelo UPS (`Forza NT-2401PRO`, `Forza FX-2200 LCD`), intervalo de sondeo (`0.5–30.0 s`) y botón **`Test connection`**.
  - Activación de apagado seguro automático, umbral crítico (`%`) y segundos de aviso previo.
  - Tema (**Auto**, **Dark**, **Light**), modo de ícono, enlace a configuración de barra de tareas de Windows, **Inicio con Windows** y **silenciado nocturno automático (`23:00–07:00`)**.
- **Menú contextual (`232 px`) y diálogo de salida (`380 px`)**: accesos rápidos (`Click`, `T`, `M`, `Ctrl+,`), resumen de modelo/estado y confirmación de cierre con el estado actual del UPS.
- **Toasts interactivos de Windows 11**: notificaciones nativas WinRT con botones de acción directa (`Open VoltTray`, `Mute alarm`, `Outage Days`, `Retry USB scan`, `Open Settings`) y respaldo automático con globos de bandeja.
- **Bilingüe y reactivo**: detecta idioma (`EN`/`ES`) y cambios de tema o energía del sistema en vivo (`WM_SETTINGCHANGE`, `WM_THEMECHANGED`, `PBT_APMPOWERSTATUSCHANGE`).

---

## Instalación y Qué Contiene el Paquete

### Paso a paso para usuarios
1. Descarga **`VoltTray-Setup-1.0.0-win-x64.exe`** (o la versión más reciente) y **`SHA256SUMS.txt`** desde [GitHub Releases](https://github.com/reaper1067MSX/energy-monitoring/releases/latest).
2. *(Opcional)* Verifica la integridad del instalador antes de ejecutarlo:
   ```powershell
   Get-FileHash .\VoltTray-Setup-1.0.0-win-x64.exe -Algorithm SHA256
   ```
3. Ejecuta el instalador. No requiere permisos de administrador (**instalación *per-user***).
4. Opcionalmente marca durante el asistente si deseas acceso directo en el Escritorio o iniciar VoltTray automáticamente con Windows.

### Qué instala y cómo gestiona procesos y datos
| Aspecto | Comportamiento |
|---|---|
| **Ruta de binarios** | `%LOCALAPPDATA%\Programs\VoltTray\` |
| **Contenido del paquete** | Aplicación *self-contained* ReadyToRun (`win-x64`) con `VoltTray.exe`, runtime .NET embebido (`coreclr.dll`), **Avalonia UI 12.2.1**, **SkiaSharp 3.119.4**, `e_sqlite3.dll` y librerías nativas (sin archivos `*.pdb`). |
| **Procesos en ejecución** | **1 único proceso (`VoltTray.exe`)**: no requiere tener .NET instalado en el equipo ni lanza procesos `dotnet.exe` adicionales. |
| **Acceso directo y notificaciones** | Crea acceso directo en el Menú Inicio con `AppUserModelID: VoltTray.Desktop.Monitor` para habilitar toasts interactivos de Windows 11 sin empaquetado MSIX. |
| **Datos del usuario (preservados)** | `%LOCALAPPDATA%\VoltTray\` guarda `settings.json`, la base SQLite en modo `WAL` y los logs diagnósticos `.jsonl`. **No se borran** al actualizar ni al desinstalar. |
| **Actualización / desinstalación segura** | Tras confirmar el asistente, el instalador envía `WM_CLOSE` a `VoltTray_TrayHostWindow` para detener el sondeo, retirar el ícono de bandeja (`NIM_DELETE`), vaciar el WAL de SQLite y liberar el mutex de instancia única antes de tocar archivos. |

---

## UPS Compatibles y Opciones CLI

### Modelos y protocolos soportados
- **Forza NT-2401PRO** y equipos compatibles con **Voltronic Protocol 'T' (QS-Hex)** (reportes HID Overlapped de 9 bytes con desescape `0x28`).
- **Forza FX-2200 LCD** y equipos compatibles con **Megatec ASCII** (`Q1\r`).

### Opciones de línea de comandos (`VoltTray.exe`)

| Flag | Descripción |
|---|---|
| `--simulate`, `--sim`, `--mock` | Ejecuta con telemetría simulada (`SimulatedUpsDevicePort`), sin requerir UPS físico conectado. |
| `--dry-run` | Monitorea el UPS real pero simula el apagado de Windows (no apaga el equipo). |
| `--interval <ms>` | Sobrescribe el intervalo de sondeo (`500`–`30000` ms). |
| `--model <nt2401\|fx2200>` | Selecciona el preset de UPS para la sesión. |
| `--icon-mode <large\|short>` | Fuerza modo *Icon + %* (`large`) o *Solo ícono* (`short`). |
| `--taskbar-pill` | Habilita explícitamente la píldora en la barra de tareas. |
| `--inspect` | Modo diagnóstico de solo lectura sobre dispositivos HID y protocolo (sin comandos mutadores por defecto). |
| `--all-hid` *(con `--inspect`)* | Lista todos los dispositivos HID detectados. |
| `--cmd <qs\|q1\|f\|i>` *(con `--inspect`)* | Ejecuta una consulta de solo lectura específica. |
| `--export <ruta>` *(con `--inspect`)* | Exporta la captura diagnóstica en formato JSON. |

---

## Desarrollo, Pruebas y Empaquetado

### Requisitos
- **SO:** Windows 10 (`19041+`) o Windows 11 (`win-x64`).
- **SDK:** [.NET 10 SDK](https://dotnet.microsoft.com/download).
- **Instalador (opcional):** [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`ISCC.exe`).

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

# Ejecutar en modo simulado desde código fuente
dotnet run --project src/VoltTray -- --simulate

# Inspección de solo lectura sobre HID
dotnet run --project src/VoltTray -- --inspect

# Publicar binario win-x64, compilar instalador Inno Setup 6 y generar SHA256SUMS.txt
.\installer\publish.ps1 -Version "1.0.0" -OutputRoot "scratch\release"
```

---

## Arquitectura (Hexagonal + Vertical Slices)

Las dependencias apuntan siempre hacia el núcleo (`Shared <- Core <- Infrastructure / UI <- VoltTray`) y están validadas automáticamente por `ArchitectureBoundaryTests`:

| Proyecto / Carpeta | Rol | Componentes clave |
|---|---|---|
| `VoltTray.Shared` | Shared Kernel (`0` dependencias internas) | `Result<T>`, `DomainError`, `ElectricalConstants`, `ApplicationDefaults`, `ApplicationExitCodes` |
| `VoltTray.Core` | Dominio (Vertical Slices) | `Battery/` (`BatteryBankInference`, `PeukertEstimator`), `Telemetry/` (`UpsTelemetry`, `IUpsDevicePort`), `Safety/` (`ShutdownCoordinator`, `CriticalBatteryPercentRule`, `SelfTestImmunityTracker`, `NotificationKind`), `History/` (`ITelemetryHistoryTracker`), `Events/` (`InProcessEventBus`) |
| `VoltTray.Infrastructure` | Adaptadores de Hardware, SQLite y SO | `Hid/` (`Win32HidUpsPort`, `AsyncRetryPolicy`, `SimulatedUpsDevicePort`), `Protocol/` (`ProtocolNegotiator`, `VoltronicParser`, `MegatecAsciiProtocol`), `History/` (`SqliteTelemetryHistoryStore`), `Settings/` (`JsonUserSettingsStore`), `Diagnostics/` (`InProcessTelemetryProbe`, `SafeExecutionMiddleware`), `OS/` (`WindowsShutdownPort`, `WindowsNotificationPort`, `WinRtToastDispatcher`, `WindowsStartupRegistrationPort`) |
| `VoltTray.UI` | Interfaz Avalonia 12 + SkiaSharp + Interop Win32 | `Tokens/` (`ThemePalette`, `LayoutTokens`, `LocalizationConstants`, `Vt*Brush`), `Interop/` (`GdiNative` `[LibraryImport]` + CsWin32), `Tray/` (`TrayRenderer`, `TrayIconRasterizer`, `TrayVisualStateResolver`, `ContextMenuWindow`), `Popover/` (`PopoverWindow`, `AvaloniaPopoverViewModel`), `Settings/` (`SettingsWindow`, `SettingsViewModel`), `TaskbarPill/` (`TaskbarPillWindow`, `FluentBatteryCanvasRenderer`), `Dialogs/` (`ExitDialogWindow`, `CriticalShutdownAlertWindow`) |
| `VoltTray` | Composition Root y CLI | `Program`, `Hosting/` (`TrayMonitorBootstrapper`, `ApplicationOptionsParser`), `HostLifecycle`, `Subscribers/` (`ShutdownSubscriber`, `TrayStatusSubscriber`, `TooltipSubscriber`, `TaskbarPillSubscriber`), `Cli/` (`InspectModeStrategy`) |
| `tests/` | Suites automatizadas | `VoltTray.Tests` (dominio, adaptadores, fronteras, Win32, SLA memoria) y `VoltTray.UiTests` (tests headless de vistas Avalonia) |
| `installer/` | Empaquetado y distribución | `VoltTray.iss` (Inno Setup 6 *per-user* con `AppUserModelID` y cierre `WM_CLOSE`) y `publish.ps1` |

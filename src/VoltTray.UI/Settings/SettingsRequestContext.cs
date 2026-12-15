using System.Globalization;
using VoltTray.Core.Telemetry;
using VoltTray.Core.Updates;
using VoltTray.Shared;
using VoltTray.UI.Models;

namespace VoltTray.UI.Settings;

public sealed record SettingsRequestContext(
    UserSettings CurrentSettings,
    UpsModelPreset ActiveRuntimeModel,
    UITheme ActiveTheme,
    Func<UserSettings, Result<UserSettings>> ApplyAndPersistSettings,
    Func<CancellationToken, Task<Result<string>>>? TestConnectionAsync = null,
    CultureInfo? Culture = null,
    IAppUpdateService? UpdateService = null);

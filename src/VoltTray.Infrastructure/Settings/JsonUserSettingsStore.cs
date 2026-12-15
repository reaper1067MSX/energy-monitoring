using System.Text.Json;
using VoltTray.Core.Diagnostics;
using VoltTray.Core.Safety;
using VoltTray.Core.Telemetry;
using VoltTray.Core.Updates;
using VoltTray.Shared;

namespace VoltTray.Infrastructure.Settings;

internal sealed class JsonUserSettingsStore : IUserSettingsStore
{
    private readonly string _settingsFilePath;
    private readonly ITelemetryDiagnosticSink? _diagnosticSink;
    private readonly object _fileLock = new();

    public JsonUserSettingsStore(
        string? settingsFilePath = null,
        ITelemetryDiagnosticSink? diagnosticSink = null)
    {
        _settingsFilePath = string.IsNullOrWhiteSpace(settingsFilePath)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                SettingsConstants.AppFolderName,
                SettingsConstants.SettingsFileName)
            : settingsFilePath;
        _diagnosticSink = diagnosticSink;
    }

    public UserSettings Load()
    {
        lock (_fileLock)
        {
            UserSettingsDocument? document = LoadDocumentUnlocked();
            if (document is null)
            {
                return new UserSettings().WithClampedRanges(
                    SettingsConstants.MinPollingIntervalMs,
                    SettingsConstants.MaxPollingIntervalMs,
                    SettingsConstants.MinPreShutdownWarningSeconds);
            }

            UpsModelPreset selectedModel = UpsModelCatalog.TryParseCliKey(document.SelectedModel, out UpsModelPreset preset)
                ? preset
                : UpsModelPreset.ForzaNt2401Pro;

            return new UserSettings(
                SelectedModel: selectedModel,
                IconMode: ParseIconMode(document.IconMode),
                ThemePreference: ParseThemePreference(document.ThemePreference),
                PollingIntervalMs: document.PollingIntervalMs ?? ApplicationDefaults.DefaultPollingIntervalMs,
                AutoShutdownEnabled: document.AutoShutdownEnabled ?? true,
                CriticalBatteryPercent: document.CriticalBatteryPercent ?? SafetyConstants.DefaultCriticalBatteryPercent,
                PreShutdownWarningSeconds: document.PreShutdownWarningSeconds ?? SafetyConstants.DefaultPreShutdownWarningSeconds,
                StartWithWindows: document.StartWithWindows ?? false,
                AutoMuteOvernight: document.AutoMuteOvernight ?? false,
                AnchorPillNextToClock: document.AnchorPillNextToClock ?? true,
                AutoCheckUpdates: document.AutoCheckUpdates ?? true,
                UpdateChannel: ParseUpdateChannel(document.UpdateChannel))
                .WithClampedRanges(
                    SettingsConstants.MinPollingIntervalMs,
                    SettingsConstants.MaxPollingIntervalMs,
                    SettingsConstants.MinPreShutdownWarningSeconds);
        }
    }

    public void Save(UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        UserSettings normalized = settings.WithClampedRanges(
            SettingsConstants.MinPollingIntervalMs,
            SettingsConstants.MaxPollingIntervalMs,
            SettingsConstants.MinPreShutdownWarningSeconds);

        lock (_fileLock)
        {
            UserSettingsDocument document = new()
            {
                SelectedModel = UpsModelCatalog.GetProfile(normalized.SelectedModel).CliKey,
                IconMode = FormatIconMode(normalized.IconMode),
                ThemePreference = FormatThemePreference(normalized.ThemePreference),
                PollingIntervalMs = normalized.PollingIntervalMs,
                AutoShutdownEnabled = normalized.AutoShutdownEnabled,
                CriticalBatteryPercent = normalized.CriticalBatteryPercent,
                PreShutdownWarningSeconds = normalized.PreShutdownWarningSeconds,
                StartWithWindows = normalized.StartWithWindows,
                AutoMuteOvernight = normalized.AutoMuteOvernight,
                AnchorPillNextToClock = normalized.AnchorPillNextToClock,
                AutoCheckUpdates = normalized.AutoCheckUpdates,
                UpdateChannel = FormatUpdateChannel(normalized.UpdateChannel)
            };
            SaveDocumentUnlocked(document);
        }
    }

    public UpsModelPreset? LoadSelectedModel()
    {
        lock (_fileLock)
        {
            UserSettingsDocument? document = LoadDocumentUnlocked();
            if (document is null)
            {
                return null;
            }

            return UpsModelCatalog.TryParseCliKey(document.SelectedModel, out UpsModelPreset preset)
                ? preset
                : null;
        }
    }

    public void SaveSelectedModel(UpsModelPreset preset)
    {
        UpsModelProfile profile = UpsModelCatalog.GetProfile(preset);
        lock (_fileLock)
        {
            UserSettingsDocument document = LoadDocumentUnlocked() ?? new UserSettingsDocument();
            document.SelectedModel = profile.CliKey;
            SaveDocumentUnlocked(document);
        }
    }

    public TrayIconMode? LoadIconMode()
    {
        lock (_fileLock)
        {
            UserSettingsDocument? document = LoadDocumentUnlocked();
            return document is null ? null : ParseIconMode(document.IconMode);
        }
    }

    public void SaveIconMode(TrayIconMode mode)
    {
        lock (_fileLock)
        {
            UserSettingsDocument document = LoadDocumentUnlocked() ?? new UserSettingsDocument();
            document.IconMode = FormatIconMode(mode);
            SaveDocumentUnlocked(document);
        }
    }

    public ThemePreference LoadThemePreference()
    {
        lock (_fileLock)
        {
            UserSettingsDocument? document = LoadDocumentUnlocked();
            return document is null ? ThemePreference.Auto : ParseThemePreference(document.ThemePreference);
        }
    }

    public void SaveThemePreference(ThemePreference preference)
    {
        lock (_fileLock)
        {
            UserSettingsDocument document = LoadDocumentUnlocked() ?? new UserSettingsDocument();
            document.ThemePreference = FormatThemePreference(preference);
            SaveDocumentUnlocked(document);
        }
    }

    private static TrayIconMode? ParseIconMode(string? rawIconMode)
    {
        if (string.Equals(rawIconMode, SettingsConstants.LargeIconModeKey, StringComparison.OrdinalIgnoreCase))
        {
            return TrayIconMode.Large;
        }

        if (string.Equals(rawIconMode, SettingsConstants.ShortIconModeKey, StringComparison.OrdinalIgnoreCase))
        {
            return TrayIconMode.Short;
        }

        return null;
    }

    private static string? FormatIconMode(TrayIconMode? mode)
    {
        return mode switch
        {
            TrayIconMode.Short => SettingsConstants.ShortIconModeKey,
            TrayIconMode.Large => SettingsConstants.LargeIconModeKey,
            _ => null
        };
    }

    private static ThemePreference ParseThemePreference(string? rawThemePreference)
    {
        if (string.Equals(rawThemePreference, SettingsConstants.DarkThemeKey, StringComparison.OrdinalIgnoreCase))
        {
            return ThemePreference.Dark;
        }

        if (string.Equals(rawThemePreference, SettingsConstants.LightThemeKey, StringComparison.OrdinalIgnoreCase))
        {
            return ThemePreference.Light;
        }

        return ThemePreference.Auto;
    }

    private static string FormatThemePreference(ThemePreference preference)
    {
        return preference switch
        {
            ThemePreference.Dark => SettingsConstants.DarkThemeKey,
            ThemePreference.Light => SettingsConstants.LightThemeKey,
            _ => SettingsConstants.AutoThemeKey
        };
    }

    private static UpdateChannel ParseUpdateChannel(string? rawChannel)
    {
        return string.Equals(rawChannel, SettingsConstants.BetaUpdateChannelKey, StringComparison.OrdinalIgnoreCase)
            ? UpdateChannel.Beta
            : UpdateChannel.Stable;
    }

    private static string FormatUpdateChannel(UpdateChannel channel)
    {
        return channel == UpdateChannel.Beta
            ? SettingsConstants.BetaUpdateChannelKey
            : SettingsConstants.StableUpdateChannelKey;
    }

    private UserSettingsDocument? LoadDocumentUnlocked()
    {
        if (!File.Exists(_settingsFilePath))
        {
            return null;
        }

        try
        {
            string json = File.ReadAllText(_settingsFilePath);
            return JsonSerializer.Deserialize(json, UserSettingsJsonContext.Default.UserSettingsDocument);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _diagnosticSink?.Record(
                ReadOnlySpan<byte>.Empty,
                null,
                null,
                $"JsonUserSettingsStore.LoadDocument failed: {ex.GetType().Name}: {ex.Message}");
            return null;
        }
    }

    private void SaveDocumentUnlocked(UserSettingsDocument document)
    {
        string? directory = Path.GetDirectoryName(_settingsFilePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonSerializer.Serialize(document, UserSettingsJsonContext.Default.UserSettingsDocument);
        string tempPath = _settingsFilePath + SettingsConstants.SettingsTempSuffix;
        try
        {
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, _settingsFilePath, overwrite: true);
        }
        catch
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }

            throw;
        }
    }
}

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VoltTray.Core.Telemetry;
using VoltTray.Shared;

namespace VoltTray.UI.Settings;

internal sealed partial class SettingsViewModel : ObservableObject
{
    private readonly SettingsRequestContext _context;
    private readonly IShellLinkLauncher _shellLinkLauncher;
    private UserSettings _persistedSettings;

    public SettingsViewModel(
        SettingsRequestContext context,
        IShellLinkLauncher? shellLinkLauncher = null)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _shellLinkLauncher = shellLinkLauncher ?? new Win32ShellLinkLauncher();
        _persistedSettings = context.CurrentSettings.WithClampedRanges(
            SettingsUiConstants.MinPollingIntervalMs,
            SettingsUiConstants.MaxPollingIntervalMs,
            SettingsUiConstants.MinPreShutdownWarningSeconds);

        Copy = SettingsLocalizationProvider.GetCopy(context.Culture);
        ModelOptions =
        [
            UpsModelCatalog.GetProfile(UpsModelPreset.ForzaNt2401Pro).DisplayName,
            UpsModelCatalog.GetProfile(UpsModelPreset.ForzaFx2200Lcd).DisplayName
        ];
        ThemeOptions = [Copy.ThemeAuto, Copy.ThemeDark, Copy.ThemeLight];
        IconModeOptions = [Copy.IconModeLarge, Copy.IconModeShort];
        ApplyFrom(_persistedSettings);
    }

    public SettingsCopyRecord Copy { get; }
    public IReadOnlyList<string> ModelOptions { get; }
    public IReadOnlyList<string> ThemeOptions { get; }
    public IReadOnlyList<string> IconModeOptions { get; }

    public event Action? CloseRequested;

    [ObservableProperty]
    private UpsModelPreset _selectedModel;

    [ObservableProperty]
    private double _pollingIntervalSeconds;

    [ObservableProperty]
    private bool _autoShutdownEnabled;

    [ObservableProperty]
    private int _criticalBatteryPercent;

    [ObservableProperty]
    private int _preShutdownWarningSeconds;

    [ObservableProperty]
    private ThemePreference _themePreference;

    [ObservableProperty]
    private TrayIconMode _iconMode;

    [ObservableProperty]
    private bool _startWithWindows;

    [ObservableProperty]
    private bool _autoMuteOvernight;

    [ObservableProperty]
    private bool _isRestartRequiredNoticeVisible;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasConnectionTestMessage))]
    private string? _connectionTestMessage;

    [ObservableProperty]
    private bool _isTestingConnection;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool HasConnectionTestMessage => !string.IsNullOrWhiteSpace(ConnectionTestMessage);

    public int SelectedModelIndex
    {
        get => SelectedModel == UpsModelPreset.ForzaFx2200Lcd ? 1 : 0;
        set => SelectedModel = value == 1 ? UpsModelPreset.ForzaFx2200Lcd : UpsModelPreset.ForzaNt2401Pro;
    }

    public int SelectedThemeIndex
    {
        get => ThemePreference switch
        {
            ThemePreference.Dark => 1,
            ThemePreference.Light => 2,
            _ => 0
        };
        set => ThemePreference = value switch
        {
            1 => ThemePreference.Dark,
            2 => ThemePreference.Light,
            _ => ThemePreference.Auto
        };
    }

    public int SelectedIconModeIndex
    {
        get => IconMode == TrayIconMode.Short ? 1 : 0;
        set => IconMode = value == 1 ? TrayIconMode.Short : TrayIconMode.Large;
    }

    public decimal? PollingIntervalDecimal
    {
        get => (decimal)PollingIntervalSeconds;
        set => PollingIntervalSeconds = (double)(value ?? (decimal)SettingsUiConstants.MinPollingSeconds);
    }

    public decimal? CriticalBatteryDecimal
    {
        get => CriticalBatteryPercent;
        set => CriticalBatteryPercent = (int)(value ?? SettingsUiConstants.DefaultCriticalBatteryPercent);
    }

    public decimal? WarningSecondsDecimal
    {
        get => PreShutdownWarningSeconds;
        set => PreShutdownWarningSeconds = (int)(value ?? SettingsUiConstants.DefaultPreShutdownWarningSeconds);
    }

    partial void OnSelectedModelChanged(UpsModelPreset value)
    {
        IsRestartRequiredNoticeVisible = value != _context.ActiveRuntimeModel;
        OnPropertyChanged(nameof(SelectedModelIndex));
    }

    partial void OnThemePreferenceChanged(ThemePreference value) => OnPropertyChanged(nameof(SelectedThemeIndex));
    partial void OnIconModeChanged(TrayIconMode value) => OnPropertyChanged(nameof(SelectedIconModeIndex));
    partial void OnPollingIntervalSecondsChanged(double value) => OnPropertyChanged(nameof(PollingIntervalDecimal));
    partial void OnCriticalBatteryPercentChanged(int value) => OnPropertyChanged(nameof(CriticalBatteryDecimal));
    partial void OnPreShutdownWarningSecondsChanged(int value) => OnPropertyChanged(nameof(WarningSecondsDecimal));

    [RelayCommand]
    private void Save()
    {
        int pollingIntervalMs = Math.Clamp(
            (int)Math.Round(PollingIntervalSeconds * SettingsUiConstants.MillisecondsPerSecond),
            SettingsUiConstants.MinPollingIntervalMs,
            SettingsUiConstants.MaxPollingIntervalMs);

        var candidate = new UserSettings(
            SelectedModel: SelectedModel,
            IconMode: IconMode,
            ThemePreference: ThemePreference,
            PollingIntervalMs: pollingIntervalMs,
            AutoShutdownEnabled: AutoShutdownEnabled,
            CriticalBatteryPercent: CriticalBatteryPercent,
            PreShutdownWarningSeconds: PreShutdownWarningSeconds,
            StartWithWindows: StartWithWindows,
            AutoMuteOvernight: AutoMuteOvernight)
            .WithClampedRanges(
                SettingsUiConstants.MinPollingIntervalMs,
                SettingsUiConstants.MaxPollingIntervalMs,
                SettingsUiConstants.MinPreShutdownWarningSeconds);

        Result<UserSettings> result = _context.ApplyAndPersistSettings(candidate);
        if (result.IsFailure || result.Value is null)
        {
            StartWithWindows = _persistedSettings.StartWithWindows;
            ErrorMessage = result.Error?.Message ?? Copy.SaveErrorFallback;
            return;
        }

        _persistedSettings = result.Value;
        ErrorMessage = null;
        ApplyFrom(_persistedSettings);
        CloseRequested?.Invoke();
    }

    [RelayCommand]
    private void Cancel()
    {
        ErrorMessage = null;
        CloseRequested?.Invoke();
    }

    [RelayCommand]
    private void ResetDefaults()
    {
        ErrorMessage = null;
        ConnectionTestMessage = null;
        ApplyFrom(new UserSettings(IconMode: TrayIconMode.Large));
    }

    [RelayCommand]
    private void OpenTaskbarSettings()
    {
        Result result = _shellLinkLauncher.Launch(SettingsUiConstants.TaskbarSettingsUri);
        if (result.IsFailure)
        {
            ErrorMessage = result.Error?.Message ?? Copy.SaveErrorFallback;
        }
    }

    [RelayCommand]
    private async Task TestConnectionAsync()
    {
        if (IsTestingConnection)
        {
            return;
        }

        if (_context.TestConnectionAsync is null)
        {
            ConnectionTestMessage = Copy.TestUnavailable;
            return;
        }

        IsTestingConnection = true;
        ErrorMessage = null;
        try
        {
            Result<string> result = await _context.TestConnectionAsync(CancellationToken.None);
            if (result.IsSuccess && !string.IsNullOrWhiteSpace(result.Value))
            {
                ConnectionTestMessage = result.Value;
            }
            else
            {
                ConnectionTestMessage = null;
                ErrorMessage = result.Error?.Message ?? Copy.TestUnavailable;
            }
        }
        finally
        {
            IsTestingConnection = false;
        }
    }

    private void ApplyFrom(UserSettings settings)
    {
        SelectedModel = settings.SelectedModel;
        PollingIntervalSeconds = Math.Clamp(
            settings.PollingIntervalMs / SettingsUiConstants.MillisecondsPerSecond,
            SettingsUiConstants.MinPollingSeconds,
            SettingsUiConstants.MaxPollingSeconds);
        AutoShutdownEnabled = settings.AutoShutdownEnabled;
        CriticalBatteryPercent = settings.CriticalBatteryPercent;
        PreShutdownWarningSeconds = settings.PreShutdownWarningSeconds;
        ThemePreference = settings.ThemePreference;
        IconMode = settings.IconMode ?? TrayIconMode.Large;
        StartWithWindows = settings.StartWithWindows;
        AutoMuteOvernight = settings.AutoMuteOvernight;
        IsRestartRequiredNoticeVisible = SelectedModel != _context.ActiveRuntimeModel;
    }
}

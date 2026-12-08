using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VoltTray.UI.Tokens;

namespace VoltTray.UI.Dialogs;

internal sealed partial class CriticalAlertViewModel : ObservableObject
{
    public event Action? PostponeRequested;
    public event Action? ShutdownNowRequested;

    [ObservableProperty] public partial string Title { get; set; } = LocalizationConstants.CriticalAlertTitleEn;
    [ObservableProperty] public partial string Subtitle { get; set; } = LocalizationConstants.CriticalAlertSubtitleEn;
    [ObservableProperty] public partial string BatteryChipText { get; set; } = string.Empty;
    [ObservableProperty] public partial string CountdownText { get; set; } = "00:00";
    [ObservableProperty] public partial double ProgressPercent { get; set; }
    [ObservableProperty] public partial string InputAcLabel { get; set; } = LocalizationConstants.CriticalAlertInputAcLabelEn;
    [ObservableProperty] public partial string BatteryLabel { get; set; } = LocalizationConstants.CriticalAlertBatteryLabelEn;
    [ObservableProperty] public partial string ActiveLoadLabel { get; set; } = LocalizationConstants.CriticalAlertLoadLabelEn;
    [ObservableProperty] public partial string InputAcText { get; set; } = LocalizationConstants.UnavailablePlaceholder;
    [ObservableProperty] public partial string BatteryText { get; set; } = LocalizationConstants.UnavailablePlaceholder;
    [ObservableProperty] public partial string ActiveLoadText { get; set; } = LocalizationConstants.UnavailablePlaceholder;
    [ObservableProperty] public partial string PostponeLabel { get; set; } = LocalizationConstants.CriticalAlertPostponeEn;
    [ObservableProperty] public partial string ShutdownNowLabel { get; set; } = LocalizationConstants.CriticalAlertShutdownNowEn;
    [ObservableProperty] public partial bool IsDryRun { get; set; }

    public void Update(CriticalAlertContext context, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(culture);

        CriticalAlertCopyRecord copy = CriticalAlertLocalizationProvider.GetCopy(culture);
        IsDryRun = context.IsDryRun;
        Title = context.IsDryRun ? copy.DryRunTitle : copy.Title;
        Subtitle = context.IsDryRun ? copy.DryRunSubtitle : copy.Subtitle;
        InputAcLabel = copy.InputAcLabel;
        BatteryLabel = copy.BatteryLabel;
        ActiveLoadLabel = copy.ActiveLoadLabel;
        PostponeLabel = copy.PostponeLabel;
        ShutdownNowLabel = context.IsDryRun ? copy.DryRunActionLabel : copy.ShutdownNowLabel;

        int batteryPct = Math.Clamp(context.BatteryPercentage, 0, 100);
        BatteryChipText = string.Format(CultureInfo.InvariantCulture, copy.ChipFormat, batteryPct);

        int remaining = Math.Max(0, context.Warning.SecondsRemaining);
        int total = Math.Max(1, context.Warning.TotalSeconds);
        var span = TimeSpan.FromSeconds(remaining);
        CountdownText = string.Format(
            CultureInfo.InvariantCulture,
            LocalizationConstants.CriticalAlertCountdownFormat,
            (int)span.TotalMinutes,
            span.Seconds);
        ProgressPercent = Math.Clamp((double)remaining / total * 100.0, 0.0, 100.0);

        InputAcText = string.Format(
            CultureInfo.InvariantCulture,
            LocalizationConstants.VoltageAcFormat,
            context.InputVoltageAc);
        BatteryText = string.Format(
            CultureInfo.InvariantCulture,
            LocalizationConstants.PercentFormat,
            batteryPct);
        ActiveLoadText = string.Format(
            CultureInfo.InvariantCulture,
            LocalizationConstants.CriticalAlertLoadWattsFormat,
            Math.Clamp(context.LoadPercentage, 0, 100),
            Math.Max(0, context.ActiveLoadWatts));
    }

    [RelayCommand]
    private void Postpone() => PostponeRequested?.Invoke();

    [RelayCommand]
    private void ShutdownNow() => ShutdownNowRequested?.Invoke();
}

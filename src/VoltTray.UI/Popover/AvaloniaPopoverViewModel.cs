using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VoltTray.Core.History;
using VoltTray.Core.Telemetry;
using VoltTray.Shared;
using VoltTray.UI.Models;
using VoltTray.UI.Themes;
using VoltTray.UI.Tokens;

namespace VoltTray.UI.Popover;

internal sealed partial class AvaloniaPopoverViewModel : ObservableObject
{
    private readonly Func<DateTimeOffset> _clock;
    private UpsTelemetry? _lastTelemetry;
    private TelemetryHistorySnapshot? _lastHistory;
    private CultureInfo _culture = CultureInfo.CurrentUICulture;
    private HistoryViewTab _activeTab = HistoryViewTab.FiveDays;

    public AvaloniaPopoverViewModel(Func<DateTimeOffset>? clock = null)
    {
        _clock = clock ?? (() => DateTimeOffset.Now);
        ApplyThemeBrushes(UITheme.Dark);
    }

    public event Action? SelfTestRequested;
    public event Action? ToggleBeeperRequested;
    public event Action? ResumeMonitoringRequested;
    public event Action? SettingsRequested;
    public event Action? ThemeToggleRequested;
    public event Action? RetryUsbScanRequested;

    public UITheme Theme { get; private set; } = UITheme.Dark;
    public UpsOperationalState State { get; private set; } = UpsOperationalState.LineNormal;
    public HistoryViewTab ActiveTab => _activeTab;
    public bool UseTransparentSurface { get; private set; } = true;

    [ObservableProperty] public partial IBrush CardSurfaceBrush { get; set; } = Brushes.Transparent;
    [ObservableProperty] public partial IBrush InsetSurfaceBrush { get; set; } = Brushes.Transparent;

    [ObservableProperty] public partial string BrandTitle { get; set; } = LocalizationConstants.BrandTitle;
    [ObservableProperty] public partial string Title { get; set; } = ApplicationDefaults.DefaultUpsDisplayName;
    [ObservableProperty] public partial string BankSubtitle { get; set; } = string.Empty;
    [ObservableProperty] public partial string StatusLabel { get; set; } = string.Empty;
    [ObservableProperty] public partial IBrush ChipBackgroundBrush { get; set; } = Brushes.Transparent;
    [ObservableProperty] public partial IBrush ChipForegroundBrush { get; set; } = Brushes.White;
    [ObservableProperty] public partial bool IsOnlineStatusIconVisible { get; set; }
    [ObservableProperty] public partial bool IsDarkTheme { get; set; } = true;
    [ObservableProperty] public partial string ThemeToggleTooltip { get; set; } = LocalizationConstants.ThemeToggleTooltipEn;

    [ObservableProperty] public partial bool IsNoCommState { get; set; }
    [ObservableProperty] public partial string NoCommTitle { get; set; } = LocalizationConstants.NoCommCardTitleEn;
    [ObservableProperty] public partial string NoCommSubtitle { get; set; } = LocalizationConstants.NoCommCardSubtitleEn;
    [ObservableProperty] public partial string RetryUsbScanLabel { get; set; } = LocalizationConstants.RetryUsbScanEn;
    [ObservableProperty] public partial string OpenSettingsLabel { get; set; } = LocalizationConstants.OpenSettingsEn;
    [ObservableProperty] public partial bool HasShutdownEta { get; set; }
    [ObservableProperty] public partial string ShutdownEtaText { get; set; } = string.Empty;

    [ObservableProperty] public partial bool IsDryRun { get; set; }
    [ObservableProperty] public partial string DryRunBadgeLabel { get; set; } = LocalizationConstants.StatusDryRunBadgeEn;
    [ObservableProperty] public partial string DryRunBannerText { get; set; } = LocalizationConstants.CardDryRunBannerEn;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ResumeMonitoringCommand))]
    public partial bool IsPausedBannerVisible { get; set; }
    [ObservableProperty] public partial string PausedBannerText { get; set; } = string.Empty;
    [ObservableProperty] public partial string PausedResumeLabel { get; set; } = LocalizationConstants.CardPausedResumeEn;

    [ObservableProperty] public partial bool IsOperationalBannerVisible { get; set; }
    [ObservableProperty] public partial bool IsNoCommBanner { get; set; }
    [ObservableProperty] public partial string OperationalBannerText { get; set; } = string.Empty;
    [ObservableProperty] public partial IBrush OperationalBannerBackgroundBrush { get; set; } = Brushes.Transparent;
    [ObservableProperty] public partial IBrush OperationalBannerBorderBrush { get; set; } = Brushes.Transparent;
    [ObservableProperty] public partial IBrush OperationalBannerForegroundBrush { get; set; } = Brushes.White;

    [ObservableProperty] public partial string GridSectionTitle { get; set; } = LocalizationConstants.GridSectionEn;
    [ObservableProperty] public partial string InputAcMicroLabel { get; set; } = LocalizationConstants.InputAcMicroLabelEn;
    [ObservableProperty] public partial string OutputLabel { get; set; } = LocalizationConstants.OutputLabelEn;
    [ObservableProperty] public partial string ModeLabel { get; set; } = LocalizationConstants.ModeLabelEn;
    [ObservableProperty] public partial string FaultRefLabel { get; set; } = LocalizationConstants.FaultRefLabelEn;
    [ObservableProperty] public partial string TemperatureLabel { get; set; } = LocalizationConstants.TemperatureLabelEn;
    [ObservableProperty] public partial string AcRangeLabel { get; set; } = LocalizationConstants.AcRangeLabel;
    [ObservableProperty] public partial string EventsLabel { get; set; } = LocalizationConstants.EventsLabel;

    [ObservableProperty] public partial string InputVoltageText { get; set; } = LocalizationConstants.UnavailablePlaceholder;
    [ObservableProperty] public partial IBrush InputVoltageBrush { get; set; } = Brushes.White;
    [ObservableProperty] public partial string OutputVoltageText { get; set; } = LocalizationConstants.UnavailablePlaceholder;
    [ObservableProperty] public partial string FrequencyText { get; set; } = LocalizationConstants.UnavailablePlaceholder;
    [ObservableProperty] public partial string RegulationModeText { get; set; } = LocalizationConstants.UnavailablePlaceholder;
    [ObservableProperty] public partial IBrush GridStateBrush { get; set; } = Brushes.White;
    [ObservableProperty] public partial string? FaultReferenceText { get; set; }
    [ObservableProperty] public partial bool HasFaultReference { get; set; }
    [ObservableProperty] public partial string? TemperatureText { get; set; }
    [ObservableProperty] public partial bool HasTemperature { get; set; }
    [ObservableProperty] public partial string AcRangeText { get; set; } = LocalizationConstants.UnavailablePlaceholder;
    [ObservableProperty] public partial string GridEventsText { get; set; } = LocalizationConstants.UnavailablePlaceholder;
    [ObservableProperty] public partial IBrush GridEventsBrush { get; set; } = Brushes.White;

    [ObservableProperty] public partial string BatterySectionTitle { get; set; } = LocalizationConstants.BatterySectionEn;
    [ObservableProperty] public partial string RuntimeMicroLabel { get; set; } = LocalizationConstants.RuntimeMicroLabelEn;
    [ObservableProperty] public partial string CapacityLabel { get; set; } = LocalizationConstants.CapacityLabelEn;
    [ObservableProperty] public partial string StageLabel { get; set; } = LocalizationConstants.StageLabel;
    [ObservableProperty] public partial string Cell1Label { get; set; } = LocalizationConstants.Cell1Label;
    [ObservableProperty] public partial string Cell2Label { get; set; } = LocalizationConstants.Cell2Label;

    [ObservableProperty] public partial string BatteryVoltageText { get; set; } = LocalizationConstants.UnavailablePlaceholder;
    [ObservableProperty] public partial string RuntimeText { get; set; } = LocalizationConstants.UnavailablePlaceholder;
    [ObservableProperty] public partial string BatteryPercentageText { get; set; } = LocalizationConstants.UnavailablePlaceholder;
    [ObservableProperty] public partial string ChargeStageText { get; set; } = LocalizationConstants.StageFloatLabel;
    [ObservableProperty] public partial IBrush ChargeStageBrush { get; set; } = Brushes.White;
    [ObservableProperty] public partial string Cell1Text { get; set; } = LocalizationConstants.UnavailablePlaceholder;
    [ObservableProperty] public partial string Cell2Text { get; set; } = LocalizationConstants.UnavailablePlaceholder;
    [ObservableProperty] public partial string BatteryFooterText { get; set; } = string.Empty;

    [ObservableProperty] public partial string ActiveLoadSectionTitle { get; set; } = LocalizationConstants.ActiveLoadSectionEn;
    [ObservableProperty] public partial string FreeKpiLabel { get; set; } = LocalizationConstants.FreeKpiLabel;
    [ObservableProperty] public partial string SessionMaxKpiLabel { get; set; } = LocalizationConstants.SessionMaxKpiLabel;
    [ObservableProperty] public partial string TodayKpiLabel { get; set; } = LocalizationConstants.TodayKpiLabel;
    [ObservableProperty] public partial int LoadPercentage { get; set; }
    [ObservableProperty] public partial string LoadPercentageText { get; set; } = LocalizationConstants.UnavailablePlaceholder;
    [ObservableProperty] public partial string ActiveLoadCeilingText { get; set; } = string.Empty;
    [ObservableProperty] public partial IBrush LoadSeverityBrush { get; set; } = Brushes.White;
    [ObservableProperty] public partial string FreeWattsText { get; set; } = LocalizationConstants.UnavailablePlaceholder;
    [ObservableProperty] public partial IBrush FreeWattsBrush { get; set; } = Brushes.White;
    [ObservableProperty] public partial string SessionMaxWattsText { get; set; } = LocalizationConstants.UnavailablePlaceholder;
    [ObservableProperty] public partial IBrush SessionMaxBrush { get; set; } = Brushes.White;
    [ObservableProperty] public partial string TodayUsageText { get; set; } = LocalizationConstants.UnavailablePlaceholder;
    [ObservableProperty] public partial IBrush TodayUsageBrush { get; set; } = Brushes.White;

    [ObservableProperty] public partial string HistorySectionTitle { get; set; } = LocalizationConstants.HistorySectionTitle;
    [ObservableProperty] public partial string Tab5DaysLabel { get; set; } = LocalizationConstants.HistoryTab5DaysLabel;
    [ObservableProperty] public partial string TabMonthLabel { get; set; } = LocalizationConstants.HistoryTabMonthLabel;
    [ObservableProperty] public partial string TabOutagesLabel { get; set; } = LocalizationConstants.HistoryTabOutagesLabel;
    [ObservableProperty] public partial string DailyEnergyLabel { get; set; } = LocalizationConstants.DailyEnergyLabel;
    [ObservableProperty] public partial string PcOffLegendLabel { get; set; } = LocalizationConstants.PcOffLegendLabel;
    [ObservableProperty] public partial string MonthlyCalendarLabel { get; set; } = LocalizationConstants.MonthlyCalendarLabel;
    [ObservableProperty] public partial string MonthLegendOffLabel { get; set; } = LocalizationConstants.MonthCalendarLegendOffLabel;
    [ObservableProperty] public partial string MonthLegendSeparator { get; set; } = LocalizationConstants.MonthCalendarLegendSeparator;
    [ObservableProperty] public partial string MonthLegendOutageLabel { get; set; } = LocalizationConstants.MonthCalendarLegendOutageLabel;
    [ObservableProperty] public partial string NoOutagesRecordedLabel { get; set; } = LocalizationConstants.NoOutagesRecordedLabel;
    [ObservableProperty] public partial string NoOutagesSubtitleLabel { get; set; } = LocalizationConstants.NoOutagesSubtitleLabel;
    [ObservableProperty] public partial string TotalKwhKpiLabel { get; set; } = LocalizationConstants.TotalKwhKpiLabel;
    [ObservableProperty] public partial string AvgPerDayKpiLabel { get; set; } = LocalizationConstants.AvgPerDayKpiLabel;
    [ObservableProperty] public partial string AvrFixesKpiLabel { get; set; } = LocalizationConstants.AvrFixesKpiLabel;
    [ObservableProperty] public partial string OutagesKpiLabel { get; set; } = LocalizationConstants.OutagesKpiLabel;

    [ObservableProperty] public partial string TipAcRange { get; set; } = LocalizationConstants.TipAcRange;
    [ObservableProperty] public partial string TipEvents { get; set; } = LocalizationConstants.TipEvents;
    [ObservableProperty] public partial string TipPeukertRuntime { get; set; } = LocalizationConstants.TipPeukertRuntime;
    [ObservableProperty] public partial string TipStage { get; set; } = LocalizationConstants.TipStage;
    [ObservableProperty] public partial string TipHealthRint { get; set; } = LocalizationConstants.TipHealthRint;
    [ObservableProperty] public partial string TipFree { get; set; } = LocalizationConstants.TipFree;
    [ObservableProperty] public partial string TipSessionMax { get; set; } = LocalizationConstants.TipSessionMax;
    [ObservableProperty] public partial string TipToday { get; set; } = LocalizationConstants.TipToday;
    [ObservableProperty] public partial string TipDailyEnergy { get; set; } = LocalizationConstants.TipDailyEnergy;
    [ObservableProperty] public partial string TipMonthlyCalendar { get; set; } = LocalizationConstants.TipMonthlyCalendar;
    [ObservableProperty] public partial string TipTotalKwh { get; set; } = LocalizationConstants.TipTotalKwh;
    [ObservableProperty] public partial string TipAvgPerDay { get; set; } = LocalizationConstants.TipAvgPerDay;
    [ObservableProperty] public partial string TipAvrFixes { get; set; } = LocalizationConstants.TipAvrFixes;
    [ObservableProperty] public partial string TipOutages { get; set; } = LocalizationConstants.TipOutages;

    [ObservableProperty] public partial bool IsFiveDaysVisible { get; set; } = true;
    [ObservableProperty] public partial bool IsMonthVisible { get; set; }
    [ObservableProperty] public partial bool IsOutagesVisible { get; set; }
    [ObservableProperty] public partial bool HasPeriodKpis { get; set; } = true;
    [ObservableProperty] public partial bool HasNoOutages { get; set; } = true;

    [ObservableProperty] public partial IBrush Tab5DaysBg { get; set; } = Brushes.Transparent;
    [ObservableProperty] public partial IBrush TabMonthBg { get; set; } = Brushes.Transparent;
    [ObservableProperty] public partial IBrush TabOutagesBg { get; set; } = Brushes.Transparent;
    [ObservableProperty] public partial IBrush Tab5DaysFg { get; set; } = Brushes.White;
    [ObservableProperty] public partial IBrush TabMonthFg { get; set; } = Brushes.White;
    [ObservableProperty] public partial IBrush TabOutagesFg { get; set; } = Brushes.White;

    [ObservableProperty] public partial int MonthRows { get; set; } = PopoverLayoutConstants.HistoryCalendarRowsDefault;
    [ObservableProperty] public partial int MonthFirstColumn { get; set; }
    [ObservableProperty] public partial string TotalKwhText { get; set; } = string.Empty;
    [ObservableProperty] public partial IBrush TotalKwhBrush { get; set; } = Brushes.White;
    [ObservableProperty] public partial string AvgPerDayText { get; set; } = string.Empty;
    [ObservableProperty] public partial IBrush AvgPerDayBrush { get; set; } = Brushes.White;
    [ObservableProperty] public partial string AvrFixesText { get; set; } = string.Empty;
    [ObservableProperty] public partial IBrush AvrFixesBrush { get; set; } = Brushes.White;
    [ObservableProperty] public partial string OutagesText { get; set; } = string.Empty;
    [ObservableProperty] public partial IBrush OutagesBrush { get; set; } = Brushes.White;

    [ObservableProperty] public partial string SelfTestButtonLabel { get; set; } = LocalizationConstants.BatteryTestEn;
    [ObservableProperty] public partial string BeeperButtonLabel { get; set; } = LocalizationConstants.MuteAlarmEn;
    [ObservableProperty] public partial bool IsBeeperMuted { get; set; }
    [ObservableProperty] public partial IBrush BeeperButtonForeground { get; set; } = Brushes.White;
    [ObservableProperty] public partial IBrush BeeperIconForeground { get; set; } = Brushes.White;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SelfTestCommand))]
    public partial bool CanRunSelfTest { get; set; } = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ToggleBeeperCommand))]
    public partial bool CanToggleBeeper { get; set; } = true;

    public ObservableCollection<string> WeekdayHeaders { get; } = [];
    public ObservableCollection<FiveDaySlotItem> FiveDaySlotItems { get; } = [];
    public ObservableCollection<MonthDayCellItem> MonthDayItems { get; } = [];
    public ObservableCollection<OutageRowItem> OutageItems { get; } = [];

    public void Update(
        UpsTelemetry telemetry,
        UITheme theme,
        TelemetryHistorySnapshot? history,
        bool isDryRun,
        int? pausedMinutesRemaining,
        CultureInfo culture,
        int? criticalShutdownPercentThreshold = null)
    {
        ArgumentNullException.ThrowIfNull(telemetry);
        ArgumentNullException.ThrowIfNull(culture);

        _lastTelemetry = telemetry;
        _lastHistory = history;
        _culture = culture;
        Theme = theme;
        IsDarkTheme = theme == UITheme.Dark;
        State = telemetry.State;
        IsNoCommState = telemetry.State == UpsOperationalState.CommunicationsLost;
        IsDryRun = isDryRun;

        ApplyLocalizedStaticLabels(culture);
        ApplyThemeBrushes(theme);

        PopoverViewModel baseModel = PopoverViewModel.FromTelemetry(telemetry, culture, history);
        ThemeBrushCache brushes = ThemeBrushCache.ForTheme(theme);

        Title = baseModel.Title;
        BankSubtitle = baseModel.BankSubtitle;
        StatusLabel = baseModel.StatusLabel;
        (ChipBackgroundBrush, ChipForegroundBrush) = brushes.ResolveStatusChipBrushes(telemetry.State);
        IsOnlineStatusIconVisible = telemetry.State == UpsOperationalState.LineNormal;

        UpdateOperationalBanners(telemetry.State, pausedMinutesRemaining, brushes, culture);
        UpdateElectricalMetrics(telemetry, baseModel, history, brushes, culture, criticalShutdownPercentThreshold);
        UpdateHistoryView(history, brushes, culture);
        UpdateActionDock(telemetry, baseModel, brushes);
    }

    public void ApplyTransparency(bool useTransparentSurface)
    {
        UseTransparentSurface = useTransparentSurface;
        ApplyThemeBrushes(Theme);
    }

    public void ClearCollections()
    {
        WeekdayHeaders.Clear();
        FiveDaySlotItems.Clear();
        MonthDayItems.Clear();
        OutageItems.Clear();
        _lastTelemetry = null;
        _lastHistory = null;
    }

    [RelayCommand]
    private void SelectFiveDays() => SetActiveTab(HistoryViewTab.FiveDays);

    [RelayCommand]
    private void SelectMonth() => SetActiveTab(HistoryViewTab.Month);

    [RelayCommand]
    private void SelectOutages() => SetActiveTab(HistoryViewTab.OutageDays);

    [RelayCommand(CanExecute = nameof(CanRunSelfTest))]
    private void SelfTest() => SelfTestRequested?.Invoke();

    [RelayCommand(CanExecute = nameof(CanToggleBeeper))]
    private void ToggleBeeper() => ToggleBeeperRequested?.Invoke();

    [RelayCommand(CanExecute = nameof(IsPausedBannerVisible))]
    private void ResumeMonitoring() => ResumeMonitoringRequested?.Invoke();

    [RelayCommand]
    private void ToggleTheme() => ThemeToggleRequested?.Invoke();

    [RelayCommand]
    private void RetryUsbScan() => RetryUsbScanRequested?.Invoke();

    [RelayCommand]
    private void OpenSettings() => SettingsRequested?.Invoke();

    private void SetActiveTab(HistoryViewTab tab)
    {
        if (_activeTab == tab)
        {
            return;
        }

        _activeTab = tab;
        ThemeBrushCache brushes = ThemeBrushCache.ForTheme(Theme);
        UpdateHistoryView(_lastHistory, brushes, _culture);
    }

    private void ApplyThemeBrushes(UITheme theme)
    {
        ThemeBrushCache brushes = ThemeBrushCache.ForTheme(theme);
        CardSurfaceBrush = brushes.GetBrush(
            UseTransparentSurface ? ThemeResourceTokens.AcrylicSurfaceBrush : ThemeResourceTokens.SurfaceBrush);
        InsetSurfaceBrush = brushes.GetBrush(
            UseTransparentSurface ? ThemeResourceTokens.AcrylicSurfaceInsetBrush : ThemeResourceTokens.SurfaceInsetBrush);
    }

    private void ApplyLocalizedStaticLabels(CultureInfo culture)
    {
        BrandTitle = LocalizationConstants.BrandTitle;
        ThemeToggleTooltip = UiLocalizationCatalog.Resolve(
            LocalizationConstants.ThemeToggleTooltipEn, LocalizationConstants.ThemeToggleTooltipEs, culture);
        NoCommTitle = UiLocalizationCatalog.Resolve(
            LocalizationConstants.NoCommCardTitleEn, LocalizationConstants.NoCommCardTitleEs, culture);
        NoCommSubtitle = UiLocalizationCatalog.Resolve(
            LocalizationConstants.NoCommCardSubtitleEn, LocalizationConstants.NoCommCardSubtitleEs, culture);
        RetryUsbScanLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.RetryUsbScanEn, LocalizationConstants.RetryUsbScanEs, culture);
        OpenSettingsLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.OpenSettingsEn, LocalizationConstants.OpenSettingsEs, culture);

        DryRunBadgeLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.StatusDryRunBadgeEn, LocalizationConstants.StatusDryRunBadgeEs, culture);
        DryRunBannerText = UiLocalizationCatalog.Resolve(
            LocalizationConstants.CardDryRunBannerEn, LocalizationConstants.CardDryRunBannerEs, culture);
        PausedResumeLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.CardPausedResumeEn, LocalizationConstants.CardPausedResumeEs, culture);

        GridSectionTitle = UiLocalizationCatalog.Resolve(
            LocalizationConstants.GridSectionEn, LocalizationConstants.GridSectionEs, culture);
        InputAcMicroLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.InputAcMicroLabelEn, LocalizationConstants.InputAcMicroLabelEs, culture);
        OutputLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.OutputLabelEn, LocalizationConstants.OutputLabelEs, culture);
        ModeLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.ModeLabelEn, LocalizationConstants.ModeLabelEs, culture);
        FaultRefLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.FaultRefLabelEn, LocalizationConstants.FaultRefLabelEs, culture);
        TemperatureLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.TemperatureLabelEn, LocalizationConstants.TemperatureLabelEs, culture);
        AcRangeLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.AcRangeLabel, LocalizationConstants.AcRangeLabelEs, culture);
        EventsLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.EventsLabel, LocalizationConstants.EventsLabelEs, culture);

        BatterySectionTitle = UiLocalizationCatalog.Resolve(
            LocalizationConstants.BatterySectionEn, LocalizationConstants.BatterySectionEs, culture);
        RuntimeMicroLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.RuntimeMicroLabelEn, LocalizationConstants.RuntimeMicroLabelEs, culture);
        CapacityLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.CapacityLabelEn, LocalizationConstants.CapacityLabelEs, culture);
        StageLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.StageLabel, LocalizationConstants.StageLabelEs, culture);
        Cell1Label = LocalizationConstants.Cell1Label;
        Cell2Label = LocalizationConstants.Cell2Label;

        ActiveLoadSectionTitle = UiLocalizationCatalog.Resolve(
            LocalizationConstants.ActiveLoadSectionEn, LocalizationConstants.ActiveLoadSectionEs, culture);
        FreeKpiLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.FreeKpiLabel, LocalizationConstants.FreeKpiLabelEs, culture);
        SessionMaxKpiLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.SessionMaxKpiLabel, LocalizationConstants.SessionMaxKpiLabelEs, culture);
        TodayKpiLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.TodayKpiLabel, LocalizationConstants.TodayKpiLabelEs, culture);

        HistorySectionTitle = UiLocalizationCatalog.Resolve(
            LocalizationConstants.HistorySectionTitle, LocalizationConstants.HistorySectionTitleEs, culture);
        Tab5DaysLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.HistoryTab5DaysLabel, LocalizationConstants.HistoryTab5DaysLabelEs, culture);
        TabMonthLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.HistoryTabMonthLabel, LocalizationConstants.HistoryTabMonthLabelEs, culture);
        TabOutagesLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.HistoryTabOutagesLabel, LocalizationConstants.HistoryTabOutagesLabelEs, culture);
        DailyEnergyLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.DailyEnergyLabel, LocalizationConstants.DailyEnergyLabelEs, culture);
        PcOffLegendLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.PcOffLegendLabel, LocalizationConstants.PcOffLegendLabelEs, culture);
        MonthlyCalendarLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.MonthlyCalendarLabel, LocalizationConstants.MonthlyCalendarLabelEs, culture);
        MonthLegendOffLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.MonthCalendarLegendOffLabel, LocalizationConstants.MonthCalendarLegendOffLabelEs, culture);
        MonthLegendSeparator = LocalizationConstants.MonthCalendarLegendSeparator;
        MonthLegendOutageLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.MonthCalendarLegendOutageLabel, LocalizationConstants.MonthCalendarLegendOutageLabelEs, culture);
        NoOutagesRecordedLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.NoOutagesRecordedLabel, LocalizationConstants.NoOutagesRecordedLabelEs, culture);
        NoOutagesSubtitleLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.NoOutagesSubtitleLabel, LocalizationConstants.NoOutagesSubtitleLabelEs, culture);
        TotalKwhKpiLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.TotalKwhKpiLabel, LocalizationConstants.TotalKwhKpiLabelEs, culture);
        AvgPerDayKpiLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.AvgPerDayKpiLabel, LocalizationConstants.AvgPerDayKpiLabelEs, culture);
        AvrFixesKpiLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.AvrFixesKpiLabel, LocalizationConstants.AvrFixesKpiLabelEs, culture);
        OutagesKpiLabel = UiLocalizationCatalog.Resolve(
            LocalizationConstants.OutagesKpiLabel, LocalizationConstants.OutagesKpiLabelEs, culture);

        TipAcRange = UiLocalizationCatalog.Resolve(LocalizationConstants.TipAcRange, LocalizationConstants.TipAcRangeEs, culture);
        TipEvents = UiLocalizationCatalog.Resolve(LocalizationConstants.TipEvents, LocalizationConstants.TipEventsEs, culture);
        TipPeukertRuntime = UiLocalizationCatalog.Resolve(LocalizationConstants.TipPeukertRuntime, LocalizationConstants.TipPeukertRuntimeEs, culture);
        TipStage = UiLocalizationCatalog.Resolve(LocalizationConstants.TipStage, LocalizationConstants.TipStageEs, culture);
        TipHealthRint = UiLocalizationCatalog.Resolve(LocalizationConstants.TipHealthRint, LocalizationConstants.TipHealthRintEs, culture);
        TipFree = UiLocalizationCatalog.Resolve(LocalizationConstants.TipFree, LocalizationConstants.TipFreeEs, culture);
        TipSessionMax = UiLocalizationCatalog.Resolve(LocalizationConstants.TipSessionMax, LocalizationConstants.TipSessionMaxEs, culture);
        TipToday = UiLocalizationCatalog.Resolve(LocalizationConstants.TipToday, LocalizationConstants.TipTodayEs, culture);
        TipDailyEnergy = UiLocalizationCatalog.Resolve(LocalizationConstants.TipDailyEnergy, LocalizationConstants.TipDailyEnergyEs, culture);
        TipMonthlyCalendar = UiLocalizationCatalog.Resolve(LocalizationConstants.TipMonthlyCalendar, LocalizationConstants.TipMonthlyCalendarEs, culture);
        TipTotalKwh = UiLocalizationCatalog.Resolve(LocalizationConstants.TipTotalKwh, LocalizationConstants.TipTotalKwhEs, culture);
        TipAvgPerDay = UiLocalizationCatalog.Resolve(LocalizationConstants.TipAvgPerDay, LocalizationConstants.TipAvgPerDayEs, culture);
        TipAvrFixes = UiLocalizationCatalog.Resolve(LocalizationConstants.TipAvrFixes, LocalizationConstants.TipAvrFixesEs, culture);
        TipOutages = UiLocalizationCatalog.Resolve(LocalizationConstants.TipOutages, LocalizationConstants.TipOutagesEs, culture);

        WeekdayHeaders.Clear();
        string headerSpec = UiLocalizationCatalog.Resolve(
            LocalizationConstants.MonthWeekdayHeadersEn, LocalizationConstants.MonthWeekdayHeadersEs, culture);
        foreach (string dayHeader in headerSpec.Split(','))
        {
            WeekdayHeaders.Add(dayHeader);
        }
    }

    private void UpdateOperationalBanners(
        UpsOperationalState state,
        int? pausedMinutesRemaining,
        ThemeBrushCache brushes,
        CultureInfo culture)
    {
        if (state == UpsOperationalState.Paused)
        {
            int minutes = Math.Max(1, pausedMinutesRemaining ?? ApplicationDefaults.DefaultPauseMinutes);
            string template = UiLocalizationCatalog.Resolve(
                LocalizationConstants.CardPausedBannerEn, LocalizationConstants.CardPausedBannerEs, culture);
            PausedBannerText = template.Replace(
                LocalizationConstants.MinutesTemplateToken,
                minutes.ToString(CultureInfo.InvariantCulture),
                StringComparison.Ordinal);
            IsPausedBannerVisible = true;
            IsOperationalBannerVisible = false;
            IsNoCommBanner = false;
            return;
        }

        IsPausedBannerVisible = false;
        PausedBannerText = string.Empty;

        switch (state)
        {
            case UpsOperationalState.OnBattery:
                IsOperationalBannerVisible = true;
                IsNoCommBanner = false;
                OperationalBannerText = UiLocalizationCatalog.Resolve(
                    LocalizationConstants.CardOnBatteryBannerEn, LocalizationConstants.CardOnBatteryBannerEs, culture);
                OperationalBannerBackgroundBrush = brushes.GetBrush(ThemeResourceTokens.BannerWarningBgBrush);
                OperationalBannerBorderBrush = brushes.GetBrush(ThemeResourceTokens.BannerWarningBorderBrush);
                OperationalBannerForegroundBrush = brushes.GetBrush(ThemeResourceTokens.WarningBrush);
                break;

            case UpsOperationalState.BatteryLow:
                IsOperationalBannerVisible = true;
                IsNoCommBanner = false;
                OperationalBannerText = UiLocalizationCatalog.Resolve(
                    LocalizationConstants.CardBatteryLowBannerEn, LocalizationConstants.CardBatteryLowBannerEs, culture);
                OperationalBannerBackgroundBrush = brushes.GetBrush(ThemeResourceTokens.BannerDangerBgBrush);
                OperationalBannerBorderBrush = brushes.GetBrush(ThemeResourceTokens.BannerDangerBorderBrush);
                OperationalBannerForegroundBrush = brushes.GetBrush(ThemeResourceTokens.DangerBrush);
                break;

            case UpsOperationalState.Fault:
                IsOperationalBannerVisible = true;
                IsNoCommBanner = false;
                OperationalBannerText = UiLocalizationCatalog.Resolve(
                    LocalizationConstants.CardFaultBannerEn, LocalizationConstants.CardFaultBannerEs, culture);
                OperationalBannerBackgroundBrush = brushes.GetBrush(ThemeResourceTokens.BannerDangerBgBrush);
                OperationalBannerBorderBrush = brushes.GetBrush(ThemeResourceTokens.BannerDangerBorderBrush);
                OperationalBannerForegroundBrush = brushes.GetBrush(ThemeResourceTokens.DangerBrush);
                break;

            case UpsOperationalState.CommunicationsLost:
                IsOperationalBannerVisible = true;
                IsNoCommBanner = true;
                OperationalBannerText = UiLocalizationCatalog.Resolve(
                    LocalizationConstants.CardNoCommBannerEn, LocalizationConstants.CardNoCommBannerEs, culture);
                OperationalBannerBackgroundBrush = brushes.GetBrush(ThemeResourceTokens.BannerNeutralBgBrush);
                OperationalBannerBorderBrush = brushes.GetBrush(ThemeResourceTokens.BannerNeutralBorderBrush);
                OperationalBannerForegroundBrush = brushes.GetBrush(ThemeResourceTokens.TextMutedBrush);
                break;

            default:
                IsOperationalBannerVisible = false;
                IsNoCommBanner = false;
                OperationalBannerText = string.Empty;
                break;
        }
    }

    private void UpdateElectricalMetrics(
        UpsTelemetry telemetry,
        PopoverViewModel baseModel,
        TelemetryHistorySnapshot? history,
        ThemeBrushCache brushes,
        CultureInfo culture,
        int? criticalShutdownPercentThreshold)
    {
        GridStateBrush = brushes.ResolveGridStateBrush(telemetry.State);
        InputVoltageBrush = telemetry.State == UpsOperationalState.ChargingAvr
            ? brushes.GetBrush(ThemeResourceTokens.AccentBrush)
            : brushes.GetBrush(ThemeResourceTokens.TextBrush);

        int todayAvr = history?.TodayAvrCount ?? 0;
        int todayOutages = history?.TodayOutageCount ?? 0;
        string gridEventsFormat = UiLocalizationCatalog.Resolve(
            LocalizationConstants.GridEventsFormatEn, LocalizationConstants.GridEventsFormatEs, culture);
        GridEventsText = string.Format(CultureInfo.InvariantCulture, gridEventsFormat, todayAvr, todayOutages);
        GridEventsBrush = brushes.ResolveSeverityBrush(baseModel.GridEventsSeverity);

        if (telemetry.State == UpsOperationalState.CommunicationsLost)
        {
            HasShutdownEta = false;
            ShutdownEtaText = string.Empty;
            InputVoltageText = LocalizationConstants.UnavailablePlaceholder;
            OutputVoltageText = LocalizationConstants.UnavailablePlaceholder;
            FrequencyText = LocalizationConstants.UnavailablePlaceholder;
            RegulationModeText = LocalizationConstants.UnavailablePlaceholder;
            FaultReferenceText = null;
            HasFaultReference = false;
            TemperatureText = null;
            HasTemperature = false;
            AcRangeText = LocalizationConstants.UnavailablePlaceholder;

            BatteryVoltageText = LocalizationConstants.UnavailablePlaceholder;
            RuntimeText = LocalizationConstants.UnavailablePlaceholder;
            BatteryPercentageText = LocalizationConstants.UnavailablePlaceholder;
            ChargeStageText = LocalizationConstants.UnavailablePlaceholder;
            ChargeStageBrush = brushes.GetBrush(ThemeResourceTokens.TextMutedBrush);
            Cell1Text = LocalizationConstants.UnavailablePlaceholder;
            Cell2Text = LocalizationConstants.UnavailablePlaceholder;
            BatteryFooterText = LocalizationConstants.UnavailablePlaceholder;

            LoadPercentage = 0;
            LoadPercentageText = LocalizationConstants.UnavailablePlaceholder;
            ActiveLoadCeilingText = string.Empty;
            LoadSeverityBrush = brushes.GetBrush(ThemeResourceTokens.TextMutedBrush);
            FreeWattsText = LocalizationConstants.UnavailablePlaceholder;
            FreeWattsBrush = brushes.GetBrush(ThemeResourceTokens.TextMutedBrush);
            SessionMaxWattsText = baseModel.SessionMaxWattsText ?? LocalizationConstants.UnavailablePlaceholder;
            SessionMaxBrush = brushes.ResolveSeverityBrush(baseModel.SessionMaxSeverity);
            TodayUsageText = baseModel.TodayUsageText ?? LocalizationConstants.UnavailablePlaceholder;
            TodayUsageBrush = brushes.ResolveSeverityBrush(baseModel.TodayUsageSeverity);
            return;
        }

        InputVoltageText = baseModel.InputVoltageText;
        OutputVoltageText = baseModel.OutputVoltageText;
        FrequencyText = baseModel.FrequencyText;
        RegulationModeText = baseModel.RegulationModeText;

        FaultReferenceText = baseModel.FaultReferenceText;
        HasFaultReference = !string.IsNullOrWhiteSpace(baseModel.FaultReferenceText);
        TemperatureText = baseModel.TemperatureText;
        HasTemperature = !string.IsNullOrWhiteSpace(baseModel.TemperatureText);
        AcRangeText = baseModel.AcRangeText ?? LocalizationConstants.UnavailablePlaceholder;

        BatteryVoltageText = baseModel.BatteryVoltageText;
        RuntimeText = baseModel.RuntimeText != LocalizationConstants.UnavailablePlaceholder
            ? baseModel.RuntimeText
            : baseModel.BatteryPercentageText;
        BatteryPercentageText = baseModel.BatteryPercentageText;

        bool isDischarging = telemetry.State is UpsOperationalState.OnBattery or UpsOperationalState.BatteryLow;
        double perBatteryV = telemetry.BankSpec.SeriesBatteryCount > 0
            ? telemetry.BatteryVoltageDc / telemetry.BankSpec.SeriesBatteryCount
            : telemetry.BatteryVoltageDc;
        ChargeStageText = isDischarging
            ? UiLocalizationCatalog.Resolve(LocalizationConstants.StageDischargingLabel, LocalizationConstants.StageDischargingLabelEs, culture)
            : (perBatteryV >= HistoryDomainConstants.FloatVoltagePerBatteryThreshold
                ? UiLocalizationCatalog.Resolve(LocalizationConstants.StageFloatLabel, LocalizationConstants.StageFloatLabelEs, culture)
                : UiLocalizationCatalog.Resolve(LocalizationConstants.StageChargingLabel, LocalizationConstants.StageChargingLabelEs, culture));
        ChargeStageBrush = brushes.ResolveSeverityBrush(baseModel.ChargeStageSeverity);

        Cell1Text = baseModel.Cell1Text ?? LocalizationConstants.UnavailablePlaceholder;
        Cell2Text = baseModel.Cell2Text ?? LocalizationConstants.UnavailablePlaceholder;
        string loadSuffix = UiLocalizationCatalog.Resolve(
            LocalizationConstants.LoadCapacitySuffixEn, LocalizationConstants.LoadCapacitySuffixEs, culture);
        BatteryFooterText = baseModel.BankEnergyWhText is not null
            ? FormattableString.Invariant($"{baseModel.BankEnergyWhText} · {baseModel.LoadPercentageText} {loadSuffix}")
            : FormattableString.Invariant($"{baseModel.LoadPercentageText} {loadSuffix}");

        bool showEta = telemetry.State is UpsOperationalState.OnBattery or UpsOperationalState.BatteryLow
            && criticalShutdownPercentThreshold is int threshold
            && telemetry.EstimatedRuntimeMinutes is > 0;
        if (showEta && criticalShutdownPercentThreshold is int pctThreshold && telemetry.EstimatedRuntimeMinutes is int estMinutes)
        {
            int etaMinutes = telemetry.BatteryPercentage > pctThreshold
                ? Math.Max(1, (int)Math.Round(
                    estMinutes * (double)(telemetry.BatteryPercentage - pctThreshold) / Math.Max(1, telemetry.BatteryPercentage),
                    MidpointRounding.AwayFromZero))
                : 0;
            string etaFormat = UiLocalizationCatalog.Resolve(
                LocalizationConstants.ShutdownEtaFormatEn, LocalizationConstants.ShutdownEtaFormatEs, culture);
            ShutdownEtaText = string.Format(CultureInfo.InvariantCulture, etaFormat, pctThreshold, etaMinutes);
            HasShutdownEta = true;
        }
        else
        {
            HasShutdownEta = false;
            ShutdownEtaText = string.Empty;
        }

        LoadPercentage = baseModel.LoadPercentage;
        LoadPercentageText = baseModel.LoadPercentageText;
        ActiveLoadCeilingText = baseModel.ActiveLoadCeilingText ?? string.Empty;
        LoadSeverityBrush = ResolveLoadSeverityBrush(baseModel.LoadPercentage, brushes);
        FreeWattsText = baseModel.FreeWattsText ?? LocalizationConstants.UnavailablePlaceholder;
        FreeWattsBrush = brushes.ResolveSeverityBrush(baseModel.FreeWattsSeverity);
        SessionMaxWattsText = baseModel.SessionMaxWattsText ?? LocalizationConstants.UnavailablePlaceholder;
        SessionMaxBrush = brushes.ResolveSeverityBrush(baseModel.SessionMaxSeverity);
        TodayUsageText = baseModel.TodayUsageText ?? LocalizationConstants.UnavailablePlaceholder;
        TodayUsageBrush = brushes.ResolveSeverityBrush(baseModel.TodayUsageSeverity);
    }

    private void UpdateHistoryView(
        TelemetryHistorySnapshot? history,
        ThemeBrushCache brushes,
        CultureInfo culture)
    {
        IsFiveDaysVisible = _activeTab == HistoryViewTab.FiveDays;
        IsMonthVisible = _activeTab == HistoryViewTab.Month;
        IsOutagesVisible = _activeTab == HistoryViewTab.OutageDays;
        HasPeriodKpis = _activeTab != HistoryViewTab.OutageDays;

        IBrush activeTabBg = brushes.GetBrush(ThemeResourceTokens.TabActiveBgBrush);
        IBrush activeTabFg = brushes.GetBrush(ThemeResourceTokens.TextBrush);
        IBrush mutedTabFg = brushes.GetBrush(ThemeResourceTokens.TextMutedBrush);

        Tab5DaysBg = _activeTab == HistoryViewTab.FiveDays ? activeTabBg : Brushes.Transparent;
        TabMonthBg = _activeTab == HistoryViewTab.Month ? activeTabBg : Brushes.Transparent;
        TabOutagesBg = _activeTab == HistoryViewTab.OutageDays ? activeTabBg : Brushes.Transparent;
        Tab5DaysFg = _activeTab == HistoryViewTab.FiveDays ? activeTabFg : mutedTabFg;
        TabMonthFg = _activeTab == HistoryViewTab.Month ? activeTabFg : mutedTabFg;
        TabOutagesFg = _activeTab == HistoryViewTab.OutageDays ? activeTabFg : mutedTabFg;

        IReadOnlyList<DailyTelemetrySummary> days = history?.RecentDays ?? [];
        IReadOnlyList<PowerOutageEvent> outages = history?.RecentOutages ?? [];
        DateOnly today = DateOnly.FromDateTime(_clock().LocalDateTime);

        UpdateFiveDaySlots(days, today, brushes, culture);
        UpdateMonthCalendar(days, today, brushes, culture);
        UpdateOutageRows(outages, brushes, culture);

        int windowDays = _activeTab == HistoryViewTab.Month
            ? PopoverLayoutConstants.HistoryMonthWindowDays
            : PopoverLayoutConstants.HistoryFiveDayWindowDays;
        UpdatePeriodKpis(days, today, windowDays, brushes);
    }

    private void UpdateFiveDaySlots(
        IReadOnlyList<DailyTelemetrySummary> days,
        DateOnly today,
        ThemeBrushCache brushes,
        CultureInfo culture)
    {
        FiveDaySlotItems.Clear();
        Dictionary<DateOnly, DailyTelemetrySummary> byDate = days.ToDictionary(d => d.Date);
        IBrush pcOffFill = brushes.GetBrush(ThemeResourceTokens.PcOffFillBrush);
        IBrush pcOffStroke = brushes.GetBrush(ThemeResourceTokens.PcOffStrokeBrush);
        IBrush mutedBrush = brushes.GetBrush(ThemeResourceTokens.TextMutedBrush);

        int slotCount = PopoverLayoutConstants.HistoryFiveDaySlots;
        double maxKwh = PopoverLayoutConstants.HistoryBarMinMaxKwh;
        for (int i = 0; i < slotCount; i++)
        {
            DateOnly slotDate = today.AddDays(-(slotCount - 1 - i));
            if (byDate.TryGetValue(slotDate, out DailyTelemetrySummary? activeSummary) && activeSummary.EnergyKwh > maxKwh)
            {
                maxKwh = activeSummary.EnergyKwh;
            }
        }

        for (int i = 0; i < slotCount; i++)
        {
            DateOnly date = today.AddDays(-(slotCount - 1 - i));
            bool isToday = date == today;
            string dayLabel = isToday
                ? UiLocalizationCatalog.Resolve(LocalizationConstants.TodayShortLabel, LocalizationConstants.TodayShortLabelEs, culture)
                : date.ToString(LocalizationConstants.DateShortMonthDayFormat, CultureInfo.InvariantCulture);

            bool hasEnergy = byDate.TryGetValue(date, out DailyTelemetrySummary? summary) && summary.EnergyKwh > 0.0;
            if (!hasEnergy)
            {
                string pcOffTip = string.Format(
                    CultureInfo.InvariantCulture,
                    UiLocalizationCatalog.Resolve(LocalizationConstants.HistoryBarPcOffTooltipEn, LocalizationConstants.HistoryBarPcOffTooltipEs, culture),
                    dayLabel);
                FiveDaySlotItems.Add(new FiveDaySlotItem(
                    DayLabel: dayLabel,
                    ValueLabel: LocalizationConstants.PcOffDashSymbol,
                    IsPcOff: true,
                    EnergyKwh: 0.0,
                    Severity: MetricSeverity.Nominal,
                    TooltipText: pcOffTip,
                    ValueBrush: mutedBrush,
                    PcOffStrokeBrush: pcOffStroke,
                    PcOffFillBrush: pcOffFill,
                    BarHeight: 0.0,
                    BarFillBrush: Brushes.Transparent));
                continue;
            }

            double kwh = summary!.EnergyKwh;
            string valueText = PopoverViewModel.FormatEnergyText(kwh);
            MetricSeverity severity = ResolveKwhSeverity(kwh);
            double ratio = Math.Clamp(kwh / maxKwh, PopoverLayoutConstants.HistoryBarMinHeightRatio, 1.0);
            double barHeight = Math.Round(ratio * PopoverLayoutConstants.HistoryBarTrackHeight, 1);
            IBrush barBrush = brushes.GetBrush(severity switch
            {
                MetricSeverity.Critical => ThemeResourceTokens.VtDangerBrush,
                MetricSeverity.Medium => ThemeResourceTokens.VtWarningBrush,
                _ => ThemeResourceTokens.VtOkBrush
            });
            string tip = string.Format(
                CultureInfo.InvariantCulture,
                UiLocalizationCatalog.Resolve(LocalizationConstants.HistoryBarTooltipFormatEn, LocalizationConstants.HistoryBarTooltipFormatEs, culture),
                dayLabel,
                valueText);
            FiveDaySlotItems.Add(new FiveDaySlotItem(
                DayLabel: dayLabel,
                ValueLabel: valueText,
                IsPcOff: false,
                EnergyKwh: kwh,
                Severity: severity,
                TooltipText: tip,
                ValueBrush: brushes.ResolveSeverityBrush(severity),
                PcOffStrokeBrush: pcOffStroke,
                PcOffFillBrush: pcOffFill,
                BarHeight: barHeight,
                BarFillBrush: barBrush));
        }
    }

    private void UpdateMonthCalendar(
        IReadOnlyList<DailyTelemetrySummary> days,
        DateOnly today,
        ThemeBrushCache brushes,
        CultureInfo culture)
    {
        MonthDayItems.Clear();
        Dictionary<DateOnly, DailyTelemetrySummary> byDate = days.ToDictionary(d => d.Date);
        var firstOfMonth = new DateOnly(today.Year, today.Month, 1);
        int daysInMonth = DateTime.DaysInMonth(today.Year, today.Month);
        int cols = PopoverLayoutConstants.WeekdayCount;
        int startCol = ((int)firstOfMonth.DayOfWeek + (cols - 1)) % cols;

        MonthFirstColumn = startCol;
        MonthRows = (startCol + daysInMonth + cols - 1) / cols;

        IBrush mutedBrush = brushes.GetBrush(ThemeResourceTokens.TextMutedBrush);
        IBrush dangerBrush = brushes.GetBrush(ThemeResourceTokens.DangerBrush);

        for (int day = 1; day <= daysInMonth; day++)
        {
            var date = new DateOnly(today.Year, today.Month, day);
            string dateLabel = date.ToString(LocalizationConstants.DateShortMonthDayFormat, CultureInfo.InvariantCulture);
            bool hasEnergy = byDate.TryGetValue(date, out DailyTelemetrySummary? summary) && summary.EnergyKwh > 0.0;

            if (!hasEnergy)
            {
                (IBrush fill, IBrush border, IBrush fg) = brushes.ResolveCalendarCellBrushes(MetricSeverity.Nominal, isOff: true);
                string offTip = string.Format(
                    CultureInfo.InvariantCulture,
                    UiLocalizationCatalog.Resolve(LocalizationConstants.MonthDayOffTooltipEn, LocalizationConstants.MonthDayOffTooltipEs, culture),
                    dateLabel);
                MonthDayItems.Add(new MonthDayCellItem(
                    DayText: day.ToString(CultureInfo.InvariantCulture),
                    TooltipText: offTip,
                    IsPcOff: true,
                    HasOutage: false,
                    CellBackgroundBrush: fill,
                    CellBorderBrush: border,
                    DayForegroundBrush: mutedBrush,
                    OutageDotBrush: dangerBrush));
                continue;
            }

            double kwh = summary!.EnergyKwh;
            MetricSeverity severity = ResolveKwhSeverity(kwh);
            (IBrush activeFill, IBrush activeBorder, IBrush activeFg) = brushes.ResolveCalendarCellBrushes(severity, isOff: false);
            string energyText = PopoverViewModel.FormatEnergyText(kwh);
            string tip = summary.OutageCount > 0
                ? string.Format(
                    CultureInfo.InvariantCulture,
                    UiLocalizationCatalog.Resolve(LocalizationConstants.MonthDayOutageTooltipEn, LocalizationConstants.MonthDayOutageTooltipEs, culture),
                    dateLabel,
                    energyText,
                    summary.OutageCount)
                : string.Format(
                    CultureInfo.InvariantCulture,
                    UiLocalizationCatalog.Resolve(LocalizationConstants.MonthDayUsageTooltipEn, LocalizationConstants.MonthDayUsageTooltipEs, culture),
                    dateLabel,
                    energyText);

            MonthDayItems.Add(new MonthDayCellItem(
                DayText: day.ToString(CultureInfo.InvariantCulture),
                TooltipText: tip,
                IsPcOff: false,
                HasOutage: summary.OutageCount > 0,
                CellBackgroundBrush: activeFill,
                CellBorderBrush: activeBorder,
                DayForegroundBrush: activeFg,
                OutageDotBrush: dangerBrush));
        }
    }

    private void UpdateOutageRows(
        IReadOnlyList<PowerOutageEvent> outages,
        ThemeBrushCache brushes,
        CultureInfo culture)
    {
        OutageItems.Clear();
        int count = Math.Min(PopoverLayoutConstants.HistoryMaxOutageRows, outages.Count);
        for (int i = 0; i < count; i++)
        {
            PowerOutageEvent outage = outages[i];
            string dateText = outage.StartedAt.ToLocalTime().ToString(
                LocalizationConstants.DateShortMonthDayFormat,
                CultureInfo.InvariantCulture);

            string durText = outage.DurationSeconds >= PopoverLayoutConstants.SecondsPerMinute
                ? string.Format(
                    CultureInfo.InvariantCulture,
                    UiLocalizationCatalog.Resolve(LocalizationConstants.OutageDurationMinutesFormatEn, LocalizationConstants.OutageDurationMinutesFormatEs, culture),
                    outage.DurationSeconds / PopoverLayoutConstants.SecondsPerMinute)
                : string.Format(
                    CultureInfo.InvariantCulture,
                    UiLocalizationCatalog.Resolve(LocalizationConstants.OutageDurationSecondsFormatEn, LocalizationConstants.OutageDurationSecondsFormatEs, culture),
                    outage.DurationSeconds);

            string contextText = outage.PreEventAvrCount > 0
                ? string.Format(
                    CultureInfo.InvariantCulture,
                    UiLocalizationCatalog.Resolve(LocalizationConstants.OutagePreEventsFormatEn, LocalizationConstants.OutagePreEventsFormatEs, culture),
                    outage.PreEventAvrCount)
                : (outage.MinBatteryVoltageDc < PopoverLayoutConstants.HistoryOutageLowVoltageThreshold
                    ? UiLocalizationCatalog.Resolve(LocalizationConstants.OutageAutoShutdownRiskLabel, LocalizationConstants.OutageAutoShutdownRiskLabelEs, culture)
                    : UiLocalizationCatalog.Resolve(LocalizationConstants.OutageGridRestoredLabel, LocalizationConstants.OutageGridRestoredLabelEs, culture));

            string titleText = string.Format(CultureInfo.InvariantCulture, LocalizationConstants.OutageTitleFormat, dateText, durText);
            string detailLine = string.Format(
                CultureInfo.InvariantCulture,
                UiLocalizationCatalog.Resolve(LocalizationConstants.OutageDetailFormatEn, LocalizationConstants.OutageDetailFormatEs, culture),
                outage.MinBatteryVoltageDc,
                contextText);

            MetricSeverity severity = outage.DurationSeconds >= PopoverLayoutConstants.HistoryOutageDangerSeconds ||
                                      outage.MinBatteryVoltageDc < PopoverLayoutConstants.HistoryOutageLowVoltageThreshold
                ? MetricSeverity.Critical
                : (outage.DurationSeconds >= PopoverLayoutConstants.HistoryOutageWarningSeconds || outage.PreEventAvrCount > 0
                    ? MetricSeverity.Medium
                    : MetricSeverity.Nominal);

            OutageItems.Add(new OutageRowItem(
                TitleText: titleText,
                DetailText: detailLine,
                TitleBrush: brushes.ResolveSeverityBrush(severity),
                ShowDivider: i < count - 1));
        }

        HasNoOutages = OutageItems.Count == 0;
    }

    private void UpdatePeriodKpis(
        IReadOnlyList<DailyTelemetrySummary> days,
        DateOnly today,
        int windowDays,
        ThemeBrushCache brushes)
    {
        DateOnly cutoff = today.AddDays(-(windowDays - 1));
        List<DailyTelemetrySummary> window = days.Where(d => d.Date >= cutoff).ToList();

        double totalKwh = window.Sum(d => d.EnergyKwh);
        int activeDays = window.Count(d => d.EnergyKwh > 0.0);
        double avgKwh = activeDays > 0 ? totalKwh / activeDays : 0.0;
        int totalAvr = window.Sum(d => d.AvrEventCount);
        int totalOutages = window.Sum(d => d.OutageCount);

        MetricSeverity avgSeverity = ResolveKwhSeverity(avgKwh);
        TotalKwhText = PopoverViewModel.FormatEnergyText(totalKwh);
        TotalKwhBrush = brushes.ResolveSeverityBrush(avgSeverity);
        AvgPerDayText = PopoverViewModel.FormatEnergyText(avgKwh);
        AvgPerDayBrush = brushes.ResolveSeverityBrush(avgSeverity);

        AvrFixesText = totalAvr.ToString(CultureInfo.InvariantCulture);
        AvrFixesBrush = brushes.ResolveSeverityBrush(totalAvr > 0 ? MetricSeverity.Medium : MetricSeverity.Nominal);

        OutagesText = totalOutages.ToString(CultureInfo.InvariantCulture);
        MetricSeverity outagesSeverity = totalOutages >= PopoverLayoutConstants.HistoryOutagesDangerCount
            ? MetricSeverity.Critical
            : (totalOutages > 0 ? MetricSeverity.Medium : MetricSeverity.Nominal);
        OutagesBrush = brushes.ResolveSeverityBrush(outagesSeverity);
    }

    private void UpdateActionDock(
        UpsTelemetry telemetry,
        PopoverViewModel baseModel,
        ThemeBrushCache brushes)
    {
        SelfTestButtonLabel = baseModel.SelfTestButtonLabel;
        BeeperButtonLabel = baseModel.BeeperButtonLabel;
        IsBeeperMuted = telemetry.IsBeeperMuted;

        bool isDisconnectedOrPaused = telemetry.State is UpsOperationalState.CommunicationsLost or UpsOperationalState.Paused;
        CanRunSelfTest = !telemetry.IsTestInProgress && !isDisconnectedOrPaused;
        CanToggleBeeper = !isDisconnectedOrPaused;

        BeeperButtonForeground = CanToggleBeeper
            ? brushes.GetBrush(ThemeResourceTokens.TextBrush)
            : brushes.GetBrush(ThemeResourceTokens.TextMutedBrush);
        BeeperIconForeground = !CanToggleBeeper || telemetry.IsBeeperMuted
            ? brushes.GetBrush(ThemeResourceTokens.TextMutedBrush)
            : brushes.GetBrush(ThemeResourceTokens.OkBrush);
    }

    private static IBrush ResolveLoadSeverityBrush(int loadPercentage, ThemeBrushCache brushes) => loadPercentage switch
    {
        >= PopoverLayoutConstants.LoadDangerThreshold => brushes.GetBrush(ThemeResourceTokens.DangerBrush),
        >= PopoverLayoutConstants.LoadWarningThreshold => brushes.GetBrush(ThemeResourceTokens.WarningBrush),
        _ => brushes.GetBrush(ThemeResourceTokens.OkBrush)
    };

    private static MetricSeverity ResolveKwhSeverity(double kwh) => kwh switch
    {
        _ when kwh >= PopoverLayoutConstants.HistoryKwhDangerThreshold => MetricSeverity.Critical,
        _ when kwh >= PopoverLayoutConstants.HistoryKwhWarningThreshold => MetricSeverity.Medium,
        _ => MetricSeverity.Nominal
    };
}

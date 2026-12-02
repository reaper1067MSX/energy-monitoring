using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using VoltTray.Poc.Shared.Presentation;
using VoltTray.Poc.Shared.Simulation;
using VoltTray.Poc.Shared.Telemetry;
using VoltTray.Poc.Shared.Tokens;
using VoltTray.Poc.Wpf.Services;

namespace VoltTray.Poc.Wpf.ViewModels;

internal sealed class PopoverViewModel : ObservableObject
{
    private readonly SimulatedTelemetryProvider _provider;
    private readonly DateOnly? _demoDate;
    private readonly Action<PocThemeMode> _applyTheme;

    private HistoryViewTab _activeTab = HistoryViewTab.FiveDays;
    private PocThemeMode _themeMode;
    private PopoverLayoutState _state;

    public PopoverViewModel(
        SimulatedTelemetryProvider provider,
        DateOnly? demoDate,
        PocThemeMode initialTheme,
        Action<PocThemeMode> applyTheme)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _demoDate = demoDate;
        _themeMode = initialTheme;
        _applyTheme = applyTheme ?? throw new ArgumentNullException(nameof(applyTheme));

        SelectFiveDaysCommand = new RelayCommand(() => SetActiveTab(HistoryViewTab.FiveDays));
        SelectMonthCommand = new RelayCommand(() => SetActiveTab(HistoryViewTab.Month));
        SelectOutagesCommand = new RelayCommand(() => SetActiveTab(HistoryViewTab.OutageDays));
        ToggleThemeCommand = new RelayCommand(ToggleTheme);
        SelfTestCommand = new RelayCommand(TriggerSelfTest, () => CanRunSelfTest);
        ToggleBeeperCommand = new RelayCommand(ToggleBeeper);

        _state = PopoverPresentationBuilder.Build(
            _provider.CurrentTelemetry,
            _provider.CurrentHistory,
            _activeTab,
            _themeMode,
            _demoDate);
        ApplyState(_state);
    }

    public event Action? PlotDataUpdated;

    public RelayCommand SelectFiveDaysCommand { get; }
    public RelayCommand SelectMonthCommand { get; }
    public RelayCommand SelectOutagesCommand { get; }
    public RelayCommand ToggleThemeCommand { get; }
    public RelayCommand SelfTestCommand { get; }
    public RelayCommand ToggleBeeperCommand { get; }

    public ObservableCollection<FiveDaySlotItem> FiveDaySlotItems { get; } = [];
    public ObservableCollection<CalendarCellItem> MonthGridItems { get; } = [];
    public ObservableCollection<OutageRowItem> OutageItems { get; } = [];

    public IReadOnlyList<FiveDayBarSlotState> FiveDayBars => _state.FiveDayBars;
    public PocThemeMode ThemeMode => _themeMode;
    public HistoryViewTab ActiveTab => _activeTab;

    public string Title => _state.Header.Title;
    public string BankSubtitle => _state.Header.BankSubtitle;
    public string ThemeToggleText => _themeMode == PocThemeMode.Dark ? "Light" : "Dark";
    public string StatusLabel => _state.Header.StatusLabel;
    public Brush ChipBackgroundBrush { get; private set; } = Brushes.Transparent;
    public Brush ChipForegroundBrush { get; private set; } = Brushes.Transparent;
    public Brush ChipBorderBrush { get; private set; } = Brushes.Transparent;

    public string FrequencyText => _state.Grid.FrequencyText;
    public string InputVoltageText => _state.Grid.InputVoltageText;
    public string OutputVoltageText => _state.Grid.OutputVoltageText;
    public string RegulationModeText => _state.Grid.RegulationModeText;
    public string AcRangeText => _state.Grid.AcRangeText;
    public string EventsText => _state.Grid.EventsText;
    public Brush GridStateBrush { get; private set; } = Brushes.Transparent;
    public Brush EventsBrush { get; private set; } = Brushes.Transparent;

    public string BatteryVoltageText => _state.Battery.BatteryVoltageText;
    public string RuntimeText => _state.Battery.RuntimeText;
    public string BatteryPercentageText => _state.Battery.BatteryPercentageText;
    public string ChargeStageText => _state.Battery.ChargeStageText;
    public string Cell1Text => _state.Battery.Cell1Text;
    public string Cell2Text => _state.Battery.Cell2Text;
    public string BatteryFooterText => string.Create(
        CultureInfo.InvariantCulture,
        $"{_state.Battery.BankEnergyWhText} · {_state.Load.LoadPercentageText} load");
    public Brush ChargeStageBrush { get; private set; } = Brushes.Transparent;

    public string LoadPercentageText => _state.Load.LoadPercentageText;
    public string ActiveLoadCeilingText => _state.Load.ActiveLoadCeilingText;
    public GridLength LoadFillGridLength => new(Math.Max(0, _state.Load.LoadPercentage), GridUnitType.Star);
    public GridLength LoadRemainderGridLength => new(Math.Max(0, 100 - _state.Load.LoadPercentage), GridUnitType.Star);
    public Brush LoadSeverityBrush { get; private set; } = Brushes.Transparent;
    public string FreeWattsText => _state.Load.FreeWattsText;
    public Brush FreeWattsBrush { get; private set; } = Brushes.Transparent;
    public string SessionMaxWattsText => _state.Load.SessionMaxWattsText;
    public Brush SessionMaxBrush { get; private set; } = Brushes.Transparent;
    public string TodayUsageText => _state.Load.TodayUsageText;
    public Brush TodayUsageBrush { get; private set; } = Brushes.Transparent;

    public bool IsFiveDaysVisible => _activeTab == HistoryViewTab.FiveDays;
    public Visibility FiveDaysVisibility => _activeTab == HistoryViewTab.FiveDays ? Visibility.Visible : Visibility.Collapsed;
    public Visibility MonthVisibility => _activeTab == HistoryViewTab.Month ? Visibility.Visible : Visibility.Collapsed;
    public Visibility OutagesVisibility => _activeTab == HistoryViewTab.OutageDays ? Visibility.Visible : Visibility.Collapsed;
    public Visibility PeriodKpisVisibility => _state.PeriodKpis is not null ? Visibility.Visible : Visibility.Collapsed;
    public Visibility OutageListVisibility => OutageItems.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    public Visibility NoOutagesVisibility => OutageItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

    public Brush Tab5DaysBg { get; private set; } = Brushes.Transparent;
    public Brush Tab5DaysFg { get; private set; } = Brushes.Transparent;
    public Brush TabMonthBg { get; private set; } = Brushes.Transparent;
    public Brush TabMonthFg { get; private set; } = Brushes.Transparent;
    public Brush TabOutagesBg { get; private set; } = Brushes.Transparent;
    public Brush TabOutagesFg { get; private set; } = Brushes.Transparent;

    public int MonthRows => _state.MonthRows;

    public string TotalKwhText => _state.PeriodKpis?.TotalKwhText ?? string.Empty;
    public string AvgPerDayText => _state.PeriodKpis?.AvgPerDayText ?? string.Empty;
    public string AvrFixesText => _state.PeriodKpis?.AvrFixesText ?? string.Empty;
    public string OutagesText => _state.PeriodKpis?.OutagesText ?? string.Empty;
    public Brush TotalKwhBrush { get; private set; } = Brushes.Transparent;
    public Brush AvgPerDayBrush { get; private set; } = Brushes.Transparent;
    public Brush AvrFixesBrush { get; private set; } = Brushes.Transparent;
    public Brush OutagesBrush { get; private set; } = Brushes.Transparent;

    public string SelfTestButtonLabel => _state.ActionDock.SelfTestButtonLabel;
    public bool CanRunSelfTest => !_state.ActionDock.IsTestInProgress;
    public string BeeperButtonLabel => _state.ActionDock.BeeperButtonLabel;
    public Brush BeeperButtonForeground { get; private set; } = Brushes.Transparent;

    public void SetActiveTab(HistoryViewTab tab)
    {
        if (_activeTab == tab)
        {
            return;
        }

        _activeTab = tab;
        RefreshFromProvider();
    }

    public void ToggleTheme()
    {
        _themeMode = _themeMode == PocThemeMode.Dark ? PocThemeMode.Light : PocThemeMode.Dark;
        _applyTheme(_themeMode);
        RefreshFromProvider();
    }

    public void ApplyExternalTheme(PocThemeMode mode)
    {
        if (_themeMode == mode)
        {
            return;
        }

        _themeMode = mode;
        RefreshFromProvider();
    }

    public void RefreshFromProvider()
    {
        PopoverLayoutState next = PopoverPresentationBuilder.Build(
            _provider.CurrentTelemetry,
            _provider.CurrentHistory,
            _activeTab,
            _themeMode,
            _demoDate);
        ApplyState(next);
    }

    private void TriggerSelfTest()
    {
        _provider.TriggerSelfTest();
        RefreshFromProvider();
    }

    private void ToggleBeeper()
    {
        _provider.ToggleBeeper();
        RefreshFromProvider();
    }

    private void ApplyState(PopoverLayoutState state)
    {
        _state = state;
        PocThemePalette palette = state.Palette;

        ChipBackgroundBrush = WpfThemeService.CreateFrozenBrush(state.Header.ChipBackgroundHex);
        ChipForegroundBrush = WpfThemeService.CreateFrozenBrush(state.Header.ChipForegroundHex);
        ChipBorderBrush = WpfThemeService.CreateFrozenBrush(state.Header.ChipForegroundHex, 90);
        GridStateBrush = ResolveOperationalBrush(state.Header.State, palette);
        EventsBrush = ResolveSeverityBrush(state.Grid.EventsSeverity, palette);
        ChargeStageBrush = ResolveSeverityBrush(state.Battery.ChargeStageSeverity, palette);
        LoadSeverityBrush = ResolveSeverityBrush(state.Load.LoadSeverity, palette);
        FreeWattsBrush = ResolveSeverityBrush(state.Load.FreeWattsSeverity, palette);
        SessionMaxBrush = ResolveSeverityBrush(state.Load.SessionMaxSeverity, palette);
        TodayUsageBrush = ResolveSeverityBrush(state.Load.TodayUsageSeverity, palette);

        Brush activeTabBg = WpfThemeService.CreateFrozenBrush(
            _themeMode == PocThemeMode.Dark ? "#FFFFFF" : "#18181B",
            PocLayoutTokens.HistoryTabActiveFillAlpha);
        Brush activeTabFg = WpfThemeService.CreateFrozenBrush(palette.Text);
        Brush inactiveTabFg = WpfThemeService.CreateFrozenBrush(palette.TextMuted);

        Tab5DaysBg = _activeTab == HistoryViewTab.FiveDays ? activeTabBg : Brushes.Transparent;
        Tab5DaysFg = _activeTab == HistoryViewTab.FiveDays ? activeTabFg : inactiveTabFg;
        TabMonthBg = _activeTab == HistoryViewTab.Month ? activeTabBg : Brushes.Transparent;
        TabMonthFg = _activeTab == HistoryViewTab.Month ? activeTabFg : inactiveTabFg;
        TabOutagesBg = _activeTab == HistoryViewTab.OutageDays ? activeTabBg : Brushes.Transparent;
        TabOutagesFg = _activeTab == HistoryViewTab.OutageDays ? activeTabFg : inactiveTabFg;

        if (state.PeriodKpis is HistoryPeriodKpiState kpis)
        {
            TotalKwhBrush = ResolveSeverityBrush(kpis.TotalKwhSeverity, palette);
            AvgPerDayBrush = ResolveSeverityBrush(kpis.AvgPerDaySeverity, palette);
            AvrFixesBrush = ResolveSeverityBrush(kpis.AvrFixesSeverity, palette);
            OutagesBrush = ResolveSeverityBrush(kpis.OutagesSeverity, palette);
        }

        BeeperButtonForeground = WpfThemeService.CreateFrozenBrush(
            state.ActionDock.IsBeeperMuted ? palette.TextMuted : palette.Ok);

        RebuildFiveDaySlots(state.FiveDayBars, palette);
        RebuildMonthCells(state.MonthCells, palette);
        RebuildOutageRows(state.OutageRows, palette);

        SelfTestCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(string.Empty);
        PlotDataUpdated?.Invoke();
    }

    private void RebuildFiveDaySlots(IReadOnlyList<FiveDayBarSlotState> slots, PocThemePalette palette)
    {
        FiveDaySlotItems.Clear();
        Brush mutedBrush = WpfThemeService.CreateFrozenBrush(palette.TextMuted);
        Brush offFill = WpfThemeService.CreateFrozenBrush(palette.TextMuted, PocLayoutTokens.HistoryCalendarOffFillAlpha);
        Brush offStroke = WpfThemeService.CreateFrozenBrush(palette.TextMuted, PocLayoutTokens.HistoryCalendarOffStrokeAlpha);

        for (int i = 0; i < slots.Count; i++)
        {
            FiveDayBarSlotState s = slots[i];
            FiveDaySlotItems.Add(new FiveDaySlotItem
            {
                DayLabel = s.DayLabel,
                ValueLabel = s.ValueLabel,
                IsPcOff = s.IsPcOff,
                PcOffVisibility = s.IsPcOff ? Visibility.Visible : Visibility.Collapsed,
                ValueBrush = s.IsPcOff ? mutedBrush : ResolveSeverityBrush(s.Severity, palette),
                PcOffFillBrush = offFill,
                PcOffStrokeBrush = offStroke,
                TooltipText = s.TooltipText
            });
        }
    }

    private void RebuildMonthCells(IReadOnlyList<MonthCalendarCellState> cells, PocThemePalette palette)
    {
        MonthGridItems.Clear();

        // Prepend leading empty placeholder items so Day 1 aligns with cells[0].Column inside UniformGrid.
        int leadingCount = cells.Count > 0 ? cells[0].Column : 0;
        for (int i = 0; i < leadingCount; i++)
        {
            MonthGridItems.Add(new CalendarCellItem
            {
                IsPlaceholder = true,
                DayText = string.Empty,
                IsPcOff = false,
                ContentVisibility = Visibility.Hidden,
                ActiveBorderVisibility = Visibility.Collapsed,
                PcOffBorderVisibility = Visibility.Collapsed,
                OutageDotVisibility = Visibility.Collapsed,
                CellBackgroundBrush = Brushes.Transparent,
                CellBorderBrush = Brushes.Transparent,
                DayForegroundBrush = Brushes.Transparent,
                OutageDotBrush = Brushes.Transparent,
                TooltipText = null
            });
        }

        Brush offFill = WpfThemeService.CreateFrozenBrush(palette.TextMuted, PocLayoutTokens.HistoryCalendarOffFillAlpha);
        Brush offStroke = WpfThemeService.CreateFrozenBrush(palette.TextMuted, PocLayoutTokens.HistoryCalendarOffStrokeAlpha);
        Brush mutedText = WpfThemeService.CreateFrozenBrush(palette.TextMuted);
        Brush dangerBrush = WpfThemeService.CreateFrozenBrush(palette.Danger);

        for (int i = 0; i < cells.Count; i++)
        {
            MonthCalendarCellState cell = cells[i];
            string sevHex = cell.Severity switch
            {
                MetricSeverity.Critical => palette.Danger,
                MetricSeverity.Medium => palette.Warning,
                _ => palette.Ok
            };

            MonthGridItems.Add(new CalendarCellItem
            {
                IsPlaceholder = false,
                DayText = cell.Day.ToString(CultureInfo.InvariantCulture),
                IsPcOff = cell.IsPcOff,
                ContentVisibility = Visibility.Visible,
                ActiveBorderVisibility = cell.IsPcOff ? Visibility.Collapsed : Visibility.Visible,
                PcOffBorderVisibility = cell.IsPcOff ? Visibility.Visible : Visibility.Collapsed,
                OutageDotVisibility = cell.OutageCount > 0 ? Visibility.Visible : Visibility.Collapsed,
                CellBackgroundBrush = cell.IsPcOff
                    ? offFill
                    : WpfThemeService.CreateFrozenBrush(sevHex, PocLayoutTokens.HistoryCalendarActiveFillAlpha),
                CellBorderBrush = cell.IsPcOff
                    ? offStroke
                    : WpfThemeService.CreateFrozenBrush(sevHex, PocLayoutTokens.HistoryCalendarActiveStrokeAlpha),
                DayForegroundBrush = cell.IsPcOff
                    ? mutedText
                    : WpfThemeService.CreateFrozenBrush(sevHex),
                OutageDotBrush = dangerBrush,
                TooltipText = cell.TooltipText
            });
        }
    }

    private void RebuildOutageRows(IReadOnlyList<OutageRowState> rows, PocThemePalette palette)
    {
        OutageItems.Clear();
        for (int i = 0; i < rows.Count; i++)
        {
            OutageRowState row = rows[i];
            OutageItems.Add(new OutageRowItem
            {
                TitleText = row.TitleText,
                DetailText = row.DetailText,
                TitleBrush = ResolveSeverityBrush(row.Severity, palette),
                DividerVisibility = i < rows.Count - 1 ? Visibility.Visible : Visibility.Collapsed
            });
        }
    }

    private static SolidColorBrush ResolveSeverityBrush(MetricSeverity severity, PocThemePalette palette) =>
        severity switch
        {
            MetricSeverity.Critical => WpfThemeService.CreateFrozenBrush(palette.Danger),
            MetricSeverity.Medium => WpfThemeService.CreateFrozenBrush(palette.Warning),
            _ => WpfThemeService.CreateFrozenBrush(palette.Ok)
        };

    private static SolidColorBrush ResolveOperationalBrush(UpsOperationalState state, PocThemePalette palette) =>
        state switch
        {
            UpsOperationalState.Fault or UpsOperationalState.BatteryLow => WpfThemeService.CreateFrozenBrush(palette.Danger),
            UpsOperationalState.OnBattery or UpsOperationalState.ChargingAvr or UpsOperationalState.Paused => WpfThemeService.CreateFrozenBrush(palette.Warning),
            UpsOperationalState.LineNormal => WpfThemeService.CreateFrozenBrush(palette.Ok),
            _ => WpfThemeService.CreateFrozenBrush(palette.TextMuted)
        };
}

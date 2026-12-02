using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media;
using VoltTray.Poc.Shared.Presentation;
using VoltTray.Poc.Shared.Simulation;
using VoltTray.Poc.Shared.Telemetry;
using VoltTray.Poc.Shared.Tokens;

namespace VoltTray.Poc.Avalonia.ViewModels;

public sealed class PopoverViewModel : ObservableObject
{
    private const double LoadBarTrackWidth = 344.0;
    private readonly SimulatedTelemetryProvider _provider;
    private readonly DateOnly? _demoDate;
    private readonly Action<PocThemeMode> _onThemeChanged;
    private readonly Action? _onStateMutated;

    private HistoryViewTab _activeTab = HistoryViewTab.FiveDays;
    private PocThemeMode _themeMode;
    private PopoverLayoutState _layoutState;

    private string _title = string.Empty;
    private string _bankSubtitle = string.Empty;
    private string _statusLabel = string.Empty;
    private IBrush _chipBackgroundBrush = Brushes.Transparent;
    private IBrush _chipForegroundBrush = Brushes.White;
    private string _themeToggleText = "Light";

    private string _inputVoltageText = string.Empty;
    private string _outputVoltageText = string.Empty;
    private string _frequencyText = string.Empty;
    private string _regulationModeText = string.Empty;
    private IBrush _gridStateBrush = Brushes.White;
    private string _acRangeText = string.Empty;
    private string _eventsText = string.Empty;
    private IBrush _eventsBrush = Brushes.White;

    private string _batteryVoltageText = string.Empty;
    private string _runtimeText = string.Empty;
    private string _batteryPercentageText = string.Empty;
    private string _chargeStageText = string.Empty;
    private IBrush _chargeStageBrush = Brushes.White;
    private string _cell1Text = string.Empty;
    private string _cell2Text = string.Empty;
    private string _batteryFooterText = string.Empty;

    private string _loadPercentageText = string.Empty;
    private string _activeLoadCeilingText = string.Empty;
    private double _loadBarFillWidth;
    private IBrush _loadSeverityBrush = Brushes.White;
    private string _freeWattsText = string.Empty;
    private IBrush _freeWattsBrush = Brushes.White;
    private string _sessionMaxWattsText = string.Empty;
    private IBrush _sessionMaxBrush = Brushes.White;
    private string _todayUsageText = string.Empty;
    private IBrush _todayUsageBrush = Brushes.White;

    private int _monthRows = PocLayoutTokens.HistoryCalendarRowsDefault;
    private int _monthFirstColumn;
    private string _totalKwhText = string.Empty;
    private IBrush _totalKwhBrush = Brushes.White;
    private string _avgPerDayText = string.Empty;
    private IBrush _avgPerDayBrush = Brushes.White;
    private string _avrFixesText = string.Empty;
    private IBrush _avrFixesBrush = Brushes.White;
    private string _outagesText = string.Empty;
    private IBrush _outagesBrush = Brushes.White;

    private string _selfTestButtonLabel = PocCopyTokens.BatteryTestLabel;
    private string _beeperButtonLabel = PocCopyTokens.MuteAlarmLabel;
    private IBrush _beeperButtonForeground = Brushes.White;
    private bool _canRunSelfTest = true;

    private IBrush _tab5DaysBg = Brushes.Transparent;
    private IBrush _tabMonthBg = Brushes.Transparent;
    private IBrush _tabOutagesBg = Brushes.Transparent;
    private IBrush _tab5DaysFg = Brushes.White;
    private IBrush _tabMonthFg = Brushes.White;
    private IBrush _tabOutagesFg = Brushes.White;

    public PopoverViewModel(
        SimulatedTelemetryProvider provider,
        DateOnly? demoDate,
        PocThemeMode initialTheme,
        Action<PocThemeMode> onThemeChanged,
        Action? onStateMutated = null)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(onThemeChanged);

        _provider = provider;
        _demoDate = demoDate;
        _themeMode = initialTheme;
        _onThemeChanged = onThemeChanged;
        _onStateMutated = onStateMutated;

        SelectFiveDaysCommand = new RelayCommand(() => SetActiveTab(HistoryViewTab.FiveDays));
        SelectMonthCommand = new RelayCommand(() => SetActiveTab(HistoryViewTab.Month));
        SelectOutagesCommand = new RelayCommand(() => SetActiveTab(HistoryViewTab.OutageDays));
        ToggleThemeCommand = new RelayCommand(ToggleTheme);
        SelfTestCommand = new RelayCommand(TriggerSelfTest, () => CanRunSelfTest);
        ToggleBeeperCommand = new RelayCommand(ToggleBeeper);

        _layoutState = PopoverPresentationBuilder.Build(
            _provider.CurrentTelemetry,
            _provider.CurrentHistory,
            _activeTab,
            _themeMode,
            _demoDate);
        ApplyLayoutState(_layoutState);
    }

    public RelayCommand SelectFiveDaysCommand { get; }
    public RelayCommand SelectMonthCommand { get; }
    public RelayCommand SelectOutagesCommand { get; }
    public RelayCommand ToggleThemeCommand { get; }
    public RelayCommand SelfTestCommand { get; }
    public RelayCommand ToggleBeeperCommand { get; }

    public ObservableCollection<FiveDaySlotItem> FiveDaySlotItems { get; } = [];
    public ObservableCollection<MonthDayCellItem> MonthDayItems { get; } = [];
    public ObservableCollection<OutageRowItem> OutageItems { get; } = [];

    public IReadOnlyList<FiveDayBarSlotState> FiveDayBars => _layoutState.FiveDayBars;
    public PocThemeMode ThemeMode => _themeMode;
    public HistoryViewTab ActiveTab => _activeTab;

    public bool IsFiveDaysVisible => _activeTab == HistoryViewTab.FiveDays;
    public bool IsMonthVisible => _activeTab == HistoryViewTab.Month;
    public bool IsOutagesVisible => _activeTab == HistoryViewTab.OutageDays;
    public bool HasPeriodKpis => _activeTab is HistoryViewTab.FiveDays or HistoryViewTab.Month;
    public bool HasNoOutages => OutageItems.Count == 0;

    public string Title { get => _title; private set => SetProperty(ref _title, value); }
    public string BankSubtitle { get => _bankSubtitle; private set => SetProperty(ref _bankSubtitle, value); }
    public string StatusLabel { get => _statusLabel; private set => SetProperty(ref _statusLabel, value); }
    public IBrush ChipBackgroundBrush { get => _chipBackgroundBrush; private set => SetProperty(ref _chipBackgroundBrush, value); }
    public IBrush ChipForegroundBrush { get => _chipForegroundBrush; private set => SetProperty(ref _chipForegroundBrush, value); }
    public string ThemeToggleText { get => _themeToggleText; private set => SetProperty(ref _themeToggleText, value); }

    public string InputVoltageText { get => _inputVoltageText; private set => SetProperty(ref _inputVoltageText, value); }
    public string OutputVoltageText { get => _outputVoltageText; private set => SetProperty(ref _outputVoltageText, value); }
    public string FrequencyText { get => _frequencyText; private set => SetProperty(ref _frequencyText, value); }
    public string RegulationModeText { get => _regulationModeText; private set => SetProperty(ref _regulationModeText, value); }
    public IBrush GridStateBrush { get => _gridStateBrush; private set => SetProperty(ref _gridStateBrush, value); }
    public string AcRangeText { get => _acRangeText; private set => SetProperty(ref _acRangeText, value); }
    public string EventsText { get => _eventsText; private set => SetProperty(ref _eventsText, value); }
    public IBrush EventsBrush { get => _eventsBrush; private set => SetProperty(ref _eventsBrush, value); }

    public string BatteryVoltageText { get => _batteryVoltageText; private set => SetProperty(ref _batteryVoltageText, value); }
    public string RuntimeText { get => _runtimeText; private set => SetProperty(ref _runtimeText, value); }
    public string BatteryPercentageText { get => _batteryPercentageText; private set => SetProperty(ref _batteryPercentageText, value); }
    public string ChargeStageText { get => _chargeStageText; private set => SetProperty(ref _chargeStageText, value); }
    public IBrush ChargeStageBrush { get => _chargeStageBrush; private set => SetProperty(ref _chargeStageBrush, value); }
    public string Cell1Text { get => _cell1Text; private set => SetProperty(ref _cell1Text, value); }
    public string Cell2Text { get => _cell2Text; private set => SetProperty(ref _cell2Text, value); }
    public string BatteryFooterText { get => _batteryFooterText; private set => SetProperty(ref _batteryFooterText, value); }

    public string LoadPercentageText { get => _loadPercentageText; private set => SetProperty(ref _loadPercentageText, value); }
    public string ActiveLoadCeilingText { get => _activeLoadCeilingText; private set => SetProperty(ref _activeLoadCeilingText, value); }
    public double LoadBarFillWidth { get => _loadBarFillWidth; private set => SetProperty(ref _loadBarFillWidth, value); }
    public IBrush LoadSeverityBrush { get => _loadSeverityBrush; private set => SetProperty(ref _loadSeverityBrush, value); }
    public string FreeWattsText { get => _freeWattsText; private set => SetProperty(ref _freeWattsText, value); }
    public IBrush FreeWattsBrush { get => _freeWattsBrush; private set => SetProperty(ref _freeWattsBrush, value); }
    public string SessionMaxWattsText { get => _sessionMaxWattsText; private set => SetProperty(ref _sessionMaxWattsText, value); }
    public IBrush SessionMaxBrush { get => _sessionMaxBrush; private set => SetProperty(ref _sessionMaxBrush, value); }
    public string TodayUsageText { get => _todayUsageText; private set => SetProperty(ref _todayUsageText, value); }
    public IBrush TodayUsageBrush { get => _todayUsageBrush; private set => SetProperty(ref _todayUsageBrush, value); }

    public int MonthRows { get => _monthRows; private set => SetProperty(ref _monthRows, value); }
    public int MonthFirstColumn { get => _monthFirstColumn; private set => SetProperty(ref _monthFirstColumn, value); }
    public string TotalKwhText { get => _totalKwhText; private set => SetProperty(ref _totalKwhText, value); }
    public IBrush TotalKwhBrush { get => _totalKwhBrush; private set => SetProperty(ref _totalKwhBrush, value); }
    public string AvgPerDayText { get => _avgPerDayText; private set => SetProperty(ref _avgPerDayText, value); }
    public IBrush AvgPerDayBrush { get => _avgPerDayBrush; private set => SetProperty(ref _avgPerDayBrush, value); }
    public string AvrFixesText { get => _avrFixesText; private set => SetProperty(ref _avrFixesText, value); }
    public IBrush AvrFixesBrush { get => _avrFixesBrush; private set => SetProperty(ref _avrFixesBrush, value); }
    public string OutagesText { get => _outagesText; private set => SetProperty(ref _outagesText, value); }
    public IBrush OutagesBrush { get => _outagesBrush; private set => SetProperty(ref _outagesBrush, value); }

    public string SelfTestButtonLabel { get => _selfTestButtonLabel; private set => SetProperty(ref _selfTestButtonLabel, value); }
    public string BeeperButtonLabel { get => _beeperButtonLabel; private set => SetProperty(ref _beeperButtonLabel, value); }
    public IBrush BeeperButtonForeground { get => _beeperButtonForeground; private set => SetProperty(ref _beeperButtonForeground, value); }

    public bool CanRunSelfTest
    {
        get => _canRunSelfTest;
        private set
        {
            if (SetProperty(ref _canRunSelfTest, value))
            {
                SelfTestCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public IBrush Tab5DaysBg { get => _tab5DaysBg; private set => SetProperty(ref _tab5DaysBg, value); }
    public IBrush TabMonthBg { get => _tabMonthBg; private set => SetProperty(ref _tabMonthBg, value); }
    public IBrush TabOutagesBg { get => _tabOutagesBg; private set => SetProperty(ref _tabOutagesBg, value); }
    public IBrush Tab5DaysFg { get => _tab5DaysFg; private set => SetProperty(ref _tab5DaysFg, value); }
    public IBrush TabMonthFg { get => _tabMonthFg; private set => SetProperty(ref _tabMonthFg, value); }
    public IBrush TabOutagesFg { get => _tabOutagesFg; private set => SetProperty(ref _tabOutagesFg, value); }

    public event Action? PlotDataUpdated;

    public void RefreshFromProvider()
    {
        _layoutState = PopoverPresentationBuilder.Build(
            _provider.CurrentTelemetry,
            _provider.CurrentHistory,
            _activeTab,
            _themeMode,
            _demoDate);
        ApplyLayoutState(_layoutState);
        PlotDataUpdated?.Invoke();
    }

    public void SetActiveTab(HistoryViewTab tab)
    {
        if (_activeTab != tab)
        {
            _activeTab = tab;
            OnPropertyChanged(nameof(ActiveTab));
            OnPropertyChanged(nameof(IsFiveDaysVisible));
            OnPropertyChanged(nameof(IsMonthVisible));
            OnPropertyChanged(nameof(IsOutagesVisible));
            OnPropertyChanged(nameof(HasPeriodKpis));
        }

        RefreshFromProvider();
    }

    public void ToggleTheme()
    {
        _themeMode = _themeMode == PocThemeMode.Dark ? PocThemeMode.Light : PocThemeMode.Dark;
        _onThemeChanged(_themeMode);
        RefreshFromProvider();
    }

    public void TriggerSelfTest()
    {
        _provider.TriggerSelfTest();
        RefreshFromProvider();
        _onStateMutated?.Invoke();
    }

    public void ToggleBeeper()
    {
        _provider.ToggleBeeper();
        RefreshFromProvider();
        _onStateMutated?.Invoke();
    }

    private void ApplyLayoutState(PopoverLayoutState state)
    {
        ThemeBrushCache brushes = ThemeBrushCache.ForMode(state.ThemeMode);

        Title = state.Header.Title;
        BankSubtitle = state.Header.BankSubtitle;
        StatusLabel = state.Header.StatusLabel;
        ChipBackgroundBrush = ThemeBrushCache.GetBrush(state.Header.ChipBackgroundHex);
        ChipForegroundBrush = ThemeBrushCache.GetBrush(state.Header.ChipForegroundHex);
        ThemeToggleText = state.ThemeMode == PocThemeMode.Dark ? "Light" : "Dark";

        IBrush gridAccent = brushes.ResolveGridStateBrush(state.Header.State);
        GridStateBrush = gridAccent;
        InputVoltageText = state.Grid.InputVoltageText;
        OutputVoltageText = state.Grid.OutputVoltageText;
        FrequencyText = state.Grid.FrequencyText;
        RegulationModeText = state.Grid.RegulationModeText;
        AcRangeText = state.Grid.AcRangeText;
        EventsText = state.Grid.EventsText;
        EventsBrush = brushes.ResolveSeverityBrush(state.Grid.EventsSeverity);

        BatteryVoltageText = state.Battery.BatteryVoltageText;
        RuntimeText = state.Battery.RuntimeText;
        BatteryPercentageText = state.Battery.BatteryPercentageText;
        ChargeStageText = state.Battery.ChargeStageText;
        ChargeStageBrush = brushes.ResolveSeverityBrush(state.Battery.ChargeStageSeverity);
        Cell1Text = state.Battery.Cell1Text;
        Cell2Text = state.Battery.Cell2Text;
        BatteryFooterText = string.Create(
            CultureInfo.InvariantCulture,
            $"{state.Battery.BankEnergyWhText} · {state.Load.LoadPercentageText} {PocCopyTokens.LoadCapacitySuffix}");

        LoadPercentageText = state.Load.LoadPercentageText;
        ActiveLoadCeilingText = state.Load.ActiveLoadCeilingText;
        LoadBarFillWidth = Math.Round(LoadBarTrackWidth * Math.Clamp(state.Load.LoadPercentage, 0, 100) / 100.0, 1);
        LoadSeverityBrush = brushes.ResolveSeverityBrush(state.Load.LoadSeverity);
        FreeWattsText = state.Load.FreeWattsText;
        FreeWattsBrush = brushes.ResolveSeverityBrush(state.Load.FreeWattsSeverity);
        SessionMaxWattsText = state.Load.SessionMaxWattsText;
        SessionMaxBrush = brushes.ResolveSeverityBrush(state.Load.SessionMaxSeverity);
        TodayUsageText = state.Load.TodayUsageText;
        TodayUsageBrush = brushes.ResolveSeverityBrush(state.Load.TodayUsageSeverity);

        Tab5DaysBg = _activeTab == HistoryViewTab.FiveDays ? brushes.TabActiveBgBrush : brushes.TabInactiveBgBrush;
        TabMonthBg = _activeTab == HistoryViewTab.Month ? brushes.TabActiveBgBrush : brushes.TabInactiveBgBrush;
        TabOutagesBg = _activeTab == HistoryViewTab.OutageDays ? brushes.TabActiveBgBrush : brushes.TabInactiveBgBrush;
        Tab5DaysFg = _activeTab == HistoryViewTab.FiveDays ? brushes.TextBrush : brushes.TextMutedBrush;
        TabMonthFg = _activeTab == HistoryViewTab.Month ? brushes.TextBrush : brushes.TextMutedBrush;
        TabOutagesFg = _activeTab == HistoryViewTab.OutageDays ? brushes.TextBrush : brushes.TextMutedBrush;

        FiveDaySlotItems.Clear();
        for (int i = 0; i < state.FiveDayBars.Count; i++)
        {
            FiveDayBarSlotState slot = state.FiveDayBars[i];
            IBrush valBrush = slot.IsPcOff
                ? brushes.TextMutedBrush
                : brushes.ResolveSeverityBrush(slot.Severity);
            FiveDaySlotItems.Add(new FiveDaySlotItem(
                DayLabel: slot.DayLabel,
                ValueLabel: slot.ValueLabel,
                IsPcOff: slot.IsPcOff,
                TooltipText: slot.TooltipText,
                ValueBrush: valBrush,
                PcOffStrokeBrush: brushes.PcOffStrokeBrush,
                PcOffFillBrush: brushes.PcOffFillBrush));
        }

        MonthRows = state.MonthRows;
        MonthFirstColumn = state.MonthCells.Count > 0 ? state.MonthCells[0].Column : 0;
        MonthDayItems.Clear();
        for (int i = 0; i < state.MonthCells.Count; i++)
        {
            MonthCalendarCellState cell = state.MonthCells[i];
            (IBrush cellBg, IBrush cellBorder) = cell.IsPcOff
                ? (brushes.CalendarOffFillBrush, brushes.CalendarOffStrokeBrush)
                : brushes.ResolveCalendarCellBrushes(cell.Severity);

            MonthDayItems.Add(new MonthDayCellItem(
                DayText: cell.Day.ToString(CultureInfo.InvariantCulture),
                TooltipText: cell.TooltipText,
                IsPcOff: cell.IsPcOff,
                HasOutage: cell.OutageCount > 0,
                CellBackgroundBrush: cellBg,
                CellBorderBrush: cellBorder,
                DayForegroundBrush: cell.IsPcOff ? brushes.TextMutedBrush : brushes.TextBrush,
                OutageDotBrush: brushes.DangerBrush));
        }

        OutageItems.Clear();
        for (int i = 0; i < state.OutageRows.Count; i++)
        {
            OutageRowState row = state.OutageRows[i];
            OutageItems.Add(new OutageRowItem(
                TitleText: row.TitleText,
                DetailText: row.DetailText,
                TitleBrush: brushes.ResolveSeverityBrush(row.Severity),
                ShowDivider: i < state.OutageRows.Count - 1));
        }
        OnPropertyChanged(nameof(HasNoOutages));

        if (state.PeriodKpis is HistoryPeriodKpiState kpis)
        {
            TotalKwhText = kpis.TotalKwhText;
            TotalKwhBrush = brushes.ResolveSeverityBrush(kpis.TotalKwhSeverity);
            AvgPerDayText = kpis.AvgPerDayText;
            AvgPerDayBrush = brushes.ResolveSeverityBrush(kpis.AvgPerDaySeverity);
            AvrFixesText = kpis.AvrFixesText;
            AvrFixesBrush = brushes.ResolveSeverityBrush(kpis.AvrFixesSeverity);
            OutagesText = kpis.OutagesText;
            OutagesBrush = brushes.ResolveSeverityBrush(kpis.OutagesSeverity);
        }

        SelfTestButtonLabel = state.ActionDock.SelfTestButtonLabel;
        BeeperButtonLabel = state.ActionDock.BeeperButtonLabel;
        CanRunSelfTest = !state.ActionDock.IsTestInProgress;
        BeeperButtonForeground = state.ActionDock.IsBeeperMuted ? brushes.TextMutedBrush : brushes.OkBrush;
    }
}

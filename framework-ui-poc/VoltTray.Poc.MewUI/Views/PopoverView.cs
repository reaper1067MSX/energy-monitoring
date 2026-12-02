using Aprillz.MewUI;
using Aprillz.MewUI.Controls;
using VoltTray.Poc.MewUI.Charts;
using VoltTray.Poc.Shared.Presentation;
using VoltTray.Poc.Shared.Simulation;
using VoltTray.Poc.Shared.Telemetry;
using VoltTray.Poc.Shared.Tokens;

namespace VoltTray.Poc.MewUI.Views;

internal sealed class PopoverView
{
    private readonly SimulatedTelemetryProvider _provider;
    private readonly DateOnly? _demoDate;
    private readonly IFiveDayChartFactory _chartFactory;
    private readonly List<Border> _monthTooltipTargets = new(35);

    private readonly Window _window;
    private readonly Border _rootBorder;
    private readonly Label _titleLabel;
    private readonly Border _statusChip;
    private readonly Label _statusLabel;
    private readonly Button _themeButton;

    private readonly Border _gridCard;
    private readonly Label _inputAcValue;
    private readonly Label _outputValue;
    private readonly Label _modeValue;
    private readonly Label _acRangeValue;
    private readonly Label _eventsValue;

    private readonly Border _batteryCard;
    private readonly Label _runtimeValue;
    private readonly Label _capacityValue;
    private readonly Label _stageValue;
    private readonly Label _cellsValue;

    private readonly Border _loadCard;
    private readonly Label _loadWattsValue;
    private readonly Label _loadFreeValue;
    private readonly Label _loadMaxValue;
    private readonly Label _loadTodayValue;

    private readonly Border _historyCard;
    private readonly Button _tab5Days;
    private readonly Button _tabMonth;
    private readonly Button _tabOutages;
    private readonly FiveDayChartHandle _fiveDayChart;
    private readonly Border _fiveDayChartContainer;
    private readonly UniformGrid _monthGrid;
    private readonly StackPanel _outageListPanel;
    private readonly Label _kpiTotalKwh;
    private readonly Label _kpiAvgDay;
    private readonly Label _kpiAvrFixes;
    private readonly Label _kpiOutages;

    private readonly Button _testButton;
    private readonly Button _muteButton;

    private HistoryViewTab _activeTab = HistoryViewTab.FiveDays;
    private PocThemeMode _themeMode = PocThemeMode.Dark;

    public PopoverView(
        SimulatedTelemetryProvider provider,
        DateOnly? demoDate,
        IFiveDayChartFactory chartFactory)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _demoDate = demoDate;
        _chartFactory = chartFactory ?? throw new ArgumentNullException(nameof(chartFactory));

        _titleLabel = new Label().Text(PocCopyTokens.AppTitle).FontSize(15).Bold();
        _statusLabel = new Label().FontSize(11).Bold();
        _statusChip = new Border()
            .CornerRadius(PocLayoutTokens.ChipRadius)
            .Padding(8, 3)
            .Child(_statusLabel);
        _themeButton = new Button()
            .Content("Theme")
            .OnClick(ToggleTheme);

        _inputAcValue = new Label().FontSize(22).Bold();
        _outputValue = new Label().FontSize(12);
        _modeValue = new Label().FontSize(12);
        _acRangeValue = new Label().FontSize(11);
        _eventsValue = new Label().FontSize(11);

        _gridCard = new Border()
            .CornerRadius(PocLayoutTokens.CardRadius)
            .BorderThickness(1)
            .Padding(PocLayoutTokens.SubCardPadding)
            .Child(
                new StackPanel()
                    .Spacing(6)
                    .Children(
                        new Label().Text(PocCopyTokens.GridSectionTitle).FontSize(12).Bold(),
                        new Label().Text(PocCopyTokens.InputAcMicroLabel).FontSize(10),
                        _inputAcValue,
                        _outputValue,
                        _modeValue,
                        _acRangeValue.ToolTip(PocCopyTokens.TipAcRange),
                        _eventsValue.ToolTip(PocCopyTokens.TipEvents)));

        _runtimeValue = new Label().FontSize(22).Bold().ToolTip(PocCopyTokens.TipPeukertRuntime);
        _capacityValue = new Label().FontSize(12);
        _stageValue = new Label().FontSize(12).ToolTip(PocCopyTokens.TipStage);
        _cellsValue = new Label().FontSize(11).ToolTip(PocCopyTokens.TipHealthRint);

        _batteryCard = new Border()
            .CornerRadius(PocLayoutTokens.CardRadius)
            .BorderThickness(1)
            .Padding(PocLayoutTokens.SubCardPadding)
            .Child(
                new StackPanel()
                    .Spacing(6)
                    .Children(
                        new Label().Text(PocCopyTokens.BatterySectionTitle).FontSize(12).Bold(),
                        new Label().Text(PocCopyTokens.RuntimeMicroLabel).FontSize(10),
                        _runtimeValue,
                        _capacityValue,
                        _stageValue,
                        _cellsValue));

        _loadWattsValue = new Label().FontSize(16).Bold();
        _loadFreeValue = new Label().FontSize(12).ToolTip(PocCopyTokens.TipFree);
        _loadMaxValue = new Label().FontSize(12).ToolTip(PocCopyTokens.TipSessionMax);
        _loadTodayValue = new Label().FontSize(12).ToolTip(PocCopyTokens.TipToday);

        _loadCard = new Border()
            .CornerRadius(PocLayoutTokens.CardRadius)
            .BorderThickness(1)
            .Padding(PocLayoutTokens.LoadBandPadding)
            .Child(
                new StackPanel()
                    .Spacing(8)
                    .Children(
                        new StackPanel()
                            .Horizontal()
                            .Spacing(8)
                            .Children(
                                new Label().Text(PocCopyTokens.ActiveLoadSectionTitle).FontSize(12).Bold(),
                                _loadWattsValue),
                        new UniformGrid()
                            .Columns(3)
                            .Rows(1)
                            .Spacing(8)
                            .Children(_loadFreeValue, _loadMaxValue, _loadTodayValue)));

        _tab5Days = new Button()
            .Content(PocCopyTokens.HistoryTab5DaysLabel)
            .OnClick(() => SetActiveTab(HistoryViewTab.FiveDays));
        _tabMonth = new Button()
            .Content(PocCopyTokens.HistoryTabMonthLabel)
            .OnClick(() => SetActiveTab(HistoryViewTab.Month));
        _tabOutages = new Button()
            .Content(PocCopyTokens.HistoryTabOutagesLabel)
            .OnClick(() => SetActiveTab(HistoryViewTab.OutageDays));

        _fiveDayChart = _chartFactory.Create();
        _fiveDayChartContainer = new Border()
            .Child(_fiveDayChart.View)
            .ToolTip(PocCopyTokens.TipDailyEnergy);

        _monthGrid = new UniformGrid()
            .Columns(PocLayoutTokens.HistoryCalendarCols)
            .Rows(PocLayoutTokens.HistoryCalendarRowsDefault)
            .Spacing(4);
        _monthGrid.IsVisible = false;

        _outageListPanel = new StackPanel().Spacing(6);
        _outageListPanel.IsVisible = false;

        _kpiTotalKwh = new Label().FontSize(11).Bold().ToolTip(PocCopyTokens.TipTotalKwh);
        _kpiAvgDay = new Label().FontSize(11).Bold().ToolTip(PocCopyTokens.TipAvgPerDay);
        _kpiAvrFixes = new Label().FontSize(11).Bold().ToolTip(PocCopyTokens.TipAvrFixes);
        _kpiOutages = new Label().FontSize(11).Bold().ToolTip(PocCopyTokens.TipOutages);

        _historyCard = new Border()
            .CornerRadius(PocLayoutTokens.CardRadius)
            .BorderThickness(1)
            .Padding(PocLayoutTokens.HistoryCardPadding)
            .Child(
                new StackPanel()
                    .Spacing(8)
                    .Children(
                        new StackPanel()
                            .Horizontal()
                            .Spacing(6)
                            .Children(
                                new Label().Text(PocCopyTokens.HistorySectionTitle).FontSize(12).Bold(),
                                _tab5Days,
                                _tabMonth,
                                _tabOutages),
                        _fiveDayChartContainer,
                        _monthGrid,
                        _outageListPanel,
                        new UniformGrid()
                            .Columns(PocLayoutTokens.HistoryKpiColumns)
                            .Rows(1)
                            .Spacing(6)
                            .Children(_kpiTotalKwh, _kpiAvgDay, _kpiAvrFixes, _kpiOutages)));

        _testButton = new Button()
            .Content(PocCopyTokens.BatteryTestLabel)
            .Height(PocLayoutTokens.ButtonHeight)
            .OnClick(() =>
            {
                _provider.TriggerSelfTest();
                Refresh();
            });

        _muteButton = new Button()
            .Content(PocCopyTokens.MuteAlarmLabel)
            .Height(PocLayoutTokens.ButtonHeight)
            .OnClick(() =>
            {
                _provider.ToggleBeeper();
                Refresh();
            });

        _rootBorder = new Border()
            .CornerRadius(PocLayoutTokens.FrameRadius)
            .BorderThickness(1)
            .Padding(PocLayoutTokens.OuterMargin)
            .Child(
                new StackPanel()
                    .Spacing(PocLayoutTokens.SectionGap)
                    .Children(
                        new StackPanel()
                            .Horizontal()
                            .Spacing(8)
                            .Children(_titleLabel, _statusChip, _themeButton),
                        new UniformGrid()
                            .Columns(2)
                            .Rows(1)
                            .Spacing(PocLayoutTokens.ColumnGap)
                            .Children(_gridCard, _batteryCard),
                        _loadCard,
                        _historyCard,
                        new UniformGrid()
                            .Columns(2)
                            .Rows(1)
                            .Spacing(PocLayoutTokens.ColumnGap)
                            .Children(_testButton, _muteButton)));

        _window = new Window()
            .Title(PocCopyTokens.AppTitle)
            .Fixed(PocLayoutTokens.PopoverWidth, PocLayoutTokens.PopoverCardHeight)
            .Content(_rootBorder);

        Refresh();
    }

    public Window Window => _window;
    public PocThemeMode ThemeMode => _themeMode;
    public HistoryViewTab ActiveTab => _activeTab;

    public void Show()
    {
        Refresh();
        _window.Show();
    }

    public void Hide()
    {
        _window.Hide();
    }

    public void Close()
    {
        _window.Close();
    }

    public void SetActiveTab(HistoryViewTab tab)
    {
        _activeTab = tab;
        Refresh();
    }

    public void ToggleTheme()
    {
        _themeMode = _themeMode == PocThemeMode.Dark ? PocThemeMode.Light : PocThemeMode.Dark;
        Refresh();
    }

    public IReadOnlyList<Border> GetMonthDayTooltipTargets(int maxCount)
    {
        if (_monthTooltipTargets.Count <= maxCount)
        {
            return _monthTooltipTargets.ToArray();
        }

        return _monthTooltipTargets.Take(maxCount).ToArray();
    }

    public void Refresh()
    {
        PopoverLayoutState state = PopoverPresentationBuilder.Build(
            _provider.CurrentTelemetry,
            _provider.CurrentHistory,
            _activeTab,
            _themeMode,
            _demoDate);

        PocThemePalette palette = state.Palette;
        ApplyPalette(palette);

        _statusLabel.Text(state.Header.StatusLabel);
        _themeButton.Content(_themeMode == PocThemeMode.Dark ? "Light" : "Dark");

        _inputAcValue.Text(state.Grid.InputVoltageText);
        _outputValue.Text($"{PocCopyTokens.OutputLabel}: {state.Grid.OutputVoltageText}");
        _modeValue.Text($"{PocCopyTokens.ModeLabel}: {state.Grid.RegulationModeText}");
        _acRangeValue.Text($"{PocCopyTokens.AcRangeLabel}: {state.Grid.AcRangeText}");
        _eventsValue.Text($"{PocCopyTokens.EventsLabel}: {state.Grid.EventsText}");

        _runtimeValue.Text(state.Battery.RuntimeText);
        _capacityValue.Text($"{PocCopyTokens.CapacityLabel}: {state.Battery.BatteryPercentageText}");
        _stageValue.Text($"{PocCopyTokens.StageLabel}: {state.Battery.ChargeStageText}");
        _cellsValue.Text($"{state.Battery.Cell1Text} · {state.Battery.Cell2Text}");

        _loadWattsValue.Text($"{state.Load.ActiveLoadWattsText} {PocCopyTokens.LoadOfSeparator} {state.Load.ActiveLoadCeilingText}");
        _loadFreeValue.Text($"{PocCopyTokens.FreeKpiLabel}: {state.Load.FreeWattsText}");
        _loadMaxValue.Text($"{PocCopyTokens.SessionMaxKpiLabel}: {state.Load.SessionMaxWattsText}");
        _loadTodayValue.Text($"{PocCopyTokens.TodayKpiLabel}: {state.Load.TodayUsageText}");

        _fiveDayChartContainer.IsVisible = _activeTab == HistoryViewTab.FiveDays;
        _monthGrid.IsVisible = _activeTab == HistoryViewTab.Month;
        _outageListPanel.IsVisible = _activeTab == HistoryViewTab.OutageDays;

        if (_activeTab == HistoryViewTab.FiveDays)
        {
            _fiveDayChart.Update(state.FiveDayBars, palette);
        }
        else if (_activeTab == HistoryViewTab.Month)
        {
            RebuildMonthCalendar(state, palette);
        }
        else
        {
            RebuildOutages(state, palette);
        }

        if (state.PeriodKpis is HistoryPeriodKpiState kpis)
        {
            _kpiTotalKwh.Text($"{PocCopyTokens.TotalKwhKpiLabel}: {kpis.TotalKwhText}");
            _kpiAvgDay.Text($"{PocCopyTokens.AvgPerDayKpiLabel}: {kpis.AvgPerDayText}");
            _kpiAvrFixes.Text($"{PocCopyTokens.AvrFixesKpiLabel}: {kpis.AvrFixesText}");
            _kpiOutages.Text($"{PocCopyTokens.OutagesKpiLabel}: {kpis.OutagesText}");
        }

        _testButton.Content(state.ActionDock.SelfTestButtonLabel);
        _muteButton.Content(state.ActionDock.BeeperButtonLabel);
    }

    private void RebuildMonthCalendar(PopoverLayoutState state, PocThemePalette palette)
    {
        _monthGrid.Rows = state.MonthRows;
        _monthGrid.Clear();
        _monthTooltipTargets.Clear();

        Color bgInset = Color.FromHex(palette.Surface);
        Color borderColor = Color.FromHex(palette.Border);
        Color textColor = Color.FromHex(palette.Text);
        Color mutedColor = Color.FromHex(palette.TextMuted);

        foreach (MonthCalendarCellState cell in state.MonthCells)
        {
            var label = new Label()
                .Text(cell.Day > 0 ? cell.Day.ToString() : string.Empty)
                .FontSize(10)
                .Foreground(cell.IsPcOff || cell.Day == 0 ? mutedColor : textColor);

            var tile = new Border()
                .Height(PocLayoutTokens.HistoryCalendarCellHeight)
                .CornerRadius(PocLayoutTokens.HistoryCalendarCellRadius)
                .BorderThickness(1)
                .BorderBrush(borderColor)
                .Background(bgInset)
                .Child(label);

            if (!string.IsNullOrEmpty(cell.TooltipText))
            {
                tile.ToolTip(cell.TooltipText);
                _monthTooltipTargets.Add(tile);
            }

            _monthGrid.Add(tile);
        }
    }

    private void RebuildOutages(PopoverLayoutState state, PocThemePalette palette)
    {
        _outageListPanel.Clear();
        Color textColor = Color.FromHex(palette.Text);
        Color mutedColor = Color.FromHex(palette.TextMuted);
        Color borderColor = Color.FromHex(palette.Border);

        if (state.OutageRows.Count == 0)
        {
            _outageListPanel.Add(new Label().Text(PocCopyTokens.NoOutagesRecordedLabel).FontSize(12).Bold().Foreground(textColor));
            _outageListPanel.Add(new Label().Text(PocCopyTokens.NoOutagesSubtitleLabel).FontSize(11).Foreground(mutedColor));
            return;
        }

        foreach (OutageRowState row in state.OutageRows)
        {
            var card = new Border()
                .CornerRadius(8)
                .BorderThickness(1)
                .BorderBrush(borderColor)
                .Padding(8, 6)
                .Child(
                    new StackPanel()
                        .Spacing(2)
                        .Children(
                            new Label().Text(row.TitleText).FontSize(11).Bold().Foreground(textColor),
                            new Label().Text(row.DetailText).FontSize(10).Foreground(mutedColor)));

            _outageListPanel.Add(card);
        }
    }

    private void ApplyPalette(PocThemePalette palette)
    {
        Color surface = Color.FromHex(palette.Surface);
        Color inset = Color.FromHex(palette.SurfaceInset);
        Color border = Color.FromHex(palette.Border);
        Color text = Color.FromHex(palette.Text);
        Color muted = Color.FromHex(palette.TextMuted);

        _rootBorder.Background(surface).BorderBrush(border);
        _gridCard.Background(inset).BorderBrush(border);
        _batteryCard.Background(inset).BorderBrush(border);
        _loadCard.Background(inset).BorderBrush(border);
        _historyCard.Background(inset).BorderBrush(border);

        _statusChip.Background(Color.FromHex(palette.OkChipBg));
        _statusLabel.Foreground(Color.FromHex(palette.OkChipText));

        _titleLabel.Foreground(text);
        _inputAcValue.Foreground(text);
        _outputValue.Foreground(muted);
        _modeValue.Foreground(muted);
        _acRangeValue.Foreground(muted);
        _eventsValue.Foreground(muted);
        _runtimeValue.Foreground(text);
        _capacityValue.Foreground(muted);
        _stageValue.Foreground(muted);
        _cellsValue.Foreground(muted);
        _loadWattsValue.Foreground(text);
        _loadFreeValue.Foreground(muted);
        _loadMaxValue.Foreground(muted);
        _loadTodayValue.Foreground(muted);
        _kpiTotalKwh.Foreground(text);
        _kpiAvgDay.Foreground(text);
        _kpiAvrFixes.Foreground(text);
        _kpiOutages.Foreground(text);
    }
}

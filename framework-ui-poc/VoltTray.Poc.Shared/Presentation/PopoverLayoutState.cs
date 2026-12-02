using VoltTray.Poc.Shared.Telemetry;
using VoltTray.Poc.Shared.Tokens;

namespace VoltTray.Poc.Shared.Presentation;

public sealed record PopoverLayoutState(
    PocThemeMode ThemeMode,
    PocThemePalette Palette,
    HistoryViewTab ActiveTab,
    PopoverHeaderState Header,
    PopoverGridState Grid,
    PopoverBatteryState Battery,
    PopoverLoadState Load,
    IReadOnlyList<FiveDayBarSlotState> FiveDayBars,
    IReadOnlyList<MonthCalendarCellState> MonthCells,
    int MonthRows,
    IReadOnlyList<OutageRowState> OutageRows,
    HistoryPeriodKpiState? PeriodKpis,
    PopoverActionDockState ActionDock,
    string TrayTooltipText);

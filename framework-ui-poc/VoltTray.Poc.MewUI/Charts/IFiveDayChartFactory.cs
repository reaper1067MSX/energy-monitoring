using Aprillz.MewUI.Controls;
using VoltTray.Poc.Shared.Presentation;
using VoltTray.Poc.Shared.Tokens;

namespace VoltTray.Poc.MewUI.Charts;

internal sealed record FiveDayChartHandle(
    UIElement View,
    Action<IReadOnlyList<FiveDayBarSlotState>, PocThemePalette> Update);

internal interface IFiveDayChartFactory
{
    FiveDayChartHandle Create();
}

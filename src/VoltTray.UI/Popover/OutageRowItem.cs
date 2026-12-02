using Avalonia.Media;

namespace VoltTray.UI.Popover;

internal sealed record OutageRowItem(
    string TitleText,
    string DetailText,
    IBrush TitleBrush,
    bool ShowDivider);

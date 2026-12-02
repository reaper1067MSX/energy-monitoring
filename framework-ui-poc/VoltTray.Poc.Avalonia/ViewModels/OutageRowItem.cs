using Avalonia.Media;

namespace VoltTray.Poc.Avalonia.ViewModels;

public sealed record OutageRowItem(
    string TitleText,
    string DetailText,
    IBrush TitleBrush,
    bool ShowDivider);

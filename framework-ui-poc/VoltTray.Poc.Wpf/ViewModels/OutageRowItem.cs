using System.Windows;
using System.Windows.Media;

namespace VoltTray.Poc.Wpf.ViewModels;

internal sealed class OutageRowItem
{
    public required string TitleText { get; init; }
    public required string DetailText { get; init; }
    public required Brush TitleBrush { get; init; }
    public required Visibility DividerVisibility { get; init; }
}

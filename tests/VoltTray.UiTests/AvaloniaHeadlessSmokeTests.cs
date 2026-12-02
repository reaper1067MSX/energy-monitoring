using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using VoltTray.Core.Telemetry;
using VoltTray.UI.Models;
using VoltTray.UI.Tokens;

namespace VoltTray.UiTests;

public class AvaloniaHeadlessSmokeTests
{
    [AvaloniaFact]
    public void HeadlessWindow_AppliesReconciledDesignTokensWidthAndThemeColor()
    {
        var window = new Window
        {
            Width = DesignTokens.Sizes.PopoverWidth,
            Height = DesignTokens.Sizes.PopoverCardHeight,
            Title = LocalizationConstants.CardDefaultTitle
        };

        window.Show();

        Assert.Equal(372, window.Width);
        Assert.Equal(708, window.Height);
        Assert.Equal("VoltTray UPS", window.Title);
        Assert.Equal("#FFB84D", DesignTokens.GetTrayStateColor(UpsOperationalState.Paused, isLightTaskbar: false));
        Assert.Equal("#2B2B2B", DesignTokens.GetPalette(UITheme.Dark).Surface);

        window.Close();
    }
}

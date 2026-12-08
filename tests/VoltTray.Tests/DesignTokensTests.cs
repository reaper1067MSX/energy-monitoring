using VoltTray.Core.Telemetry;
using VoltTray.UI.Models;
using VoltTray.UI.Tokens;

namespace VoltTray.Tests;

public class DesignTokensTests
{
    [Theory]
    [InlineData(UpsOperationalState.LineNormal, false, "#4EC49A")]
    [InlineData(UpsOperationalState.OnBattery, false, "#E5B352")]
    [InlineData(UpsOperationalState.BatteryLow, false, "#B8424F")]
    [InlineData(UpsOperationalState.ChargingAvr, false, "#E5B352")]
    [InlineData(UpsOperationalState.Fault, false, "#D96B78")]
    [InlineData(UpsOperationalState.Paused, false, "#9CA3AF")]
    [InlineData(UpsOperationalState.CommunicationsLost, false, "#9CA3AF")]
    [InlineData(UpsOperationalState.LineNormal, true, "#156E52")]
    [InlineData(UpsOperationalState.OnBattery, true, "#9A5B13")]
    [InlineData(UpsOperationalState.BatteryLow, true, "#A83242")]
    [InlineData(UpsOperationalState.ChargingAvr, true, "#9A5B13")]
    [InlineData(UpsOperationalState.Fault, true, "#A83242")]
    [InlineData(UpsOperationalState.Paused, true, "#6B7280")]
    [InlineData(UpsOperationalState.CommunicationsLost, true, "#6B7280")]
    public void TrayStateColors_ResolveCorrectlyForTaskbarThemes(UpsOperationalState state, bool lightTaskbar, string expectedHex)
    {
        string actualHex = DesignTokens.GetTrayStateColor(state, lightTaskbar);
        Assert.Equal(expectedHex, actualHex);
    }

    [Fact]
    public void AllDefinedColorPairs_MeetWcag21AaContrastRatio()
    {
        var dark = DesignTokens.GetPalette(UITheme.Dark);
        var light = DesignTokens.GetPalette(UITheme.Light);

        var textColorPairs = new (string Name, string Foreground, string Background)[]
        {
            // Dark theme pairs
            ("Dark: Text on Surface", dark.Text, dark.Surface),
            ("Dark: TextMuted on Surface", dark.TextMuted, dark.Surface),
            ("Dark: OnAccent on Accent", dark.OnAccent, dark.Accent),
            ("Dark: Danger on Surface", dark.Danger, dark.Surface),
            ("Dark: Warning on Surface", dark.Warning, dark.Surface),
            ("Dark: OnWarning on Warning", dark.OnWarning, dark.Warning),
            ("Dark: Ok on Surface", dark.Ok, dark.Surface),
            ("Dark: OkChipText on OkChipBg", dark.OkChipText, dark.OkChipBg),

            // Light theme pairs
            ("Light: Text on Surface", light.Text, light.Surface),
            ("Light: TextMuted on Surface", light.TextMuted, light.Surface),
            ("Light: OnAccent on Accent", light.OnAccent, light.Accent),
            ("Light: Danger on Surface", light.Danger, light.Surface),
            ("Light: Warning on Surface", light.Warning, light.Surface),
            ("Light: OnWarning on Warning", light.OnWarning, light.Warning),
            ("Light: Ok on Surface", light.Ok, light.Surface),
            ("Light: OkChipText on OkChipBg", light.OkChipText, light.OkChipBg),
        };

        var trayGraphicalPairs = new (string Name, string Foreground, string Background)[]
        {
            // Tray state dark taskbar pairs (WCAG 1.4.11 non-text graphical >= 3.0:1)
            ("TrayDark: Online on Taskbar", DesignTokens.GetTrayStateColor(UpsOperationalState.LineNormal, false), dark.Taskbar),
            ("TrayDark: OnBattery on Taskbar", DesignTokens.GetTrayStateColor(UpsOperationalState.OnBattery, false), dark.Taskbar),
            ("TrayDark: Avr on Taskbar", DesignTokens.GetTrayStateColor(UpsOperationalState.ChargingAvr, false), dark.Taskbar),
            ("TrayDark: Fault on Taskbar", DesignTokens.GetTrayStateColor(UpsOperationalState.Fault, false), dark.Taskbar),
            ("TrayDark: Paused on Taskbar", DesignTokens.GetTrayStateColor(UpsOperationalState.Paused, false), dark.Taskbar),
            ("TrayDark: NoComm on Taskbar", DesignTokens.GetTrayStateColor(UpsOperationalState.CommunicationsLost, false), dark.Taskbar),

            // Tray state light taskbar pairs
            ("TrayLight: Online on Taskbar", DesignTokens.GetTrayStateColor(UpsOperationalState.LineNormal, true), light.Taskbar),
            ("TrayLight: OnBattery on Taskbar", DesignTokens.GetTrayStateColor(UpsOperationalState.OnBattery, true), light.Taskbar),
            ("TrayLight: Avr on Taskbar", DesignTokens.GetTrayStateColor(UpsOperationalState.ChargingAvr, true), light.Taskbar),
            ("TrayLight: Fault on Taskbar", DesignTokens.GetTrayStateColor(UpsOperationalState.Fault, true), light.Taskbar),
            ("TrayLight: Paused on Taskbar", DesignTokens.GetTrayStateColor(UpsOperationalState.Paused, true), light.Taskbar),
            ("TrayLight: NoComm on Taskbar", DesignTokens.GetTrayStateColor(UpsOperationalState.CommunicationsLost, true), light.Taskbar),
        };

        Assert.Equal(28, textColorPairs.Length + trayGraphicalPairs.Length);

        foreach (var (name, fg, bg) in textColorPairs)
        {
            double ratio = DesignTokens.CalculateContrastRatio(fg, bg);
            Assert.True(ratio >= 4.5, $"Pair '{name}' ({fg} on {bg}) failed WCAG 2.1 AA with ratio {ratio:F2}:1 (expected >= 4.5:1)");
        }

        foreach (var (name, fg, bg) in trayGraphicalPairs)
        {
            double ratio = DesignTokens.CalculateContrastRatio(fg, bg);
            Assert.True(ratio >= 3.0, $"Graphical pair '{name}' ({fg} on {bg}) failed WCAG 2.1 1.4.11 with ratio {ratio:F2}:1 (expected >= 3.0:1)");
        }
    }
}

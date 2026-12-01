using VoltTray.Core.Telemetry;

namespace VoltTray.UI.Tokens.Themes;

public static class DarkThemeTokens
{
    public const string DefaultTrayColor = "#9AA0A6";

    public static readonly ThemePalette Palette = new(
        Surface: "#1B1D24",
        SurfaceInset: "#262933",
        Border: "#323644",
        BorderStrong: "#434859",
        Text: "#F4F4F5",
        TextMuted: "#A1A1AA",
        Accent: "#38BDF8",
        OnAccent: "#082F49",
        ButtonSecondary: "#252832",
        Hover: "#303442",
        Danger: "#FB7185",
        Warning: "#FBBF24",
        OnWarning: "#1A1200",
        Ok: "#34D399",
        OkChipBg: "#123026",
        OkChipText: "#34D399",
        ToggleKnobOn: "#141414",
        Taskbar: "#1C1C1C",
        Icon: "#F4F4F5");

    public static readonly IReadOnlyDictionary<UpsOperationalState, string> TrayStateColors =
        new Dictionary<UpsOperationalState, string>
        {
            [UpsOperationalState.LineNormal] = "#6CCB5F",
            [UpsOperationalState.OnBattery] = "#FFB84D",
            [UpsOperationalState.BatteryLow] = "#FFB84D",
            [UpsOperationalState.ChargingAvr] = "#7CC4FF",
            [UpsOperationalState.Fault] = "#FF7B72"
        };
}

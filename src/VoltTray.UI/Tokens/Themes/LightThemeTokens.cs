using VoltTray.Core.Telemetry;

namespace VoltTray.UI.Tokens.Themes;

public static class LightThemeTokens
{
    public const string DefaultTrayColor = "#6B7280";

    public static readonly ThemePalette Palette = new(
        Surface: "#F8FAFC",
        SurfaceInset: "#FFFFFF",
        Border: "#DCE2EC",
        BorderStrong: "#DCE2EC",
        Text: "#18181B",
        TextMuted: "#52525B",
        Accent: "#0F5E8C",
        OnAccent: "#FFFFFF",
        ButtonSecondary: "#FFFFFF",
        Hover: "#F1F5F9",
        Danger: "#A83242",
        Warning: "#9A5B13",
        OnWarning: "#FFFFFF",
        Ok: "#156E52",
        OkChipBg: "#EAF4F0",
        OkChipText: "#156E52",
        ToggleKnobOn: "#FFFFFF",
        Taskbar: "#F3F3F3",
        Icon: "#18181B",
        SurfaceSubtle: "#F1F5F9",
        BorderSubtle: "#E6EBF2",
        AccentTint: "#EBF4FA",
        WarningTint: "#FBF3E6",
        DangerSolid: "#A83242",
        OnDangerSolid: "#FFFFFF",
        DangerTint: "#F9ECEE",
        OnOk: "#FFFFFF",
        OnDanger: "#FFFFFF");

    public static readonly IReadOnlyDictionary<UpsOperationalState, string> TrayStateColors =
        new Dictionary<UpsOperationalState, string>
        {
            [UpsOperationalState.LineNormal] = "#156E52",
            [UpsOperationalState.OnBattery] = "#9A5B13",
            [UpsOperationalState.BatteryLow] = "#A83242",
            [UpsOperationalState.ChargingAvr] = "#9A5B13",
            [UpsOperationalState.Fault] = "#A83242",
            [UpsOperationalState.Paused] = "#6B7280"
        };
}

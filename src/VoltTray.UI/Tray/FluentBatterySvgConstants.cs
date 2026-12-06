namespace VoltTray.UI.Tray;

internal static class FluentBatterySvgConstants
{
    public const int ViewBoxWidth = 28;
    public const int ViewBoxHeight = 16;

    public const double MaxFillBarWidth = 17.6;
    public const double MinFillBarWidth = 1.8;
    public const double MinHighlightWidth = 0.8;
    public const double HighlightInset = 0.8;

    public const float ShellX = 1.5f;
    public const float ShellY = 2.2f;
    public const float ShellWidth = 22f;
    public const float ShellHeight = 11.6f;
    public const float ShellRadius = 2.8f;
    public const float ShellStrokeWidth = 1.5f;

    public const float CapX = 25.6f;
    public const float CapTopY = 5.6f;
    public const float CapBottomY = 10.4f;
    public const float CapStrokeWidth = 1.8f;

    public const float BarX = 3.7f;
    public const float BarY = 4.4f;
    public const float BarHeight = 7.2f;
    public const float BarRadius = 1.2f;

    public const float HighlightX = 4.1f;
    public const float HighlightY = 4.7f;
    public const float HighlightHeight = 1.1f;
    public const float HighlightRadius = 0.55f;
    public const byte HighlightAlpha = 71;

    public const string ChargingBoltPath = "M13.4 1.2L8.9 8.2H12.4L11.4 14L16.1 6.8H12.6L13.4 1.2Z";
    public const float ChargingBoltHaloWidth = 2.2f;

    public const string AvrWavePath = "M8.2 8.2C9.2 5.4 10.4 5.4 11.4 8.2C12.4 11 13.6 11 14.6 8.2C15.2 6.6 16 6.2 16.8 7";
    public const float AvrWaveHaloWidth = 3.2f;
    public const float AvrWaveStrokeWidth = 1.6f;

    public const string FaultTrianglePath = "M12.5 3.6L17.2 12.4H7.8L12.5 3.6Z";
    public const float FaultHaloWidth = 2.2f;
    public const float FaultExclaimX = 12.5f;
    public const float FaultExclaimTopY = 6.8f;
    public const float FaultExclaimBottomY = 9.4f;
    public const float FaultExclaimStrokeWidth = 1.3f;
    public const float FaultDotY = 11f;
    public const float FaultDotRadius = 0.7f;

    public const string PausedBarsPath = "M10.8 5.2V10.8M14.2 5.2V10.8";
    public const float PausedHaloWidth = 2.2f;
    public const float PausedStrokeWidth = 1.6f;

    public const string NoCommCrossPath = "M10.2 5.7L14.8 10.3M14.8 5.7L10.2 10.3";
    public const float NoCommStrokeWidth = 1.5f;

    public const string LightStrokeColor = "#18181b";
    public const string DarkStrokeColor = "#f4f4f5";
    public const string LightHaloColor = "#f3f4f6";
    public const string DarkHaloColor = "#18181b";

    public const string LightOnlineGreenColor = "#16a34a";
    public const string DarkOnlineGreenColor = "#4ade80";
    public const string LightOnlineTopColor = "#22c55e";
    public const string LightOnlineBottomColor = "#15803d";
    public const string DarkOnlineTopColor = "#86efac";
    public const string DarkOnlineBottomColor = "#22c55e";

    public const string LightOnBatteryColor = "#d97706";
    public const string DarkOnBatteryColor = "#fbbf24";
    public const string LightOnBatteryTopColor = "#f59e0b";
    public const string LightOnBatteryBottomColor = "#b45309";
    public const string DarkOnBatteryTopColor = "#fde047";
    public const string DarkOnBatteryBottomColor = "#f59e0b";

    public const string LightCriticalColor = "#dc2626";
    public const string DarkCriticalColor = "#f87171";
    public const string LightCriticalTopColor = "#ef4444";
    public const string LightCriticalBottomColor = "#b91c1c";
    public const string DarkCriticalTopColor = "#fca5a5";
    public const string DarkCriticalBottomColor = "#ef4444";

    public const string LightAvrColor = "#2563eb";
    public const string DarkAvrColor = "#60a5fa";
    public const string LightAvrTopColor = "#3b82f6";
    public const string LightAvrBottomColor = "#1d4ed8";
    public const string DarkAvrTopColor = "#93c5fd";
    public const string DarkAvrBottomColor = "#3b82f6";

    public const string LightPausedColor = "#64748b";
    public const string DarkPausedColor = "#94a3b8";
    public const string LightPausedTopColor = "#94a3b8";
    public const string LightPausedBottomColor = "#475569";
    public const string DarkPausedTopColor = "#cbd5e1";
    public const string DarkPausedBottomColor = "#64748b";

    public const string GradientDefsFormat =
        "  <defs><linearGradient id=\"bf\" x1=\"0\" y1=\"0\" x2=\"0\" y2=\"1\">" +
        "<stop offset=\"0%\" stop-color=\"{0}\" /><stop offset=\"100%\" stop-color=\"{1}\" />" +
        "</linearGradient></defs>";

    public const string ShellElementFormat =
        "  <rect x=\"1.5\" y=\"2.2\" width=\"22\" height=\"11.6\" rx=\"2.8\" stroke=\"{0}\" stroke-width=\"1.5\" fill=\"none\" />\n" +
        "  <path d=\"M25.6 5.6V10.4\" stroke=\"{0}\" stroke-width=\"1.8\" stroke-linecap=\"round\" />";

    public const string FillBarFormat =
        "  <rect x=\"3.7\" y=\"4.4\" width=\"{0}\" height=\"7.2\" rx=\"1.2\" fill=\"url(#bf)\" />";

    public const string SpecularHighlightFormat =
        "  <rect x=\"4.1\" y=\"4.7\" width=\"{0}\" height=\"1.1\" rx=\"0.55\" fill=\"#ffffff\" fill-opacity=\"0.28\" />";

    public const string OnlinePlugBadgeFormat =
        "  <g stroke=\"{1}\" stroke-width=\"2.4\" stroke-linecap=\"round\" stroke-linejoin=\"round\" fill=\"{1}\">\n" +
        "    <path d=\"M11 1.4V3.8M14 1.4V3.8\" />\n" +
        "    <path d=\"M9.6 4H15.4V6.4C15.4 7.9 14.2 9.1 12.7 9.1H12.3C10.8 9.1 9.6 7.9 9.6 6.4V4Z\" />\n" +
        "    <path d=\"M12.5 9.1V11.2\" />\n" +
        "  </g>\n" +
        "  <g stroke=\"{0}\" stroke-width=\"1.35\" stroke-linecap=\"round\" stroke-linejoin=\"round\" fill=\"{0}\">\n" +
        "    <path d=\"M11 1.4V3.8M14 1.4V3.8\" fill=\"none\" />\n" +
        "    <path d=\"M9.7 4.1H15.3V6.3C15.3 7.7 14.1 8.9 12.7 8.9H12.3C10.9 8.9 9.7 7.7 9.7 6.3V4.1Z\" stroke=\"none\" />\n" +
        "    <path d=\"M12.5 8.8V11.2\" fill=\"none\" />\n" +
        "  </g>";

    public const string ChargingBoltBadgeFormat =
        "  <path d=\"M13.4 1.2L8.9 8.2H12.4L11.4 14L16.1 6.8H12.6L13.4 1.2Z\" stroke=\"{1}\" stroke-width=\"2.2\" stroke-linejoin=\"round\" fill=\"{1}\" />\n" +
        "  <path d=\"M13.4 1.2L8.9 8.2H12.4L11.4 14L16.1 6.8H12.6L13.4 1.2Z\" fill=\"{0}\" />";

    public const string AvrWaveBadgeFormat =
        "  <path d=\"M8.2 8.2C9.2 5.4 10.4 5.4 11.4 8.2C12.4 11 13.6 11 14.6 8.2C15.2 6.6 16 6.2 16.8 7\" stroke=\"{1}\" stroke-width=\"3.2\" stroke-linecap=\"round\" fill=\"none\" />\n" +
        "  <path d=\"M8.2 8.2C9.2 5.4 10.4 5.4 11.4 8.2C12.4 11 13.6 11 14.6 8.2C15.2 6.6 16 6.2 16.8 7\" stroke=\"{0}\" stroke-width=\"1.6\" stroke-linecap=\"round\" fill=\"none\" />";

    public const string FaultTriangleBadgeFormat =
        "  <path d=\"M12.5 3.6L17.2 12.4H7.8L12.5 3.6Z\" stroke=\"{1}\" stroke-width=\"2.2\" stroke-linejoin=\"round\" fill=\"{1}\" />\n" +
        "  <path d=\"M12.5 3.6L17.2 12.4H7.8L12.5 3.6Z\" fill=\"{0}\" />\n" +
        "  <path d=\"M12.5 6.8V9.4\" stroke=\"{1}\" stroke-width=\"1.3\" stroke-linecap=\"round\" />\n" +
        "  <circle cx=\"12.5\" cy=\"11\" r=\"0.7\" fill=\"{1}\" />";

    public const string PausedBarsBadgeFormat =
        "  <g stroke=\"{1}\" stroke-width=\"2.2\" stroke-linecap=\"round\">\n" +
        "    <path d=\"M10.8 5.2V10.8M14.2 5.2V10.8\" />\n" +
        "  </g>\n" +
        "  <g stroke=\"{0}\" stroke-width=\"1.6\" stroke-linecap=\"round\">\n" +
        "    <path d=\"M10.8 5.2V10.8M14.2 5.2V10.8\" />\n" +
        "  </g>";

    public const string NoCommCrossBadgeFormat =
        "  <path d=\"M10.2 5.7L14.8 10.3M14.8 5.7L10.2 10.3\" stroke=\"{0}\" stroke-width=\"1.5\" stroke-linecap=\"round\" />";
}

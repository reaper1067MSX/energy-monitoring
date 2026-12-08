using SkiaSharp;
using VoltTray.Core.Telemetry;
using VoltTray.UI.Tray;

namespace VoltTray.UI.TaskbarPill;

/// <summary>
/// Renders the unified Stitch Fluent 2 (28x16) 8-state battery status glyph via SkiaSharp geometry.
/// </summary>
internal static class FluentBatteryCanvasRenderer
{
    public static void Draw(
        SKCanvas canvas,
        SKRect destination,
        UpsOperationalState state,
        int batteryPct,
        bool isLightTaskbar)
    {
        TrayVisualState visualState = TrayVisualStateResolver.Resolve(state, batteryPct);
        Draw(canvas, destination, visualState, batteryPct, isLightTaskbar);
    }

    public static void Draw(
        SKCanvas canvas,
        SKRect destination,
        TrayVisualState visualState,
        int batteryPct,
        bool isLightTaskbar)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (destination.Width <= 0f || destination.Height <= 0f)
        {
            return;
        }

        float scale = Math.Min(
            destination.Width / FluentBatterySvgConstants.ViewBoxWidth,
            destination.Height / FluentBatterySvgConstants.ViewBoxHeight);
        float offsetX = destination.Left + ((destination.Width - (FluentBatterySvgConstants.ViewBoxWidth * scale)) / 2f);
        float offsetY = destination.Top + ((destination.Height - (FluentBatterySvgConstants.ViewBoxHeight * scale)) / 2f);

        SKColor baseStrokeColor = SKColor.Parse(isLightTaskbar
            ? FluentBatterySvgConstants.LightStrokeColor
            : FluentBatterySvgConstants.DarkStrokeColor);
        SKColor neutralColor = SKColor.Parse(isLightTaskbar
            ? FluentBatterySvgConstants.LightPausedColor
            : FluentBatterySvgConstants.DarkPausedColor);
        SKColor faultColor = SKColor.Parse(isLightTaskbar
            ? FluentBatterySvgConstants.LightFaultColor
            : FluentBatterySvgConstants.DarkFaultColor);

        SKColor shellStroke = visualState switch
        {
            TrayVisualState.UpsFault => faultColor,
            TrayVisualState.LostConnection or TrayVisualState.Paused => neutralColor,
            _ => baseStrokeColor
        };

        SKColor? fillColor = ResolveFillColor(visualState, isLightTaskbar, neutralColor);

        int clampedPct = Math.Clamp(batteryPct, 0, 100);
        bool hasFill = fillColor.HasValue
            && visualState is not (TrayVisualState.LostConnection or TrayVisualState.UpsFault)
            && clampedPct > 0;
        double barWidth = hasFill
            ? Math.Round(
                Math.Max(
                    FluentBatterySvgConstants.MinFillBarWidth,
                    (clampedPct / 100.0) * FluentBatterySvgConstants.MaxFillBarWidth),
                2,
                MidpointRounding.AwayFromZero)
            : 0.0;

        canvas.Save();
        canvas.Translate(offsetX, offsetY);
        canvas.Scale(scale, scale);

        DrawShell(canvas, shellStroke, dashed: visualState == TrayVisualState.LostConnection);

        if (barWidth > 0.0 && fillColor is SKColor activeFill)
        {
            DrawFillBar(canvas, (float)barWidth, activeFill);
        }

        if (visualState == TrayVisualState.UpsFault)
        {
            DrawFaultCross(canvas, faultColor);
        }

        canvas.Restore();
    }

    private static void DrawShell(SKCanvas canvas, SKColor strokeColor, bool dashed)
    {
        var shellRect = new SKRect(
            FluentBatterySvgConstants.ShellX,
            FluentBatterySvgConstants.ShellY,
            FluentBatterySvgConstants.ShellX + FluentBatterySvgConstants.ShellWidth,
            FluentBatterySvgConstants.ShellY + FluentBatterySvgConstants.ShellHeight);

        using SKPathEffect? dashEffect = dashed
            ? SKPathEffect.CreateDash(
                [FluentBatterySvgConstants.LostConnectionDashOn, FluentBatterySvgConstants.LostConnectionDashOff],
                0f)
            : null;
        using var shellPaint = new SKPaint
        {
            Color = strokeColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = FluentBatterySvgConstants.ShellStrokeWidth,
            PathEffect = dashEffect,
            IsAntialias = true
        };
        canvas.DrawRoundRect(
            shellRect,
            FluentBatterySvgConstants.ShellRadius,
            FluentBatterySvgConstants.ShellRadius,
            shellPaint);

        using var capPaint = new SKPaint
        {
            Color = strokeColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = FluentBatterySvgConstants.CapStrokeWidth,
            StrokeCap = SKStrokeCap.Round,
            IsAntialias = true
        };
        canvas.DrawLine(
            FluentBatterySvgConstants.CapX,
            FluentBatterySvgConstants.CapTopY,
            FluentBatterySvgConstants.CapX,
            FluentBatterySvgConstants.CapBottomY,
            capPaint);
    }

    private static void DrawFillBar(SKCanvas canvas, float barWidth, SKColor fillColor)
    {
        var barRect = new SKRect(
            FluentBatterySvgConstants.BarX,
            FluentBatterySvgConstants.BarY,
            FluentBatterySvgConstants.BarX + barWidth,
            FluentBatterySvgConstants.BarY + FluentBatterySvgConstants.BarHeight);

        using var barPaint = new SKPaint
        {
            Color = fillColor,
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };
        canvas.DrawRoundRect(
            barRect,
            FluentBatterySvgConstants.BarRadius,
            FluentBatterySvgConstants.BarRadius,
            barPaint);
    }

    private static void DrawFaultCross(SKCanvas canvas, SKColor faultColor)
    {
        using var crossPaint = new SKPaint
        {
            Color = faultColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = FluentBatterySvgConstants.NoCommStrokeWidth,
            StrokeCap = SKStrokeCap.Round,
            IsAntialias = true
        };
        canvas.DrawLine(
            FluentBatterySvgConstants.FaultCrossX1,
            FluentBatterySvgConstants.FaultCrossY1,
            FluentBatterySvgConstants.FaultCrossX2,
            FluentBatterySvgConstants.FaultCrossY2,
            crossPaint);
        canvas.DrawLine(
            FluentBatterySvgConstants.FaultCrossX2,
            FluentBatterySvgConstants.FaultCrossY1,
            FluentBatterySvgConstants.FaultCrossX1,
            FluentBatterySvgConstants.FaultCrossY2,
            crossPaint);
    }

    private static SKColor? ResolveFillColor(TrayVisualState state, bool isLightTaskbar, SKColor neutralColor) => state switch
    {
        TrayVisualState.Online => SKColor.Parse(isLightTaskbar
            ? FluentBatterySvgConstants.LightOnlineGreenColor
            : FluentBatterySvgConstants.DarkOnlineGreenColor),
        TrayVisualState.Charging => SKColor.Parse(isLightTaskbar
            ? FluentBatterySvgConstants.LightChargingColor
            : FluentBatterySvgConstants.DarkChargingColor),
        TrayVisualState.AvrActive or TrayVisualState.OnBattery => SKColor.Parse(isLightTaskbar
            ? FluentBatterySvgConstants.LightOnBatteryColor
            : FluentBatterySvgConstants.DarkOnBatteryColor),
        TrayVisualState.CriticalLow => SKColor.Parse(isLightTaskbar
            ? FluentBatterySvgConstants.LightCriticalColor
            : FluentBatterySvgConstants.DarkCriticalColor),
        TrayVisualState.Paused => neutralColor,
        _ => null
    };
}

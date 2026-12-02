using SkiaSharp;
using VoltTray.Core.Telemetry;
using VoltTray.UI.Tray;

namespace VoltTray.UI.TaskbarPill;

/// <summary>
/// Renders the Fluent Style A (28x16) battery status glyph directly via SkiaSharp geometry.
/// </summary>
internal static class FluentBatteryCanvasRenderer
{
    private static readonly SKPath ChargingBoltPath = SKPath.ParseSvgPathData(FluentBatterySvgConstants.ChargingBoltPath);
    private static readonly SKPath AvrWavePath = SKPath.ParseSvgPathData(FluentBatterySvgConstants.AvrWavePath);
    private static readonly SKPath FaultTrianglePath = SKPath.ParseSvgPathData(FluentBatterySvgConstants.FaultTrianglePath);
    private static readonly SKPath PausedBarsPath = SKPath.ParseSvgPathData(FluentBatterySvgConstants.PausedBarsPath);
    private static readonly SKPath NoCommCrossPath = SKPath.ParseSvgPathData(FluentBatterySvgConstants.NoCommCrossPath);

    public static void Draw(
        SKCanvas canvas,
        SKRect destination,
        UpsOperationalState state,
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

        SKColor strokeColor = SKColor.Parse(isLightTaskbar
            ? FluentBatterySvgConstants.LightStrokeColor
            : FluentBatterySvgConstants.DarkStrokeColor);
        SKColor haloColor = SKColor.Parse(isLightTaskbar
            ? FluentBatterySvgConstants.LightHaloColor
            : FluentBatterySvgConstants.DarkHaloColor);
        SKColor fillColor = ResolveFillColor(state, isLightTaskbar, strokeColor);
        (SKColor topStop, SKColor bottomStop) = ResolveGradientStops(state, isLightTaskbar);

        int clampedPct = Math.Clamp(batteryPct, 0, 100);
        double barWidth = state == UpsOperationalState.CommunicationsLost || clampedPct == 0
            ? 0.0
            : Math.Round(
                Math.Max(
                    FluentBatterySvgConstants.MinFillBarWidth,
                    (clampedPct / 100.0) * FluentBatterySvgConstants.MaxFillBarWidth),
                2,
                MidpointRounding.AwayFromZero);

        canvas.Save();
        canvas.Translate(offsetX, offsetY);
        canvas.Scale(scale, scale);

        DrawShell(canvas, strokeColor);

        if (barWidth > 0.0)
        {
            DrawFillBar(canvas, (float)barWidth, topStop, bottomStop);
        }

        DrawBadge(canvas, state, strokeColor, haloColor, fillColor);
        canvas.Restore();
    }

    private static void DrawShell(SKCanvas canvas, SKColor strokeColor)
    {
        var shellRect = new SKRect(
            FluentBatterySvgConstants.ShellX,
            FluentBatterySvgConstants.ShellY,
            FluentBatterySvgConstants.ShellX + FluentBatterySvgConstants.ShellWidth,
            FluentBatterySvgConstants.ShellY + FluentBatterySvgConstants.ShellHeight);

        using var shellPaint = new SKPaint
        {
            Color = strokeColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = FluentBatterySvgConstants.ShellStrokeWidth,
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

    private static void DrawFillBar(SKCanvas canvas, float barWidth, SKColor topStop, SKColor bottomStop)
    {
        var barRect = new SKRect(
            FluentBatterySvgConstants.BarX,
            FluentBatterySvgConstants.BarY,
            FluentBatterySvgConstants.BarX + barWidth,
            FluentBatterySvgConstants.BarY + FluentBatterySvgConstants.BarHeight);

        using var shader = SKShader.CreateLinearGradient(
            new SKPoint(FluentBatterySvgConstants.BarX, FluentBatterySvgConstants.BarY),
            new SKPoint(FluentBatterySvgConstants.BarX, FluentBatterySvgConstants.BarY + FluentBatterySvgConstants.BarHeight),
            [topStop, bottomStop],
            SKShaderTileMode.Clamp);
        using var barPaint = new SKPaint
        {
            Shader = shader,
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };
        canvas.DrawRoundRect(
            barRect,
            FluentBatterySvgConstants.BarRadius,
            FluentBatterySvgConstants.BarRadius,
            barPaint);

        float highlightWidth = (float)Math.Round(
            Math.Max(FluentBatterySvgConstants.MinHighlightWidth, barWidth - FluentBatterySvgConstants.HighlightInset),
            2,
            MidpointRounding.AwayFromZero);
        var highlightRect = new SKRect(
            FluentBatterySvgConstants.HighlightX,
            FluentBatterySvgConstants.HighlightY,
            FluentBatterySvgConstants.HighlightX + highlightWidth,
            FluentBatterySvgConstants.HighlightY + FluentBatterySvgConstants.HighlightHeight);
        using var highlightPaint = new SKPaint
        {
            Color = SKColors.White.WithAlpha(FluentBatterySvgConstants.HighlightAlpha),
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };
        canvas.DrawRoundRect(
            highlightRect,
            FluentBatterySvgConstants.HighlightRadius,
            FluentBatterySvgConstants.HighlightRadius,
            highlightPaint);
    }

    private static void DrawBadge(
        SKCanvas canvas,
        UpsOperationalState state,
        SKColor strokeColor,
        SKColor haloColor,
        SKColor fillColor)
    {
        switch (state)
        {
            case UpsOperationalState.LineNormal:
                using (var boltHaloFill = new SKPaint { Color = fillColor, Style = SKPaintStyle.Fill, IsAntialias = true })
                using (var boltHaloStroke = new SKPaint
                {
                    Color = fillColor,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = FluentBatterySvgConstants.ChargingBoltHaloWidth,
                    StrokeJoin = SKStrokeJoin.Round,
                    IsAntialias = true
                })
                using (var boltFill = new SKPaint { Color = strokeColor, Style = SKPaintStyle.Fill, IsAntialias = true })
                {
                    canvas.DrawPath(ChargingBoltPath, boltHaloStroke);
                    canvas.DrawPath(ChargingBoltPath, boltHaloFill);
                    canvas.DrawPath(ChargingBoltPath, boltFill);
                }
                break;

            case UpsOperationalState.ChargingAvr:
                using (var avrHalo = new SKPaint
                {
                    Color = haloColor,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = FluentBatterySvgConstants.AvrWaveHaloWidth,
                    StrokeCap = SKStrokeCap.Round,
                    IsAntialias = true
                })
                using (var avrStroke = new SKPaint
                {
                    Color = strokeColor,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = FluentBatterySvgConstants.AvrWaveStrokeWidth,
                    StrokeCap = SKStrokeCap.Round,
                    IsAntialias = true
                })
                {
                    canvas.DrawPath(AvrWavePath, avrHalo);
                    canvas.DrawPath(AvrWavePath, avrStroke);
                }
                break;

            case UpsOperationalState.Fault:
                using (var faultHaloStroke = new SKPaint
                {
                    Color = haloColor,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = FluentBatterySvgConstants.FaultHaloWidth,
                    StrokeJoin = SKStrokeJoin.Round,
                    IsAntialias = true
                })
                using (var faultHaloFill = new SKPaint { Color = haloColor, Style = SKPaintStyle.Fill, IsAntialias = true })
                using (var faultFill = new SKPaint { Color = fillColor, Style = SKPaintStyle.Fill, IsAntialias = true })
                using (var exclaimPaint = new SKPaint
                {
                    Color = haloColor,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = FluentBatterySvgConstants.FaultExclaimStrokeWidth,
                    StrokeCap = SKStrokeCap.Round,
                    IsAntialias = true
                })
                {
                    canvas.DrawPath(FaultTrianglePath, faultHaloStroke);
                    canvas.DrawPath(FaultTrianglePath, faultHaloFill);
                    canvas.DrawPath(FaultTrianglePath, faultFill);
                    canvas.DrawLine(
                        FluentBatterySvgConstants.FaultExclaimX,
                        FluentBatterySvgConstants.FaultExclaimTopY,
                        FluentBatterySvgConstants.FaultExclaimX,
                        FluentBatterySvgConstants.FaultExclaimBottomY,
                        exclaimPaint);
                    canvas.DrawCircle(
                        FluentBatterySvgConstants.FaultExclaimX,
                        FluentBatterySvgConstants.FaultDotY,
                        FluentBatterySvgConstants.FaultDotRadius,
                        faultHaloFill);
                }
                break;

            case UpsOperationalState.Paused:
                using (var pausedHalo = new SKPaint
                {
                    Color = haloColor,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = FluentBatterySvgConstants.PausedHaloWidth,
                    StrokeCap = SKStrokeCap.Round,
                    IsAntialias = true
                })
                using (var pausedStroke = new SKPaint
                {
                    Color = strokeColor,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = FluentBatterySvgConstants.PausedStrokeWidth,
                    StrokeCap = SKStrokeCap.Round,
                    IsAntialias = true
                })
                {
                    canvas.DrawPath(PausedBarsPath, pausedHalo);
                    canvas.DrawPath(PausedBarsPath, pausedStroke);
                }
                break;

            case UpsOperationalState.CommunicationsLost:
                using (var noCommPaint = new SKPaint
                {
                    Color = strokeColor,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = FluentBatterySvgConstants.NoCommStrokeWidth,
                    StrokeCap = SKStrokeCap.Round,
                    IsAntialias = true
                })
                {
                    canvas.DrawPath(NoCommCrossPath, noCommPaint);
                }
                break;
        }
    }

    private static (SKColor Top, SKColor Bottom) ResolveGradientStops(UpsOperationalState state, bool isLightTaskbar) => state switch
    {
        UpsOperationalState.LineNormal => isLightTaskbar
            ? (SKColor.Parse(FluentBatterySvgConstants.LightOnlineTopColor), SKColor.Parse(FluentBatterySvgConstants.LightOnlineBottomColor))
            : (SKColor.Parse(FluentBatterySvgConstants.DarkOnlineTopColor), SKColor.Parse(FluentBatterySvgConstants.DarkOnlineBottomColor)),
        UpsOperationalState.OnBattery => isLightTaskbar
            ? (SKColor.Parse(FluentBatterySvgConstants.LightOnBatteryTopColor), SKColor.Parse(FluentBatterySvgConstants.LightOnBatteryBottomColor))
            : (SKColor.Parse(FluentBatterySvgConstants.DarkOnBatteryTopColor), SKColor.Parse(FluentBatterySvgConstants.DarkOnBatteryBottomColor)),
        UpsOperationalState.BatteryLow or UpsOperationalState.Fault => isLightTaskbar
            ? (SKColor.Parse(FluentBatterySvgConstants.LightCriticalTopColor), SKColor.Parse(FluentBatterySvgConstants.LightCriticalBottomColor))
            : (SKColor.Parse(FluentBatterySvgConstants.DarkCriticalTopColor), SKColor.Parse(FluentBatterySvgConstants.DarkCriticalBottomColor)),
        UpsOperationalState.ChargingAvr => isLightTaskbar
            ? (SKColor.Parse(FluentBatterySvgConstants.LightAvrTopColor), SKColor.Parse(FluentBatterySvgConstants.LightAvrBottomColor))
            : (SKColor.Parse(FluentBatterySvgConstants.DarkAvrTopColor), SKColor.Parse(FluentBatterySvgConstants.DarkAvrBottomColor)),
        UpsOperationalState.Paused => isLightTaskbar
            ? (SKColor.Parse(FluentBatterySvgConstants.LightPausedTopColor), SKColor.Parse(FluentBatterySvgConstants.LightPausedBottomColor))
            : (SKColor.Parse(FluentBatterySvgConstants.DarkPausedTopColor), SKColor.Parse(FluentBatterySvgConstants.DarkPausedBottomColor)),
        _ => (SKColor.Parse(FluentBatterySvgConstants.DarkOnlineTopColor), SKColor.Parse(FluentBatterySvgConstants.DarkOnlineBottomColor))
    };

    private static SKColor ResolveFillColor(UpsOperationalState state, bool isLightTaskbar, SKColor strokeColor) => state switch
    {
        UpsOperationalState.LineNormal => SKColor.Parse(isLightTaskbar
            ? FluentBatterySvgConstants.LightOnlineGreenColor
            : FluentBatterySvgConstants.DarkOnlineGreenColor),
        UpsOperationalState.OnBattery => SKColor.Parse(isLightTaskbar
            ? FluentBatterySvgConstants.LightOnBatteryColor
            : FluentBatterySvgConstants.DarkOnBatteryColor),
        UpsOperationalState.BatteryLow or UpsOperationalState.Fault => SKColor.Parse(isLightTaskbar
            ? FluentBatterySvgConstants.LightCriticalColor
            : FluentBatterySvgConstants.DarkCriticalColor),
        UpsOperationalState.ChargingAvr => SKColor.Parse(isLightTaskbar
            ? FluentBatterySvgConstants.LightAvrColor
            : FluentBatterySvgConstants.DarkAvrColor),
        UpsOperationalState.Paused => SKColor.Parse(isLightTaskbar
            ? FluentBatterySvgConstants.LightPausedColor
            : FluentBatterySvgConstants.DarkPausedColor),
        _ => strokeColor
    };
}

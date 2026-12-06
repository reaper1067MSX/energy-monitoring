using SkiaSharp;
using VoltTray.Core.Telemetry;

namespace VoltTray.UI.Tray;

/// <summary>
/// Renders the Circular Status Ring (Style D, 24x24) tray icon directly via SkiaSharp geometry.
/// </summary>
internal static class RingBatteryCanvasRenderer
{
    private static readonly SKPath OnlineBoltPath = SKPath.ParseSvgPathData(RingBatterySvgConstants.OnlineBoltPath);
    private static readonly SKPath AvrWavePath = SKPath.ParseSvgPathData(RingBatterySvgConstants.AvrWavePath);
    private static readonly SKPath FaultTrianglePath = SKPath.ParseSvgPathData(RingBatterySvgConstants.FaultTrianglePath);
    private static readonly SKPath PausedBarsPath = SKPath.ParseSvgPathData(RingBatterySvgConstants.PausedBarsPath);
    private static readonly SKPath NoCommCrossPath = SKPath.ParseSvgPathData(RingBatterySvgConstants.NoCommCrossPath);

    public static void Draw(
        SKCanvas canvas,
        int size,
        UpsOperationalState state,
        int batteryPct,
        bool isLightTaskbar)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (size <= 0)
        {
            return;
        }

        int clampedPct = Math.Clamp(batteryPct, 0, 100);
        SKColor trackColor = SKColor.Parse(isLightTaskbar
            ? RingBatterySvgConstants.LightTrackColor
            : RingBatterySvgConstants.DarkTrackColor).WithAlpha(RingBatterySvgConstants.TrackAlpha);
        SKColor strokeColor = SKColor.Parse(isLightTaskbar
            ? RingBatterySvgConstants.LightStrokeColor
            : RingBatterySvgConstants.DarkStrokeColor);
        SKColor haloColor = SKColor.Parse(isLightTaskbar
            ? RingBatterySvgConstants.LightHaloColor
            : RingBatterySvgConstants.DarkHaloColor);
        SKColor accentColor = ResolveAccentColor(state, isLightTaskbar);

        float progress = state == UpsOperationalState.CommunicationsLost ? 0f : clampedPct / 100f;
        float scale = size / (float)RingBatterySvgConstants.ViewBoxSize;

        canvas.Save();
        canvas.Scale(scale, scale);

        using (var trackPaint = new SKPaint
        {
            Color = trackColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = RingBatterySvgConstants.RingStrokeWidth,
            IsAntialias = true
        })
        {
            canvas.DrawCircle(
                RingBatterySvgConstants.Center,
                RingBatterySvgConstants.Center,
                RingBatterySvgConstants.RingRadiusFloat,
                trackPaint);
        }

        if (progress > 0f)
        {
            using var progressPaint = new SKPaint
            {
                Color = accentColor,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = RingBatterySvgConstants.RingStrokeWidth,
                StrokeCap = SKStrokeCap.Round,
                IsAntialias = true
            };

            if (progress >= RingBatterySvgConstants.FullProgressEpsilon)
            {
                canvas.DrawCircle(
                    RingBatterySvgConstants.Center,
                    RingBatterySvgConstants.Center,
                    RingBatterySvgConstants.RingRadiusFloat,
                    progressPaint);
            }
            else
            {
                var arcRect = new SKRect(
                    RingBatterySvgConstants.ArcMinX,
                    RingBatterySvgConstants.ArcMinX,
                    RingBatterySvgConstants.ArcMaxX,
                    RingBatterySvgConstants.ArcMaxX);
                using var arcPath = new SKPath();
                arcPath.AddArc(
                    arcRect,
                    RingBatterySvgConstants.ArcStartAngle,
                    RingBatterySvgConstants.FullSweepAngle * progress);
                canvas.DrawPath(arcPath, progressPaint);
            }
        }

        DrawCenterGlyph(canvas, state, accentColor, strokeColor, haloColor);
        canvas.Restore();
    }

    private static void DrawCenterGlyph(
        SKCanvas canvas,
        UpsOperationalState state,
        SKColor accentColor,
        SKColor strokeColor,
        SKColor haloColor)
    {
        switch (state)
        {
            case UpsOperationalState.LineNormal:
                using (var boltPaint = new SKPaint { Color = accentColor, Style = SKPaintStyle.Fill, IsAntialias = true })
                {
                    canvas.DrawPath(OnlineBoltPath, boltPaint);
                }
                break;

            case UpsOperationalState.OnBattery:
                using (var bodyPaint = new SKPaint
                {
                    Color = accentColor,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = RingBatterySvgConstants.OnBatteryStrokeWidth,
                    StrokeCap = SKStrokeCap.Round,
                    IsAntialias = true
                })
                {
                    var bodyRect = new SKRect(
                        RingBatterySvgConstants.OnBatteryRectLeft,
                        RingBatterySvgConstants.OnBatteryRectTop,
                        RingBatterySvgConstants.OnBatteryRectRight,
                        RingBatterySvgConstants.OnBatteryRectBottom);
                    canvas.DrawRoundRect(
                        bodyRect,
                        RingBatterySvgConstants.OnBatteryRectRadius,
                        RingBatterySvgConstants.OnBatteryRectRadius,
                        bodyPaint);
                    canvas.DrawLine(
                        RingBatterySvgConstants.OnBatteryCapX,
                        RingBatterySvgConstants.OnBatteryCapTopY,
                        RingBatterySvgConstants.OnBatteryCapX,
                        RingBatterySvgConstants.OnBatteryCapBottomY,
                        bodyPaint);
                }
                break;

            case UpsOperationalState.BatteryLow:
                using (var stemPaint = new SKPaint
                {
                    Color = accentColor,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = RingBatterySvgConstants.LowBatteryStemWidth,
                    StrokeCap = SKStrokeCap.Round,
                    IsAntialias = true
                })
                using (var dotPaint = new SKPaint { Color = accentColor, Style = SKPaintStyle.Fill, IsAntialias = true })
                {
                    canvas.DrawLine(
                        RingBatterySvgConstants.Center,
                        RingBatterySvgConstants.LowBatteryStemTopY,
                        RingBatterySvgConstants.Center,
                        RingBatterySvgConstants.LowBatteryStemBottomY,
                        stemPaint);
                    canvas.DrawCircle(
                        RingBatterySvgConstants.Center,
                        RingBatterySvgConstants.LowBatteryDotY,
                        RingBatterySvgConstants.LowBatteryDotRadius,
                        dotPaint);
                }
                break;

            case UpsOperationalState.ChargingAvr:
                using (var wavePaint = new SKPaint
                {
                    Color = accentColor,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = RingBatterySvgConstants.AvrStrokeWidth,
                    StrokeCap = SKStrokeCap.Round,
                    IsAntialias = true
                })
                {
                    canvas.DrawPath(AvrWavePath, wavePaint);
                }
                break;

            case UpsOperationalState.Fault:
                using (var triPaint = new SKPaint { Color = accentColor, Style = SKPaintStyle.Fill, IsAntialias = true })
                using (var stemPaint = new SKPaint
                {
                    Color = haloColor,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = RingBatterySvgConstants.FaultStemWidth,
                    StrokeCap = SKStrokeCap.Round,
                    IsAntialias = true
                })
                using (var dotPaint = new SKPaint { Color = haloColor, Style = SKPaintStyle.Fill, IsAntialias = true })
                {
                    canvas.DrawPath(FaultTrianglePath, triPaint);
                    canvas.DrawLine(
                        RingBatterySvgConstants.Center,
                        RingBatterySvgConstants.FaultStemTopY,
                        RingBatterySvgConstants.Center,
                        RingBatterySvgConstants.FaultStemBottomY,
                        stemPaint);
                    canvas.DrawCircle(
                        RingBatterySvgConstants.Center,
                        RingBatterySvgConstants.FaultDotY,
                        RingBatterySvgConstants.FaultDotRadius,
                        dotPaint);
                }
                break;

            case UpsOperationalState.Paused:
                using (var pausedPaint = new SKPaint
                {
                    Color = accentColor,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = RingBatterySvgConstants.PausedStrokeWidth,
                    StrokeCap = SKStrokeCap.Round,
                    IsAntialias = true
                })
                {
                    canvas.DrawPath(PausedBarsPath, pausedPaint);
                }
                break;

            default:
                using (var crossPaint = new SKPaint
                {
                    Color = strokeColor,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = RingBatterySvgConstants.NoCommStrokeWidth,
                    StrokeCap = SKStrokeCap.Round,
                    IsAntialias = true
                })
                {
                    canvas.DrawPath(NoCommCrossPath, crossPaint);
                }
                break;
        }
    }

    private static SKColor ResolveAccentColor(UpsOperationalState state, bool isLightTaskbar) => state switch
    {
        UpsOperationalState.LineNormal => SKColor.Parse(isLightTaskbar
            ? RingBatterySvgConstants.LightOnlineColor
            : RingBatterySvgConstants.DarkOnlineColor),
        UpsOperationalState.OnBattery => SKColor.Parse(isLightTaskbar
            ? RingBatterySvgConstants.LightOnBatteryColor
            : RingBatterySvgConstants.DarkOnBatteryColor),
        UpsOperationalState.BatteryLow or UpsOperationalState.Fault => SKColor.Parse(isLightTaskbar
            ? RingBatterySvgConstants.LightCriticalColor
            : RingBatterySvgConstants.DarkCriticalColor),
        UpsOperationalState.ChargingAvr => SKColor.Parse(isLightTaskbar
            ? RingBatterySvgConstants.LightAvrColor
            : RingBatterySvgConstants.DarkAvrColor),
        UpsOperationalState.Paused => SKColor.Parse(isLightTaskbar
            ? RingBatterySvgConstants.LightPausedColor
            : RingBatterySvgConstants.DarkPausedColor),
        _ => SKColor.Parse(isLightTaskbar
            ? RingBatterySvgConstants.LightStrokeColor
            : RingBatterySvgConstants.DarkStrokeColor)
    };
}

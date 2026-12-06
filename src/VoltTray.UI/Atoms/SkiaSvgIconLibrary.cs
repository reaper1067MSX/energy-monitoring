using SkiaSharp;

namespace VoltTray.UI.Atoms;

/// <summary>
/// Renders crisp anti-aliased 24x24 handoff vector icons directly via SkiaSharp geometry
/// with zero Svg.Skia runtime dependency.
/// </summary>
internal sealed class SkiaSvgIconLibrary : ISvgIconLibrary
{
    private readonly Dictionary<string, SKPath> _paths = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Action<SKCanvas, SKColor?>> _renderers;
    private readonly object _lock = new();
    private bool _isDisposed;

    public SkiaSvgIconLibrary()
    {
        _renderers = new Dictionary<string, Action<SKCanvas, SKColor?>>(StringComparer.OrdinalIgnoreCase)
        {
            [SvgIconConstants.StatusCheck] = DrawStatusCheck,
            [SvgIconConstants.TelemetryGrid] = DrawTelemetryGrid,
            [SvgIconConstants.TelemetryTemperature] = DrawTelemetryTemperature,
            [SvgIconConstants.TelemetryBatteryBank] = DrawTelemetryBatteryBank,
            [SvgIconConstants.TelemetryLoad] = DrawTelemetryLoad,
            [SvgIconConstants.TelemetryOutput] = DrawTelemetryOutput,
            [SvgIconConstants.TelemetryRuntime] = DrawTelemetryRuntime,
            [SvgIconConstants.TelemetryFrequency] = DrawTelemetryFrequency,
            [SvgIconConstants.TelemetryCell] = DrawTelemetryCell,
            [SvgIconConstants.TelemetryShield] = DrawTelemetryShield,
            [SvgIconConstants.MenuBatteryTest] = DrawMenuBatteryTest,
            [SvgIconConstants.MenuExit] = DrawMenuExit,
            [SvgIconConstants.MenuMuteAlarm] = DrawMenuMuteAlarm,
            [SvgIconConstants.MenuOpen] = DrawMenuOpen,
            [SvgIconConstants.MenuSettings] = DrawMenuSettings,
            [SvgIconConstants.MenuUsb] = DrawMenuUsb,
            [SvgIconConstants.TelemetryBeeper] = DrawTelemetryBeeper,
            [SvgIconConstants.TelemetryBeeperMute] = DrawTelemetryBeeperMute,
            [SvgIconConstants.ActionPause] = DrawActionPause,
            [SvgIconConstants.ActionPower] = DrawActionPower,
            [SvgIconConstants.DialogWarning] = DrawDialogWarning,
            [SvgIconConstants.TrayOnline] = DrawTrayOnline,
            [SvgIconConstants.TrayOnBattery] = DrawTrayOnBattery,
            [SvgIconConstants.TrayAvr] = DrawTrayAvr,
            [SvgIconConstants.TrayFault] = DrawTrayFault,
            [SvgIconConstants.TrayNoComm] = DrawTrayNoComm
        };
    }

    public bool TryDraw(SKCanvas canvas, string iconName, SKRect destination, SKColor? tintColor = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (string.IsNullOrWhiteSpace(iconName) || destination.Width <= 0f || destination.Height <= 0f)
        {
            return false;
        }

        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            if (!_renderers.TryGetValue(iconName, out Action<SKCanvas, SKColor?>? drawAction))
            {
                return false;
            }

            float scale = Math.Min(
                destination.Width / SvgIconConstants.ViewBoxSize,
                destination.Height / SvgIconConstants.ViewBoxSize);
            float offsetX = destination.Left + ((destination.Width - (SvgIconConstants.ViewBoxSize * scale)) / 2f);
            float offsetY = destination.Top + ((destination.Height - (SvgIconConstants.ViewBoxSize * scale)) / 2f);

            canvas.Save();
            canvas.Translate(offsetX, offsetY);
            canvas.Scale(scale, scale);
            drawAction(canvas, tintColor);
            canvas.Restore();
            return true;
        }
    }

    public unsafe uint[]? RenderArgbPixels(string iconName, int size, SKColor? tintColor = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);

        var info = new SKImageInfo(size, size, SKColorType.Bgra8888, SKAlphaType.Premul);
        using SKSurface? surface = SKSurface.Create(info);
        if (surface == null)
        {
            return null;
        }

        surface.Canvas.Clear(SKColors.Transparent);
        if (!TryDraw(surface.Canvas, iconName, new SKRect(0, 0, size, size), tintColor))
        {
            return null;
        }

        surface.Canvas.Flush();
        uint[] pixels = new uint[size * size];
        fixed (uint* dstPtr = pixels)
        {
            if (!surface.ReadPixels(info, (IntPtr)dstPtr, size * sizeof(uint), 0, 0))
            {
                return null;
            }
        }

        return pixels;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            foreach (SKPath path in _paths.Values)
            {
                path.Dispose();
            }

            _paths.Clear();
        }
    }

    private SKPath GetOrParsePath(string pathData)
    {
        if (!_paths.TryGetValue(pathData, out SKPath? path))
        {
            path = SKPath.ParseSvgPathData(pathData);
            _paths[pathData] = path;
        }

        return path;
    }

    private static SKPaint CreateStrokePaint(SKColor color, float width) => new()
    {
        Color = color,
        Style = SKPaintStyle.Stroke,
        StrokeWidth = width,
        StrokeCap = SKStrokeCap.Round,
        StrokeJoin = SKStrokeJoin.Round,
        IsAntialias = true
    };

    private static SKPaint CreateFillPaint(SKColor color) => new()
    {
        Color = color,
        Style = SKPaintStyle.Fill,
        IsAntialias = true
    };

    private static SKColor ResolveContrastingDetailColor(SKColor outerColor, string lightBgDetailHex)
    {
        double luminance = (0.2126 * outerColor.Red) + (0.7152 * outerColor.Green) + (0.0722 * outerColor.Blue);
        return luminance >= SvgIconConstants.LuminanceMidpoint
            ? SKColor.Parse(lightBgDetailHex)
            : SKColors.White;
    }

    private void DrawStatusCheck(SKCanvas canvas, SKColor? tintColor)
    {
        using var paint = CreateStrokePaint(tintColor ?? SKColors.White, SvgIconConstants.CheckStrokeWidth);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.StatusCheckPath), paint);
    }

    private void DrawTelemetryGrid(SKCanvas canvas, SKColor? tintColor)
    {
        using var paint = CreateStrokePaint(tintColor ?? SKColors.White, SvgIconConstants.StandardStrokeWidth);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.TelemetryGridPath), paint);
    }

    private void DrawTelemetryTemperature(SKCanvas canvas, SKColor? tintColor)
    {
        SKColor color = tintColor ?? SKColors.White;
        using var strokePaint = CreateStrokePaint(color, SvgIconConstants.StandardStrokeWidth);
        using var fillPaint = CreateFillPaint(color);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.TelemetryTemperaturePath), strokePaint);
        canvas.DrawCircle(11.5f, 17.5f, 2f, fillPaint);
    }

    private void DrawTelemetryBatteryBank(SKCanvas canvas, SKColor? tintColor)
    {
        using var paint = CreateStrokePaint(tintColor ?? SKColors.White, SvgIconConstants.StandardStrokeWidth);
        canvas.DrawRoundRect(new SKRect(2f, 6f, 11f, 18f), 1.5f, 1.5f, paint);
        canvas.DrawRoundRect(new SKRect(13f, 6f, 22f, 18f), 1.5f, 1.5f, paint);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.TelemetryBatteryBankPath), paint);
    }

    private void DrawTelemetryLoad(SKCanvas canvas, SKColor? tintColor)
    {
        using var paint = CreateStrokePaint(tintColor ?? SKColors.White, SvgIconConstants.StandardStrokeWidth);
        canvas.DrawRoundRect(new SKRect(2f, 3f, 22f, 16f), 2f, 2f, paint);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.TelemetryLoadPath), paint);
    }

    private void DrawTelemetryOutput(SKCanvas canvas, SKColor? tintColor)
    {
        using var paint = CreateStrokePaint(tintColor ?? SKColors.White, SvgIconConstants.StandardStrokeWidth);
        canvas.DrawRoundRect(new SKRect(3f, 5f, 21f, 19f), 2.5f, 2.5f, paint);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.TelemetryOutputPath), paint);
    }

    private void DrawTelemetryRuntime(SKCanvas canvas, SKColor? tintColor)
    {
        using var paint = CreateStrokePaint(tintColor ?? SKColors.White, SvgIconConstants.StandardStrokeWidth);
        canvas.DrawCircle(12f, 13f, 8f, paint);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.TelemetryRuntimePath), paint);
    }

    private void DrawTelemetryFrequency(SKCanvas canvas, SKColor? tintColor)
    {
        using var paint = CreateStrokePaint(tintColor ?? SKColors.White, SvgIconConstants.StandardStrokeWidth);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.TelemetryFrequencyPath), paint);
    }

    private void DrawTelemetryCell(SKCanvas canvas, SKColor? tintColor)
    {
        using var paint = CreateStrokePaint(tintColor ?? SKColors.White, SvgIconConstants.StandardStrokeWidth);
        canvas.DrawRoundRect(new SKRect(3f, 6f, 19f, 18f), 2f, 2f, paint);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.TelemetryCellPath), paint);
    }

    private void DrawTelemetryShield(SKCanvas canvas, SKColor? tintColor)
    {
        using var paint = CreateStrokePaint(tintColor ?? SKColors.White, SvgIconConstants.StandardStrokeWidth);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.TelemetryShieldPath), paint);
    }

    private void DrawMenuBatteryTest(SKCanvas canvas, SKColor? tintColor)
    {
        using var paint = CreateStrokePaint(tintColor ?? SKColors.White, SvgIconConstants.StandardStrokeWidth);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.MenuBatteryTestPath), paint);
    }

    private void DrawMenuExit(SKCanvas canvas, SKColor? tintColor)
    {
        using var paint = CreateStrokePaint(tintColor ?? SKColors.White, SvgIconConstants.StandardStrokeWidth);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.MenuExitPath), paint);
    }

    private void DrawMenuMuteAlarm(SKCanvas canvas, SKColor? tintColor)
    {
        using var paint = CreateStrokePaint(tintColor ?? SKColors.White, SvgIconConstants.StandardStrokeWidth);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.MenuMuteAlarmWavePath), paint);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.MenuMuteAlarmCrossPath), paint);
    }

    private void DrawMenuOpen(SKCanvas canvas, SKColor? tintColor)
    {
        using var paint = CreateStrokePaint(tintColor ?? SKColors.White, SvgIconConstants.StandardStrokeWidth);
        canvas.DrawRoundRect(new SKRect(3f, 4f, 21f, 20f), 2f, 2f, paint);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.MenuOpenPath), paint);
    }

    private void DrawMenuSettings(SKCanvas canvas, SKColor? tintColor)
    {
        SKColor color = tintColor ?? SKColors.White;
        using var innerPaint = CreateStrokePaint(color, SvgIconConstants.StandardStrokeWidth);
        using var outerPaint = CreateStrokePaint(color, SvgIconConstants.StandardStrokeWidth);
        using SKPathEffect dashEffect = SKPathEffect.CreateDash(
            [SvgIconConstants.SettingsDashOn, SvgIconConstants.SettingsDashOff],
            0f);
        outerPaint.PathEffect = dashEffect;

        canvas.DrawCircle(12f, 12f, 3f, innerPaint);
        canvas.DrawCircle(12f, 12f, 8f, outerPaint);
    }

    private void DrawMenuUsb(SKCanvas canvas, SKColor? tintColor)
    {
        using var paint = CreateStrokePaint(tintColor ?? SKColors.White, SvgIconConstants.StandardStrokeWidth);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.MenuUsbPath), paint);
        canvas.DrawCircle(12f, 20f, 1.5f, paint);
    }

    private void DrawTelemetryBeeper(SKCanvas canvas, SKColor? tintColor)
    {
        using var paint = CreateStrokePaint(tintColor ?? SKColors.White, SvgIconConstants.StandardStrokeWidth);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.TelemetryBeeperWavePath), paint);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.TelemetryBeeperArcsPath), paint);
    }

    private void DrawTelemetryBeeperMute(SKCanvas canvas, SKColor? tintColor)
    {
        using var paint = CreateStrokePaint(tintColor ?? SKColors.White, SvgIconConstants.StandardStrokeWidth);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.TelemetryBeeperMutePath), paint);
    }

    private void DrawActionPause(SKCanvas canvas, SKColor? tintColor)
    {
        using var paint = CreateFillPaint(tintColor ?? SKColors.White);
        canvas.DrawRoundRect(new SKRect(6f, 5f, 10f, 19f), 1f, 1f, paint);
        canvas.DrawRoundRect(new SKRect(14f, 5f, 18f, 19f), 1f, 1f, paint);
    }

    private void DrawActionPower(SKCanvas canvas, SKColor? tintColor)
    {
        using var paint = CreateStrokePaint(tintColor ?? SKColors.White, SvgIconConstants.PowerStrokeWidth);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.ActionPowerPath), paint);
    }

    private void DrawDialogWarning(SKCanvas canvas, SKColor? tintColor)
    {
        SKColor outerColor = tintColor ?? SKColors.White;
        SKColor detailColor = ResolveContrastingDetailColor(outerColor, SvgIconConstants.DefaultWarningDetailHex);
        using var outerPaint = CreateFillPaint(outerColor);
        using var detailPaint = CreateFillPaint(detailColor);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.DialogWarningPath), outerPaint);
        canvas.DrawRoundRect(new SKRect(11f, 9f, 13f, 15f), 1f, 1f, detailPaint);
        canvas.DrawCircle(12f, 17.6f, 1.2f, detailPaint);
    }

    private void DrawTrayOnline(SKCanvas canvas, SKColor? tintColor)
    {
        SKColor shellColor = tintColor ?? SKColor.Parse(SvgIconConstants.DefaultWhiteHex);
        SKColor barColor = tintColor ?? SKColor.Parse(SvgIconConstants.DefaultOnlineGreenHex);
        using var shellPaint = CreateStrokePaint(shellColor, SvgIconConstants.TrayStrokeWidth);
        using var capPaint = CreateFillPaint(shellColor);
        using var barPaint = CreateFillPaint(barColor);

        canvas.DrawRoundRect(new SKRect(2f, 6.5f, 19f, 17.5f), 2f, 2f, shellPaint);
        canvas.DrawRoundRect(new SKRect(20f, 10.5f, 22f, 13.5f), 1f, 1f, capPaint);
        canvas.DrawRect(new SKRect(4.4f, 9f, 7.8f, 15f), barPaint);
        canvas.DrawRect(new SKRect(8.8f, 9f, 12.2f, 15f), barPaint);
        canvas.DrawRect(new SKRect(13.2f, 9f, 16.6f, 15f), barPaint);
    }

    private void DrawTrayOnBattery(SKCanvas canvas, SKColor? tintColor)
    {
        SKColor bgColor = tintColor ?? SKColor.Parse(SvgIconConstants.DefaultOnBatteryBgHex);
        SKColor textColor = tintColor is null
            ? SKColor.Parse(SvgIconConstants.DefaultOnBatteryTextHex)
            : ResolveContrastingDetailColor(bgColor, SvgIconConstants.DefaultOnBatteryTextHex);

        using var bgPaint = CreateFillPaint(bgColor);
        using var textPaint = CreateStrokePaint(textColor, SvgIconConstants.OnBatteryTextStrokeWidth);
        canvas.DrawRoundRect(new SKRect(1.5f, 4f, 22.5f, 20f), 3f, 3f, bgPaint);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.TrayOnBatterySevenPath), textPaint);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.TrayOnBatteryThreePath), textPaint);
    }

    private void DrawTrayAvr(SKCanvas canvas, SKColor? tintColor)
    {
        SKColor shellColor = tintColor ?? SKColor.Parse(SvgIconConstants.DefaultWhiteHex);
        SKColor waveColor = tintColor ?? SKColor.Parse(SvgIconConstants.DefaultAvrWaveHex);
        using var shellPaint = CreateStrokePaint(shellColor, SvgIconConstants.TrayStrokeWidth);
        using var capPaint = CreateFillPaint(shellColor);
        using var wavePaint = CreateStrokePaint(waveColor, SvgIconConstants.TrayStrokeWidth);

        canvas.DrawRoundRect(new SKRect(2f, 6.5f, 19f, 17.5f), 2f, 2f, shellPaint);
        canvas.DrawRoundRect(new SKRect(20f, 10.5f, 22f, 13.5f), 1f, 1f, capPaint);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.TrayAvrWavePath), wavePaint);
    }

    private void DrawTrayFault(SKCanvas canvas, SKColor? tintColor)
    {
        SKColor outerColor = tintColor ?? SKColor.Parse(SvgIconConstants.DefaultFaultRedHex);
        using var outerPaint = CreateFillPaint(outerColor);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.DialogWarningPath), outerPaint);
        if (tintColor is null)
        {
            using var detailPaint = CreateFillPaint(SKColor.Parse(SvgIconConstants.DefaultFaultDetailHex));
            canvas.DrawRoundRect(new SKRect(11f, 9f, 13f, 15f), 1f, 1f, detailPaint);
            canvas.DrawCircle(12f, 17.6f, 1.2f, detailPaint);
        }
    }

    private void DrawTrayNoComm(SKCanvas canvas, SKColor? tintColor)
    {
        SKColor bodyColor = tintColor ?? SKColor.Parse(SvgIconConstants.DefaultNoCommGrayHex);
        SKColor slashColor = tintColor ?? SKColor.Parse(SvgIconConstants.DefaultWhiteHex);
        using var bodyPaint = CreateStrokePaint(bodyColor, SvgIconConstants.TrayStrokeWidth);
        using SKPathEffect dashEffect = SKPathEffect.CreateDash(
            [SvgIconConstants.NoCommDashOn, SvgIconConstants.NoCommDashOff],
            0f);
        bodyPaint.PathEffect = dashEffect;
        using var capPaint = CreateFillPaint(bodyColor);
        using var slashPaint = CreateStrokePaint(slashColor, SvgIconConstants.StandardStrokeWidth);

        canvas.DrawRoundRect(new SKRect(2f, 6.5f, 19f, 17.5f), 2f, 2f, bodyPaint);
        canvas.DrawRoundRect(new SKRect(20f, 10.5f, 22f, 13.5f), 1f, 1f, capPaint);
        canvas.DrawPath(GetOrParsePath(SvgIconConstants.TrayNoCommSlashPath), slashPaint);
    }
}

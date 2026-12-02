using System.Drawing;
using System.Drawing.Drawing2D;
using VoltTray.Poc.Shared.Telemetry;
using VoltTray.Poc.Shared.Tokens;
using VoltTray.Poc.WebView2.Interop;

namespace VoltTray.Poc.WebView2.Host;

internal sealed class TrayIconBitmapFactory : IDisposable
{
    private UpsOperationalState? _lastState;
    private int _lastBatteryPct = -1;
    private bool? _lastIsLightTaskbar;
    private int _lastSizePx;
    private Icon? _currentIcon;

    public Icon GetOrCreateIcon(UpsOperationalState state, int batteryPct, bool isLightTaskbar, int sizePx = 24)
    {
        int clampedPct = Math.Clamp(batteryPct, 0, 100);
        int clampedSize = Math.Clamp(sizePx, 16, 64);

        if (_currentIcon is not null &&
            _lastState == state &&
            _lastBatteryPct == clampedPct &&
            _lastIsLightTaskbar == isLightTaskbar &&
            _lastSizePx == clampedSize)
        {
            return _currentIcon;
        }

        Icon nextIcon = RenderIcon(state, clampedPct, isLightTaskbar, clampedSize);
        _currentIcon?.Dispose();
        _currentIcon = nextIcon;
        _lastState = state;
        _lastBatteryPct = clampedPct;
        _lastIsLightTaskbar = isLightTaskbar;
        _lastSizePx = clampedSize;
        return nextIcon;
    }

    public void Dispose()
    {
        _currentIcon?.Dispose();
        _currentIcon = null;
    }

    private static Icon RenderIcon(UpsOperationalState state, int batteryPct, bool isLightTaskbar, int sizePx)
    {
        using var bitmap = new Bitmap(sizePx, sizePx, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        float scale = sizePx / 24f;
        g.ScaleTransform(scale, scale);

        Color trackColor = isLightTaskbar ? Color.FromArgb(51, 0, 0, 0) : Color.FromArgb(61, 255, 255, 255);
        Color strokeColor = ColorTranslator.FromHtml(isLightTaskbar ? "#1E1E1E" : "#F4F4F5");
        Color accentColor = ColorTranslator.FromHtml(
            PocThemePalette.GetTrayStateColor(state, isLightTaskbar ? PocThemeMode.Light : PocThemeMode.Dark));

        var ringRect = new RectangleF(2.5f, 2.5f, 19f, 19f);
        using (var trackPen = new Pen(trackColor, 2.6f))
        {
            g.DrawEllipse(trackPen, ringRect);
        }

        float progress = state == UpsOperationalState.CommunicationsLost ? 0f : batteryPct / 100f;
        if (progress > 0f)
        {
            using var arcPen = new Pen(accentColor, 2.6f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            g.DrawArc(arcPen, ringRect, -90f, 360f * progress);
        }

        DrawCenterGlyph(g, state, accentColor, strokeColor);

        IntPtr hIcon = bitmap.GetHicon();
        try
        {
            using Icon tempIcon = Icon.FromHandle(hIcon);
            return (Icon)tempIcon.Clone();
        }
        finally
        {
            NativeUser32.DestroyIcon(hIcon);
        }
    }

    private static void DrawCenterGlyph(Graphics g, UpsOperationalState state, Color accent, Color stroke)
    {
        switch (state)
        {
            case UpsOperationalState.LineNormal:
            {
                using var brush = new SolidBrush(accent);
                PointF[] bolt =
                [
                    new(13.0f, 6.5f),
                    new(8.5f, 12.5f),
                    new(11.8f, 12.5f),
                    new(10.8f, 17.5f),
                    new(15.5f, 11.3f),
                    new(12.2f, 11.3f)
                ];
                g.FillPolygon(brush, bolt);
                break;
            }
            case UpsOperationalState.OnBattery:
            case UpsOperationalState.BatteryLow:
            {
                using var pen = new Pen(accent, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawRectangle(pen, 8.0f, 8.5f, 8.0f, 7.0f);
                g.DrawLine(pen, 11.0f, 7.2f, 13.0f, 7.2f);
                break;
            }
            case UpsOperationalState.ChargingAvr:
            {
                using var pen = new Pen(accent, 1.7f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round
                };
                PointF[] wave =
                [
                    new(7.5f, 12.0f),
                    new(9.8f, 9.5f),
                    new(12.2f, 14.5f),
                    new(14.5f, 9.5f),
                    new(16.5f, 12.0f)
                ];
                g.DrawLines(pen, wave);
                break;
            }
            case UpsOperationalState.Fault:
            {
                using var pen = new Pen(accent, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                using var dotBrush = new SolidBrush(accent);
                g.DrawLine(pen, 12.0f, 8.2f, 12.0f, 13.0f);
                g.FillEllipse(dotBrush, 11.0f, 14.6f, 2.0f, 2.0f);
                break;
            }
            case UpsOperationalState.Paused:
            {
                using var pen = new Pen(accent, 2.0f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLine(pen, 10.2f, 9.0f, 10.2f, 15.0f);
                g.DrawLine(pen, 13.8f, 9.0f, 13.8f, 15.0f);
                break;
            }
            default:
            {
                using var pen = new Pen(stroke, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLine(pen, 9.5f, 9.5f, 14.5f, 14.5f);
                g.DrawLine(pen, 14.5f, 9.5f, 9.5f, 14.5f);
                break;
            }
        }
    }
}

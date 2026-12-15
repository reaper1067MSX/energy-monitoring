using System.Diagnostics;
using VoltTray.UI.Interop;
using VoltTray.UI.Models;
using VoltTray.UI.TaskbarPill;

namespace VoltTray.Tests;

[Trait("Category", "DesktopSmoke")]
public sealed class TaskbarPillDesktopSmokeTests
{
    [Fact]
    public void UiaTaskbarElementLocator_ResolvesLiveTaskbarGeometry_WithOrderingZeroOverlapAndCleanDispose()
    {
        if (!Environment.UserInteractive)
        {
            return;
        }

        TaskbarPillGeometrySnapshot? snapshot = null;
        using (var locator = new UiaTaskbarElementLocator())
        {
            locator.RequestRefresh();
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 2000)
            {
                snapshot = locator.GetLatestSnapshot();
                if (snapshot is { ClockButtonRect: not null, ControlCenterRect: not null })
                {
                    break;
                }

                Thread.Sleep(50);
            }
        }

        if (snapshot is not { ClockButtonRect: { } clockRect, ControlCenterRect: { } controlCenterRect })
        {
            // Headless / Session 0 or non-Windows-11 taskbar without Shell_TrayWnd SystemTrayFrame elements.
            return;
        }

        Assert.True(clockRect.Width > 0 && clockRect.Height > 0);
        Assert.True(controlCenterRect.Width > 0 && controlCenterRect.Height > 0);
        Assert.True(controlCenterRect.Right <= clockRect.Left);

        var calculator = new TaskbarPillPlacementCalculator();
        var layoutSnapshot = new TaskbarPillLayoutSnapshot(
            TaskbarRect: new ViewRect(0, clockRect.Top - 2, clockRect.Right + 20, clockRect.Bottom + 2),
            TrayNotifyRect: new ViewRect(controlCenterRect.Left - 200, clockRect.Top - 2, clockRect.Right + 20, clockRect.Bottom + 2),
            StartButtonRect: null,
            WidgetRect: null,
            AppListRect: null,
            TaskbarGeometry: snapshot,
            AnchorPillNextToClock: true);

        ViewRect pillRect = calculator.Calculate(layoutSnapshot);
        Assert.False(Overlaps(pillRect, clockRect));
        Assert.False(Overlaps(pillRect, controlCenterRect));
    }

    private static bool Overlaps(ViewRect a, ViewRect b) =>
        a.Left < b.Right && a.Right > b.Left && a.Top < b.Bottom && a.Bottom > b.Top;
}

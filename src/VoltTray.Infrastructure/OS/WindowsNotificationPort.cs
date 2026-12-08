using System.Runtime.InteropServices;
using VoltTray.Core.Diagnostics;
using VoltTray.Core.Safety;

namespace VoltTray.Infrastructure.OS;

/// <summary>
/// Infrastructure adapter for Windows desktop notifications.
/// Dispatches WinRT toast notifications lazily and falls back to tray balloons on failure.
/// </summary>
public sealed class WindowsNotificationPort : INotificationPort
{
    public record NotificationRecord(string Title, string Message, NotificationSeverity Severity, DateTime Timestamp);

    private readonly INativeToastDispatcher _toastDispatcher;
    private readonly ITrayBalloonPort? _balloonPort;
    private readonly ITelemetryDiagnosticSink? _diagnosticSink;
    private readonly List<NotificationRecord> _history = new();
    private readonly object _lock = new();

    public WindowsNotificationPort()
        : this(null, null, null)
    {
    }

    internal WindowsNotificationPort(
        INativeToastDispatcher? toastDispatcher = null,
        ITrayBalloonPort? balloonPort = null,
        ITelemetryDiagnosticSink? diagnosticSink = null)
    {
        _toastDispatcher = toastDispatcher ?? new WinRtToastDispatcher();
        _balloonPort = balloonPort;
        _diagnosticSink = diagnosticSink;
        _toastDispatcher.ToastActivated += HandleToastActivated;
    }

    public IReadOnlyList<NotificationRecord> History
    {
        get
        {
            lock (_lock)
            {
                return _history.ToArray();
            }
        }
    }

    public event Action<NotificationRecord>? NotificationDispatched;
    public event Action<string>? NotificationActivated;

    public void ShowNotification(string title, string message, NotificationSeverity severity)
        => ShowNotification(title, message, severity, NotificationKind.Generic);

    public void ShowNotification(string title, string message, NotificationSeverity severity, NotificationKind kind)
    {
        var record = new NotificationRecord(title, message, severity, DateTime.UtcNow);
        lock (_lock)
        {
            _history.Add(record);
        }

        NotificationDispatched?.Invoke(record);

        try
        {
            _toastDispatcher.ShowToast(title, message, severity, kind);
        }
        catch (Exception ex) when (ex is COMException
            or PlatformNotSupportedException
            or TypeLoadException
            or FileNotFoundException
            or InvalidOperationException)
        {
            _diagnosticSink?.Record(
                ReadOnlySpan<byte>.Empty,
                null,
                null,
                $"{Win32NotificationConstants.ToastDispatchFailurePrefix}{ex.GetType().Name}: {ex.Message}");
            _balloonPort?.ShowBalloon(title, message, severity);
        }
    }

    private void HandleToastActivated(string argument) => NotificationActivated?.Invoke(argument);
}

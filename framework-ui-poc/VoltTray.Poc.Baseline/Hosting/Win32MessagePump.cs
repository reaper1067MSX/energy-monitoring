using System.Diagnostics;
using VoltTray.Poc.Baseline.Interop;

namespace VoltTray.Poc.Baseline.Hosting;

internal static class Win32MessagePump
{
    public static int Run()
    {
        Win32NativeMessage message = default;
        int status;

        while ((status = Win32User32Methods.GetMessageW(out message, 0, 0, 0)) != 0)
        {
            if (status == Win32Constants.GetMessageErrorResult)
            {
                break;
            }

            Win32User32Methods.TranslateMessage(ref message);
            Win32User32Methods.DispatchMessageW(ref message);
        }

        return (int)message.WParam;
    }

    public static void DrainPendingMessages()
    {
        while (Win32User32Methods.PeekMessageW(out Win32NativeMessage message, 0, 0, 0, Win32Constants.PmRemove))
        {
            if (message.Message == Win32Constants.WmQuit)
            {
                Win32User32Methods.PostQuitMessage((int)message.WParam);
                break;
            }

            Win32User32Methods.TranslateMessage(ref message);
            Win32User32Methods.DispatchMessageW(ref message);
        }
    }

    public static void PumpForMilliseconds(int milliseconds)
    {
        if (milliseconds <= 0)
        {
            DrainPendingMessages();
            return;
        }

        long start = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(start).TotalMilliseconds < milliseconds)
        {
            DrainPendingMessages();
            double remaining = milliseconds - Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (remaining <= 0)
            {
                break;
            }

            int sleepMs = (int)Math.Min(Win32Constants.MessagePumpSliceMs, Math.Ceiling(remaining));
            if (sleepMs > 0)
            {
                Thread.Sleep(sleepMs);
            }
        }

        DrainPendingMessages();
    }

    public static void PostQuit(int exitCode = 0)
    {
        Win32User32Methods.PostQuitMessage(exitCode);
    }
}

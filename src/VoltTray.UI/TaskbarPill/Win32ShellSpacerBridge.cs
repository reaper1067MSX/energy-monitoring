using System.IO.MemoryMappedFiles;
using System.Reflection;
using System.Runtime.InteropServices;
using VoltTray.UI.Interop;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace VoltTray.UI.TaskbarPill;

/// <summary>
/// Stages <c>VoltTray.ShellBridge.dll</c> into a versioned local app-data folder,
/// attaches to <c>Shell_TrayWnd</c> via <c>InitializeXamlDiagnosticsEx</c>,
/// and coordinates spacer width via shared memory and a named wake event.
/// </summary>
internal sealed unsafe class Win32ShellSpacerBridge : IShellSpacerBridge
{
    [StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct SharedSpacerState
    {
        public uint Magic;
        public uint Version;
        public int RequestedWidthPx;
        public int RequestedHeightPx;
        public int ActiveWidthPx;
        public int Status;
        public uint ExplorerPid;
        public uint ClientPid;
        public int LayoutKind;
        public uint Sequence;
        public int DisconnectRequested;
    }

    private readonly string _sourceDllPath;
    private readonly string _stagingRootDir;
    private readonly string _versionTag;
    private readonly object _syncLock = new();

    private MemoryMappedFile? _mmf;
    private MemoryMappedViewAccessor? _view;
    private EventWaitHandle? _wakeEvent;
    private uint _attachedExplorerPid;
    private bool _isDisposed;
    private ShellBridgeStatus _status = ShellBridgeStatus.Uninitialized;

    public Win32ShellSpacerBridge(
        string? sourceDllPath = null,
        string? stagingRootDir = null,
        string? versionTag = null)
    {
        _sourceDllPath = string.IsNullOrWhiteSpace(sourceDllPath)
            ? Path.Combine(AppContext.BaseDirectory, Win32UiConstants.ShellBridgeDllFileName)
            : sourceDllPath;

        _stagingRootDir = string.IsNullOrWhiteSpace(stagingRootDir)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Win32UiConstants.ShellBridgeAppFolderName,
                Win32UiConstants.ShellBridgeSubfolderName)
            : stagingRootDir;

        _versionTag = string.IsNullOrWhiteSpace(versionTag)
            ? (Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "1.0.0.0")
            : versionTag;
    }

    public ShellBridgeStatus Status
    {
        get
        {
            lock (_syncLock)
            {
                if (_isDisposed)
                {
                    return ShellBridgeStatus.Uninitialized;
                }

                if (_view is not null)
                {
                    _status = ReadRuntimeStatusOrDefault(_status);
                }

                return _status;
            }
        }
        private set => _status = value;
    }

    public void EnsureAttached(int requestedWidthPx, int requestedHeightPx)
    {
        lock (_syncLock)
        {
            if (_isDisposed)
            {
                return;
            }

            string? stagedDllPath = TryStageBridgeDll();
            if (stagedDllPath is null)
            {
                Status = ShellBridgeStatus.FallbackUnavailable;
                return;
            }

            HWND shellTray = FindShellTrayWindow();
            if (shellTray.IsNull)
            {
                Status = ShellBridgeStatus.FallbackUnavailable;
                return;
            }

            uint explorerPid = 0;
            PInvoke.GetWindowThreadProcessId(shellTray, &explorerPid);
            if (explorerPid == 0)
            {
                Status = ShellBridgeStatus.FallbackUnavailable;
                return;
            }

            EnsureSharedIpc();
            WriteRequestedState(requestedWidthPx, requestedHeightPx, disconnectRequested: false);

            if (_attachedExplorerPid == explorerPid && Status == ShellBridgeStatus.Active)
            {
                _wakeEvent?.Set();
                return;
            }

            int hr = InvokeInitializeXamlDiagnosticsEx(explorerPid, stagedDllPath);
            if (hr < 0)
            {
                Status = ShellBridgeStatus.FallbackConflict;
                return;
            }

            _attachedExplorerPid = explorerPid;
            _wakeEvent?.Set();
            Status = ReadRuntimeStatusOrDefault(ShellBridgeStatus.Uninitialized);
        }
    }

    public void UpdateDimensions(int requestedWidthPx, int requestedHeightPx)
    {
        lock (_syncLock)
        {
            if (_isDisposed || _view is null)
            {
                return;
            }

            WriteRequestedState(requestedWidthPx, requestedHeightPx, disconnectRequested: false);
            _wakeEvent?.Set();
            Status = ReadRuntimeStatusOrDefault(Status);
        }
    }

    public void Detach()
    {
        lock (_syncLock)
        {
            DetachLocked();
        }
    }

    public void Dispose()
    {
        lock (_syncLock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            DetachLocked();
            _wakeEvent?.Dispose();
            _wakeEvent = null;
            _view?.Dispose();
            _view = null;
            _mmf?.Dispose();
            _mmf = null;
        }
    }

    internal string? TryStageBridgeDll()
    {
        if (!File.Exists(_sourceDllPath))
        {
            return null;
        }

        try
        {
            Directory.CreateDirectory(_stagingRootDir);
            PruneOldStagingDirectories();

            string versionDir = Path.Combine(_stagingRootDir, _versionTag);
            Directory.CreateDirectory(versionDir);

            string stagedPath = Path.Combine(versionDir, Win32UiConstants.ShellBridgeDllFileName);
            if (!File.Exists(stagedPath) ||
                File.GetLastWriteTimeUtc(_sourceDllPath) > File.GetLastWriteTimeUtc(stagedPath))
            {
                File.Copy(_sourceDllPath, stagedPath, overwrite: true);
            }

            return stagedPath;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void PruneOldStagingDirectories()
    {
        foreach (string dir in Directory.GetDirectories(_stagingRootDir))
        {
            string folderName = Path.GetFileName(dir);
            if (string.Equals(folderName, _versionTag, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (IOException)
            {
                // Locked by an older Explorer instance; skip silently.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    private void EnsureSharedIpc()
    {
        _mmf ??= MemoryMappedFile.CreateOrOpen(
            Win32UiConstants.ShellBridgeSharedMemoryName,
            Marshal.SizeOf<SharedSpacerState>(),
            MemoryMappedFileAccess.ReadWrite);

        _view ??= _mmf.CreateViewAccessor(0, Marshal.SizeOf<SharedSpacerState>(), MemoryMappedFileAccess.ReadWrite);
        _wakeEvent ??= new EventWaitHandle(false, EventResetMode.AutoReset, Win32UiConstants.ShellBridgeWakeEventName);
    }

    private void WriteRequestedState(int requestedWidthPx, int requestedHeightPx, bool disconnectRequested)
    {
        if (_view is null)
        {
            return;
        }

        _view.Read(0, out SharedSpacerState state);
        state.Magic = Win32UiConstants.ShellBridgeSharedMagic;
        state.Version = Win32UiConstants.ShellBridgeSharedVersion;
        state.RequestedWidthPx = Math.Max(0, requestedWidthPx);
        state.RequestedHeightPx = Math.Max(1, requestedHeightPx);
        state.ClientPid = (uint)Environment.ProcessId;
        state.DisconnectRequested = disconnectRequested ? 1 : 0;
        _view.Write(0, ref state);
    }

    private ShellBridgeStatus ReadRuntimeStatusOrDefault(ShellBridgeStatus fallback)
    {
        if (_view is null)
        {
            return fallback;
        }

        _view.Read(0, out SharedSpacerState state);
        if (state.Magic == Win32UiConstants.ShellBridgeSharedMagic &&
            Enum.IsDefined(typeof(ShellBridgeStatus), state.Status))
        {
            return (ShellBridgeStatus)state.Status;
        }

        return fallback;
    }

    private void DetachLocked()
    {
        if (_view is not null)
        {
            WriteRequestedState(0, 0, disconnectRequested: true);
            _wakeEvent?.Set();

            long deadlineTick = Environment.TickCount64 + Win32UiConstants.ShellBridgeDetachWaitMs;
            while (Environment.TickCount64 < deadlineTick)
            {
                if (ReadRuntimeStatusOrDefault(ShellBridgeStatus.Uninitialized) == ShellBridgeStatus.Uninitialized)
                {
                    break;
                }

                Thread.Sleep(25);
            }
        }

        _attachedExplorerPid = 0;
        Status = ShellBridgeStatus.Uninitialized;
    }

    private static int InvokeInitializeXamlDiagnosticsEx(uint explorerPid, string stagedDllPath)
    {
        if (!NativeLibrary.TryLoad(Win32UiConstants.ShellBridgeXamlLibraryName, out nint xamlModule))
        {
            return unchecked((int)0x8007007E); // ERROR_MOD_NOT_FOUND
        }

        try
        {
            if (!NativeLibrary.TryGetExport(xamlModule, Win32UiConstants.ShellBridgeInitProcName, out nint procAddr))
            {
                return unchecked((int)0x8007007F); // ERROR_PROC_NOT_FOUND
            }

            var initFunc = (delegate* unmanaged[Stdcall]<char*, uint, char*, char*, Guid*, char*, int>)procAddr;
            Guid clsid = Guid.Parse(Win32UiConstants.ShellBridgeTapClsid);

            fixed (char* endpointPtr = Win32UiConstants.ShellBridgeEndpointName)
            fixed (char* tapDllPtr = stagedDllPath)
            {
                return initFunc(endpointPtr, explorerPid, null, tapDllPtr, &clsid, null);
            }
        }
        finally
        {
            NativeLibrary.Free(xamlModule);
        }
    }

    private static HWND FindShellTrayWindow()
    {
        fixed (char* pClass = Win32UiConstants.ShellTrayWndClass)
        {
            return PInvoke.FindWindow(new PCWSTR(pClass), default);
        }
    }
}

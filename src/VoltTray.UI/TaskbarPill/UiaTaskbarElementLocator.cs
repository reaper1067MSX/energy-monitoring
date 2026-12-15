using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using VoltTray.UI.Interop;
using VoltTray.UI.Models;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.WindowsAndMessaging;

namespace VoltTray.UI.TaskbarPill;

/// <summary>
/// Off-thread UI Automation locator for Windows 11 taskbar system tray elements.
/// Uses a dedicated STA thread, Explorer-scoped WinEvent hooks, single-roundtrip
/// <see cref="IUIAutomationCacheRequest"/> queries, and a blackout circuit breaker.
/// </summary>
internal sealed unsafe class UiaTaskbarElementLocator : ITaskbarElementLocator
{
    [ThreadStatic]
    private static UiaTaskbarElementLocator? t_threadInstance;

    private readonly Thread _workerThread;
    private readonly ManualResetEventSlim _readySignal = new(false);
    private readonly object _lifecycleLock = new();

    private volatile TaskbarPillGeometrySnapshot? _latestSnapshot;
    private volatile bool _isDisposed;
    private volatile bool _refreshPending = true;

    private uint _win32ThreadId;
    private HWINEVENTHOOK _winEventHook;
    private uint _hookedExplorerPid;
    private long _lastEventTick;
    private long _blackoutUntilTick;
    private int _consecutiveOverBudgetQueries;

    private IUIAutomation* _uia;
    private IUIAutomationCacheRequest* _cacheRequest;
    private IUIAutomationCondition* _targetCondition;

    public UiaTaskbarElementLocator()
    {
        _workerThread = new Thread(WorkerLoop)
        {
            Name = "VoltTray.UiaTaskbarLocator",
            IsBackground = true
        };
        _workerThread.SetApartmentState(ApartmentState.STA);
        _workerThread.Start();
    }

    public TaskbarPillGeometrySnapshot? GetLatestSnapshot() => _latestSnapshot;

    public void RequestRefresh()
    {
        if (_isDisposed)
        {
            return;
        }

        _refreshPending = true;
        uint threadId = Volatile.Read(ref _win32ThreadId);
        if (threadId != 0)
        {
            PInvoke.PostThreadMessage(threadId, Win32UiConstants.WmUiaRefresh, default, default);
        }
    }

    public void Dispose()
    {
        lock (_lifecycleLock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
        }

        _readySignal.Wait(Win32UiConstants.UiaThreadJoinTimeoutMs);
        uint threadId = Volatile.Read(ref _win32ThreadId);
        if (threadId != 0)
        {
            PInvoke.PostThreadMessage(threadId, Win32UiConstants.WmQuit, default, default);
        }

        if (_workerThread.IsAlive)
        {
            _workerThread.Join(Win32UiConstants.UiaThreadJoinTimeoutMs);
        }

        _readySignal.Dispose();
    }

    private void WorkerLoop()
    {
        t_threadInstance = this;
        Volatile.Write(ref _win32ThreadId, PInvoke.GetCurrentThreadId());

        HRESULT coInitHr = PInvoke.CoInitializeEx(null, COINIT.COINIT_APARTMENTTHREADED);
        bool comInitialized = coInitHr.Succeeded;

        try
        {
            if (comInitialized)
            {
                InitializeUiaObjects();
            }

            // Ensure a Win32 message queue exists before signaling readiness.
            PInvoke.PeekMessage(out _, default, 0, 0, PEEK_MESSAGE_REMOVE_TYPE.PM_NOREMOVE);
            _readySignal.Set();

            if (!_isDisposed && comInitialized && _uia != null)
            {
                EnsureExplorerHookAndRefresh();
            }

            while (!_isDisposed)
            {
                int getResult = PInvoke.GetMessage(out MSG msg, default, 0, 0);
                if (getResult <= 0 || msg.message == Win32UiConstants.WmQuit || _isDisposed)
                {
                    break;
                }

                if (msg.message == Win32UiConstants.WmUiaRefresh)
                {
                    DrainPendingRefresh();
                    continue;
                }

                PInvoke.TranslateMessage(&msg);
                PInvoke.DispatchMessage(&msg);

                if (_refreshPending &&
                    Environment.TickCount64 - Volatile.Read(ref _lastEventTick) >= Win32UiConstants.UiaDebounceMs)
                {
                    DrainPendingRefresh();
                }
            }
        }
        finally
        {
            UnhookExplorerEvents();
            ReleaseUiaObjects();

            if (comInitialized)
            {
                PInvoke.CoUninitialize();
            }

            t_threadInstance = null;
        }
    }

    private void DrainPendingRefresh()
    {
        _refreshPending = false;
        if (_isDisposed || _uia == null || _cacheRequest == null || _targetCondition == null)
        {
            return;
        }

        long now = Environment.TickCount64;
        if (now < _blackoutUntilTick)
        {
            return;
        }

        EnsureExplorerHookAndRefresh();
    }

    private void EnsureExplorerHookAndRefresh()
    {
        HWND shellTray = FindShellTrayWindow();
        if (shellTray.IsNull)
        {
            _latestSnapshot = null;
            UnhookExplorerEvents();
            return;
        }

        uint explorerPid = 0;
        PInvoke.GetWindowThreadProcessId(shellTray, &explorerPid);
        if (explorerPid != 0 && explorerPid != _hookedExplorerPid)
        {
            UnhookExplorerEvents();
            _winEventHook = PInvoke.SetWinEventHook(
                Win32UiConstants.EventObjectLocationChange,
                Win32UiConstants.EventObjectLocationChange,
                default,
                &StaticWinEventProc,
                explorerPid,
                0,
                Win32UiConstants.WinEventOutOfContext | Win32UiConstants.WinEventSkipOwnProcess);
            if (!_winEventHook.IsNull)
            {
                _hookedExplorerPid = explorerPid;
            }
        }

        QueryTaskbarGeometry(shellTray);
    }

    private void QueryTaskbarGeometry(HWND shellTray)
    {
        if (_uia == null || _cacheRequest == null || _targetCondition == null)
        {
            return;
        }

        long startStamp = Stopwatch.GetTimestamp();
        IUIAutomationElement* rootElement = null;
        IUIAutomationElementArray* foundElements = null;

        try
        {
            rootElement = _uia->ElementFromHandle(shellTray);
            if (rootElement == null)
            {
                return;
            }

            foundElements = rootElement->FindAllBuildCache(
                TreeScope.TreeScope_Descendants,
                _targetCondition,
                _cacheRequest);
            if (foundElements == null)
            {
                return;
            }

            int count = foundElements->Length;
            if (count <= 0)
            {
                _latestSnapshot = new TaskbarPillGeometrySnapshot(null, null, null, false);
                return;
            }

            ViewRect? clockRect = null;
            ViewRect? controlCenterRect = null;
            ViewRect? spacerRect = null;
            ViewRect? fallbackClockRect = null;
            List<ViewRect>? fallbackControlCandidates = null;

            for (int i = 0; i < count; i++)
            {
                IUIAutomationElement* item = foundElements->GetElement(i);
                if (item == null)
                {
                    continue;
                }

                try
                {
                    BSTR automationIdBstr = item->CachedAutomationId;
                    BSTR classNameBstr = item->CachedClassName;
                    try
                    {
                        string automationId = automationIdBstr.Value != null ? automationIdBstr.ToString() : string.Empty;
                        string className = classNameBstr.Value != null ? classNameBstr.ToString() : string.Empty;
                        RECT bounds = item->CachedBoundingRectangle;
                        ViewRect rect = new(bounds.left, bounds.top, bounds.right, bounds.bottom);

                        if (string.Equals(automationId, Win32UiConstants.ClockButtonAutomationId, StringComparison.Ordinal))
                        {
                            clockRect = rect;
                        }
                        else if (string.Equals(automationId, Win32UiConstants.ControlCenterButtonAutomationId, StringComparison.Ordinal))
                        {
                            controlCenterRect = rect;
                        }
                        else if (string.Equals(automationId, Win32UiConstants.ClockSpacerAutomationId, StringComparison.Ordinal))
                        {
                            spacerRect = rect;
                        }
                        else if (string.Equals(className, Win32UiConstants.ClockOmniButtonLeftClassName, StringComparison.Ordinal))
                        {
                            if (fallbackClockRect is null || rect.Right > fallbackClockRect.Value.Right)
                            {
                                fallbackClockRect = rect;
                            }
                        }
                        else if (rect.Width > 0 &&
                                 (string.Equals(className, Win32UiConstants.ControlCenterOmniButtonRightClassName, StringComparison.Ordinal) ||
                                  string.Equals(className, Win32UiConstants.ControlCenterAccentButtonClassName, StringComparison.Ordinal) ||
                                  string.Equals(className, Win32UiConstants.SystemTrayNormalButtonClassName, StringComparison.Ordinal)))
                        {
                            fallbackControlCandidates ??= new List<ViewRect>(4);
                            fallbackControlCandidates.Add(rect);
                        }
                    }
                    finally
                    {
                        if (automationIdBstr.Value != null)
                        {
                            PInvoke.SysFreeString(automationIdBstr);
                        }

                        if (classNameBstr.Value != null)
                        {
                            PInvoke.SysFreeString(classNameBstr);
                        }
                    }
                }
                finally
                {
                    item->Release();
                }
            }

            clockRect ??= fallbackClockRect;
            if (controlCenterRect is null && clockRect is { } resolvedClock && fallbackControlCandidates is { Count: > 0 })
            {
                foreach (ViewRect candidate in fallbackControlCandidates)
                {
                    if (candidate.Right <= resolvedClock.Left &&
                        (controlCenterRect is null || candidate.Right > controlCenterRect.Value.Right))
                    {
                        controlCenterRect = candidate;
                    }
                }
            }

            bool isSpacerActive = spacerRect is { Width: > 0 };
            _latestSnapshot = new TaskbarPillGeometrySnapshot(
                clockRect,
                controlCenterRect,
                spacerRect,
                isSpacerActive);
        }
        catch (COMException)
        {
            // Transient Explorer restart or COM disconnection; keep last valid snapshot or fallback.
        }
        finally
        {
            if (foundElements != null)
            {
                foundElements->Release();
            }

            if (rootElement != null)
            {
                rootElement->Release();
            }

            double elapsedMs = Stopwatch.GetElapsedTime(startStamp).TotalMilliseconds;
            if (elapsedMs > Win32UiConstants.UiaQueryBudgetMs)
            {
                _consecutiveOverBudgetQueries++;
                if (_consecutiveOverBudgetQueries >= Win32UiConstants.UiaMaxConsecutiveOverBudgetQueries)
                {
                    _blackoutUntilTick = Environment.TickCount64 + Win32UiConstants.UiaBlackoutCooldownMs;
                    _consecutiveOverBudgetQueries = 0;
                }
            }
            else
            {
                _consecutiveOverBudgetQueries = 0;
            }
        }
    }

    private void InitializeUiaObjects()
    {
        try
        {
            Guid clsid = typeof(CUIAutomation).GUID;
            Guid iid = typeof(IUIAutomation).GUID;
            void* uiaPtr = null;
            HRESULT hr = PInvoke.CoCreateInstance(&clsid, null, CLSCTX.CLSCTX_INPROC_SERVER, &iid, &uiaPtr);
            if (hr.Failed || uiaPtr == null)
            {
                return;
            }

            _uia = (IUIAutomation*)uiaPtr;

            IUIAutomationCacheRequest* cacheRequest = _uia->CreateCacheRequest();
            if (cacheRequest == null)
            {
                ReleaseUiaObjects();
                return;
            }

            cacheRequest->AddProperty(UIA_PROPERTY_ID.UIA_AutomationIdPropertyId);
            cacheRequest->AddProperty(UIA_PROPERTY_ID.UIA_ClassNamePropertyId);
            cacheRequest->AddProperty(UIA_PROPERTY_ID.UIA_BoundingRectanglePropertyId);
            cacheRequest->TreeScope = TreeScope.TreeScope_Element;
            _cacheRequest = cacheRequest;

            IUIAutomationCondition* clockCond = CreateAutomationIdCondition(Win32UiConstants.ClockButtonAutomationId);
            IUIAutomationCondition* controlCond = CreateAutomationIdCondition(Win32UiConstants.ControlCenterButtonAutomationId);
            IUIAutomationCondition* spacerCond = CreateAutomationIdCondition(Win32UiConstants.ClockSpacerAutomationId);
            IUIAutomationCondition* trayIconCond = CreateAutomationIdCondition(Win32UiConstants.SystemTrayIconAutomationId);

            if (clockCond == null || controlCond == null || spacerCond == null || trayIconCond == null)
            {
                if (clockCond != null) clockCond->Release();
                if (controlCond != null) controlCond->Release();
                if (spacerCond != null) spacerCond->Release();
                if (trayIconCond != null) trayIconCond->Release();
                ReleaseUiaObjects();
                return;
            }

            IUIAutomationCondition* pairCond = _uia->CreateOrCondition(clockCond, controlCond);
            clockCond->Release();
            controlCond->Release();

            if (pairCond == null)
            {
                spacerCond->Release();
                trayIconCond->Release();
                ReleaseUiaObjects();
                return;
            }

            IUIAutomationCondition* trioCond = _uia->CreateOrCondition(pairCond, spacerCond);
            pairCond->Release();
            spacerCond->Release();

            if (trioCond == null)
            {
                trayIconCond->Release();
                ReleaseUiaObjects();
                return;
            }

            IUIAutomationCondition* allCond = _uia->CreateOrCondition(trioCond, trayIconCond);
            trioCond->Release();
            trayIconCond->Release();

            if (allCond == null)
            {
                ReleaseUiaObjects();
                return;
            }

            _targetCondition = allCond;
        }
        catch (COMException)
        {
            ReleaseUiaObjects();
        }
    }

    private IUIAutomationCondition* CreateAutomationIdCondition(string automationId)
    {
        if (_uia == null)
        {
            return null;
        }

        BSTR bstr = default;
        fixed (char* ptr = automationId)
        {
            bstr = PInvoke.SysAllocString(ptr);
        }

        if (bstr.Value == null)
        {
            return null;
        }

        try
        {
            VARIANT value = default;
            value.Anonymous.Anonymous.vt = VARENUM.VT_BSTR;
            value.Anonymous.Anonymous.Anonymous.bstrVal = bstr;

            return _uia->CreatePropertyCondition(UIA_PROPERTY_ID.UIA_AutomationIdPropertyId, value);
        }
        finally
        {
            PInvoke.SysFreeString(bstr);
        }
    }

    private void ReleaseUiaObjects()
    {
        if (_targetCondition != null)
        {
            _targetCondition->Release();
            _targetCondition = null;
        }

        if (_cacheRequest != null)
        {
            _cacheRequest->Release();
            _cacheRequest = null;
        }

        if (_uia != null)
        {
            _uia->Release();
            _uia = null;
        }
    }

    private void UnhookExplorerEvents()
    {
        if (!_winEventHook.IsNull)
        {
            PInvoke.UnhookWinEvent(_winEventHook);
            _winEventHook = default;
        }

        _hookedExplorerPid = 0;
    }

    private static HWND FindShellTrayWindow()
    {
        fixed (char* pClass = Win32UiConstants.ShellTrayWndClass)
        {
            return PInvoke.FindWindow(new PCWSTR(pClass), default);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static void StaticWinEventProc(
        HWINEVENTHOOK hWinEventHook,
        uint @event,
        HWND hwnd,
        int idObject,
        int idChild,
        uint idEventThread,
        uint dwmsEventTime)
    {
        UiaTaskbarElementLocator? instance = t_threadInstance;
        if (instance == null || instance._isDisposed)
        {
            return;
        }

        Volatile.Write(ref instance._lastEventTick, Environment.TickCount64);
        instance._refreshPending = true;
    }
}

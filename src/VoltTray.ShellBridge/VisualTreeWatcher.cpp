#include "VisualTreeWatcher.h"

#include <algorithm>
#include <cmath>
#include <winrt/Windows.Foundation.Collections.h>
#include <winrt/Windows.UI.h>
#include <winrt/Windows.UI.Xaml.Automation.h>
#include <winrt/Windows.UI.Xaml.Automation.Peers.h>
#include <winrt/Windows.UI.Xaml.Media.h>

namespace xaml = winrt::Windows::UI::Xaml;
namespace controls = winrt::Windows::UI::Xaml::Controls;

namespace VoltTray::ShellBridge
{
    extern std::atomic<long> g_activeObjects;

    VisualTreeWatcher::VisualTreeWatcher()
    {
        g_activeObjects.fetch_add(1, std::memory_order_relaxed);
    }

    VisualTreeWatcher::~VisualTreeWatcher()
    {
        StopWorkerThread();
        CloseSharedHandles();

        std::lock_guard<std::mutex> lock(m_siteMutex);
        if (m_visualTreeService)
        {
            m_visualTreeService->Release();
            m_visualTreeService = nullptr;
        }
        if (m_xamlDiagnostics)
        {
            m_xamlDiagnostics->Release();
            m_xamlDiagnostics = nullptr;
        }
        if (m_site)
        {
            m_site->Release();
            m_site = nullptr;
        }

        g_activeObjects.fetch_sub(1, std::memory_order_relaxed);
    }

    HRESULT STDMETHODCALLTYPE VisualTreeWatcher::QueryInterface(REFIID riid, void** ppvObject)
    {
        if (!ppvObject)
        {
            return E_POINTER;
        }

        if (riid == __uuidof(IUnknown) || riid == __uuidof(IObjectWithSite))
        {
            *ppvObject = static_cast<IObjectWithSite*>(this);
            AddRef();
            return S_OK;
        }

        if (riid == __uuidof(IVisualTreeServiceCallback) || riid == __uuidof(IVisualTreeServiceCallback2))
        {
            *ppvObject = static_cast<IVisualTreeServiceCallback2*>(this);
            AddRef();
            return S_OK;
        }

        *ppvObject = nullptr;
        return E_NOINTERFACE;
    }

    ULONG STDMETHODCALLTYPE VisualTreeWatcher::AddRef()
    {
        return m_refCount.fetch_add(1, std::memory_order_relaxed) + 1;
    }

    ULONG STDMETHODCALLTYPE VisualTreeWatcher::Release()
    {
        ULONG count = m_refCount.fetch_sub(1, std::memory_order_acq_rel) - 1;
        if (count == 0)
        {
            delete this;
        }
        return count;
    }

    HRESULT STDMETHODCALLTYPE VisualTreeWatcher::SetSite(IUnknown* pUnkSite)
    {
        StopWorkerThread();

        IVisualTreeService3* serviceToAdvise = nullptr;
        {
            std::lock_guard<std::mutex> lock(m_siteMutex);
            if (m_visualTreeService)
            {
                m_visualTreeService->UnadviseVisualTreeChange(this);
                m_visualTreeService->Release();
                m_visualTreeService = nullptr;
            }
            if (m_xamlDiagnostics)
            {
                m_xamlDiagnostics->Release();
                m_xamlDiagnostics = nullptr;
            }
            if (m_site)
            {
                m_site->Release();
                m_site = nullptr;
            }

            if (pUnkSite)
            {
                m_site = pUnkSite;
                m_site->AddRef();
                pUnkSite->QueryInterface(__uuidof(IXamlDiagnostics), reinterpret_cast<void**>(&m_xamlDiagnostics));
                if (SUCCEEDED(pUnkSite->QueryInterface(__uuidof(IVisualTreeService3), reinterpret_cast<void**>(&m_visualTreeService))) &&
                    m_visualTreeService)
                {
                    serviceToAdvise = m_visualTreeService;
                    serviceToAdvise->AddRef();
                }
            }
        }

        if (serviceToAdvise)
        {
            EnsureSharedHandles();
            StartWorkerThread();
            HRESULT adviseHr = serviceToAdvise->AdviseVisualTreeChange(this);
            serviceToAdvise->Release();
            if (FAILED(adviseHr))
            {
                UpdateSharedState(BridgeRuntimeStatus::FallbackConflict, BridgeLayoutKind::Unknown, 0);
            }
        }

        return S_OK;
    }

    HRESULT STDMETHODCALLTYPE VisualTreeWatcher::GetSite(REFIID riid, void** ppvSite)
    {
        if (!ppvSite)
        {
            return E_POINTER;
        }

        std::lock_guard<std::mutex> lock(m_siteMutex);
        if (!m_site)
        {
            *ppvSite = nullptr;
            return E_FAIL;
        }

        return m_site->QueryInterface(riid, ppvSite);
    }

    HRESULT STDMETHODCALLTYPE VisualTreeWatcher::OnVisualTreeChange(
        ParentChildRelation /*relation*/,
        VisualElement element,
        VisualMutationType mutationType)
    {
        if (mutationType != Add || m_stopping.load(std::memory_order_acquire))
        {
            return S_OK;
        }

        IXamlDiagnostics* diagnostics = nullptr;
        {
            std::lock_guard<std::mutex> lock(m_siteMutex);
            if (m_xamlDiagnostics)
            {
                diagnostics = m_xamlDiagnostics;
                diagnostics->AddRef();
            }
        }

        if (!diagnostics)
        {
            return S_OK;
        }

        try
        {
            winrt::Windows::Foundation::IInspectable inspectable{ nullptr };
            HRESULT hr = diagnostics->GetIInspectableFromHandle(
                element.Handle,
                reinterpret_cast<IInspectable**>(winrt::put_abi(inspectable)));
            diagnostics->Release();
            diagnostics = nullptr;

            if (FAILED(hr) || !inspectable)
            {
                return S_OK;
            }

            if (auto fe = inspectable.try_as<xaml::FrameworkElement>())
            {
                auto name = fe.Name();
                auto automationId = xaml::Automation::AutomationProperties::GetAutomationId(fe);
                auto className = winrt::get_class_name(inspectable);
                if (name == kClockButtonName ||
                    automationId == kClockButtonName ||
                    className == L"SystemTray.OmniButtonLeft")
                {
                    TryAttachToClockButton(fe);
                }
            }
        }
        catch (...)
        {
            if (diagnostics)
            {
                diagnostics->Release();
            }
        }

        return S_OK;
    }

    HRESULT STDMETHODCALLTYPE VisualTreeWatcher::OnElementStateChanged(
        InstanceHandle /*element*/,
        VisualElementState /*elementState*/,
        LPCWSTR /*context*/)
    {
        return S_OK;
    }

    void VisualTreeWatcher::TryAttachToClockButton(xaml::FrameworkElement const& clockButton)
    {
        if (m_sharedState && m_sharedState->Magic == kSharedMagic && m_sharedState->DisconnectRequested != 0)
        {
            return;
        }

        xaml::DependencyObject current = clockButton;
        controls::Panel panel{ nullptr };
        xaml::FrameworkElement anchorChild{ nullptr };

        for (int depth = 0; depth < 6 && current; ++depth)
        {
            auto parentObj = xaml::Media::VisualTreeHelper::GetParent(current);
            if (!parentObj)
            {
                if (auto curFe = current.try_as<xaml::FrameworkElement>())
                {
                    parentObj = curFe.Parent();
                }
            }

            if (!parentObj)
            {
                break;
            }

            if (auto candidatePanel = parentObj.try_as<controls::Panel>())
            {
                panel = candidatePanel;
                anchorChild = current.try_as<xaml::FrameworkElement>();
                break;
            }

            current = parentObj;
        }

        if (!panel || !anchorChild)
        {
            return;
        }

        double scale = ResolveRasterizationScale(clockButton);
        int requestedWidthPx = 0;
        int requestedHeightPx = 34;
        if (m_sharedState && m_sharedState->Magic == kSharedMagic)
        {
            requestedWidthPx = m_sharedState->RequestedWidthPx;
            requestedHeightPx = m_sharedState->RequestedHeightPx > 0 ? m_sharedState->RequestedHeightPx : 34;
        }

        double widthDip = std::max(0.0, static_cast<double>(requestedWidthPx) / scale);
        double heightDip = std::max(1.0, static_cast<double>(requestedHeightPx) / scale);

        std::lock_guard<std::mutex> uiLock(m_uiMutex);

        for (auto const& existing : m_spacers)
        {
            if (auto trackedPanel = existing.ParentPanel.get())
            {
                if (trackedPanel == panel)
                {
                    return;
                }
            }
        }

        auto children = panel.Children();
        uint32_t childCount = children.Size();
        uint32_t clockIndex = childCount;
        controls::Border existingSpacer{ nullptr };
        bool hasPrimaryTraySibling = clockButton.Name() == kClockButtonName;

        for (uint32_t i = 0; i < childCount; ++i)
        {
            auto childObj = children.GetAt(i);
            if (auto childFe = childObj.try_as<xaml::FrameworkElement>())
            {
                if (childFe == anchorChild)
                {
                    clockIndex = i;
                }
                else if (childFe.Name() == kSpacerName)
                {
                    existingSpacer = childFe.try_as<controls::Border>();
                }
                else
                {
                    auto childClass = winrt::get_class_name(childObj);
                    if (childClass == L"SystemTray.AccentButton" ||
                        childClass == L"SystemTray.OmniButtonRight" ||
                        childClass == L"SystemTray.ShowDesktopButton")
                    {
                        hasPrimaryTraySibling = true;
                    }
                }
            }
        }

        if (!hasPrimaryTraySibling || clockIndex >= childCount)
        {
            return;
        }

        controls::Border spacer = existingSpacer;
        if (!spacer)
        {
            spacer = controls::Border();
            spacer.Name(kSpacerName);
            xaml::Automation::AutomationProperties::SetName(spacer, kSpacerName);
            xaml::Automation::AutomationProperties::SetAutomationId(spacer, kSpacerName);
            xaml::Automation::AutomationProperties::SetAccessibilityView(
                spacer,
                xaml::Automation::Peers::AccessibilityView::Control);
            spacer.IsHitTestVisible(false);
            spacer.Background(xaml::Media::SolidColorBrush(winrt::Windows::UI::Colors::Transparent()));
            spacer.VerticalAlignment(xaml::VerticalAlignment::Stretch);
        }

        spacer.Visibility(xaml::Visibility::Visible);
        spacer.Width(widthDip);
        spacer.Height(heightDip);

        int32_t insertedGridColumn = -1;
        BridgeLayoutKind layoutKind = BridgeLayoutKind::Unknown;
        if (auto stack = panel.try_as<controls::StackPanel>())
        {
            layoutKind = BridgeLayoutKind::StackPanel;
            if (!existingSpacer)
            {
                stack.Children().InsertAt(clockIndex, spacer);
            }
        }
        else if (auto grid = panel.try_as<controls::Grid>())
        {
            layoutKind = BridgeLayoutKind::Grid;
            if (!existingSpacer)
            {
                int32_t clockCol = controls::Grid::GetColumn(anchorChild);
                insertedGridColumn = clockCol;
                auto colDefs = grid.ColumnDefinitions();
                controls::ColumnDefinition spacerCol;
                spacerCol.Width(xaml::GridLengthHelper::Auto());
                if (static_cast<uint32_t>(clockCol) <= colDefs.Size())
                {
                    colDefs.InsertAt(static_cast<uint32_t>(clockCol), spacerCol);
                }
                else
                {
                    colDefs.Append(spacerCol);
                }

                for (uint32_t i = 0; i < childCount; ++i)
                {
                    if (auto childFe = children.GetAt(i).try_as<xaml::FrameworkElement>())
                    {
                        int32_t col = controls::Grid::GetColumn(childFe);
                        if (col >= clockCol)
                        {
                            controls::Grid::SetColumn(childFe, col + 1);
                        }
                    }
                }

                controls::Grid::SetColumn(spacer, clockCol);
                controls::Grid::SetRow(spacer, controls::Grid::GetRow(anchorChild));
                grid.Children().Append(spacer);
            }
            else
            {
                insertedGridColumn = controls::Grid::GetColumn(existingSpacer);
            }
        }
        else
        {
            UpdateSharedState(BridgeRuntimeStatus::FallbackConflict, BridgeLayoutKind::Unknown, 0);
            return;
        }

        SpacerEntry entry;
        entry.Spacer = spacer;
        entry.ParentPanel = panel;
        entry.ClockButton = clockButton;
        entry.DispatcherQueue = winrt::Windows::System::DispatcherQueue::GetForCurrentThread();
        entry.CoreDispatcher = clockButton.Dispatcher();
        entry.LayoutKind = layoutKind;
        entry.InsertedGridColumn = insertedGridColumn;
        m_spacers.push_back(std::move(entry));

        m_lastScale = scale;
        m_attached.store(true, std::memory_order_release);

        int32_t activePx = static_cast<int32_t>(std::lround(widthDip * scale));
        UpdateSharedState(BridgeRuntimeStatus::Active, layoutKind, activePx);
    }

    double VisualTreeWatcher::ResolveRasterizationScale(xaml::FrameworkElement const& element) const
    {
        try
        {
            if (auto root = element.XamlRoot())
            {
                double scale = root.RasterizationScale();
                if (scale > 0.1)
                {
                    return scale;
                }
            }
        }
        catch (...)
        {
        }

        return 1.0;
    }

    void VisualTreeWatcher::DispatchToEntry(
        winrt::Windows::System::DispatcherQueue const& dq,
        winrt::Windows::UI::Core::CoreDispatcher const& cd,
        std::function<void()> work)
    {
        if (dq)
        {
            bool enqueued = false;
            try
            {
                enqueued = dq.TryEnqueue([fn = work]()
                {
                    try { fn(); } catch (...) {}
                });
            }
            catch (...)
            {
            }

            if (enqueued)
            {
                return;
            }
        }

        if (cd)
        {
            try
            {
                cd.RunAsync(
                    winrt::Windows::UI::Core::CoreDispatcherPriority::Normal,
                    [fn = std::move(work)]()
                    {
                        try { fn(); } catch (...) {}
                    });
            }
            catch (...)
            {
            }
        }
    }

    void VisualTreeWatcher::ApplyCurrentSpacerWidth()
    {
        if (!m_sharedState || m_sharedState->Magic != kSharedMagic)
        {
            return;
        }

        int32_t requestedPx = m_sharedState->RequestedWidthPx;
        int32_t requestedHeightPx = m_sharedState->RequestedHeightPx > 0 ? m_sharedState->RequestedHeightPx : 34;

        std::vector<SpacerEntry> entries;
        {
            std::lock_guard<std::mutex> lock(m_uiMutex);
            entries = m_spacers;
        }

        for (auto const& entry : entries)
        {
            auto spacer = entry.Spacer;
            auto layoutKind = entry.LayoutKind;
            DispatchToEntry(entry.DispatcherQueue, entry.CoreDispatcher, [this, spacer, layoutKind, requestedPx, requestedHeightPx]()
            {
                if (!m_attached.load(std::memory_order_acquire) ||
                    (m_sharedState && m_sharedState->Magic == kSharedMagic && m_sharedState->DisconnectRequested != 0))
                {
                    return;
                }

                if (!spacer)
                {
                    return;
                }

                double scale = ResolveRasterizationScale(spacer);
                double widthDip = std::max(0.0, static_cast<double>(requestedPx) / scale);
                double heightDip = std::max(1.0, static_cast<double>(requestedHeightPx) / scale);
                spacer.Visibility(xaml::Visibility::Visible);
                spacer.Width(widthDip);
                spacer.Height(heightDip);

                int32_t activePx = static_cast<int32_t>(std::lround(widthDip * scale));
                UpdateSharedState(BridgeRuntimeStatus::Active, layoutKind, activePx);
            });
        }
    }

    void VisualTreeWatcher::RemoveSpacerFromTree()
    {
        std::vector<SpacerEntry> entries;
        {
            std::lock_guard<std::mutex> lock(m_uiMutex);
            entries.swap(m_spacers);
        }

        m_attached.store(false, std::memory_order_release);

        for (auto const& entry : entries)
        {
            HANDLE doneEvent = CreateEventW(nullptr, TRUE, FALSE, nullptr);
            DispatchToEntry(entry.DispatcherQueue, entry.CoreDispatcher, [entry, doneEvent]()
            {
                try
                {
                    if (entry.Spacer)
                    {
                        entry.Spacer.Width(0.0);
                        entry.Spacer.Visibility(xaml::Visibility::Collapsed);

                        if (auto panel = entry.ParentPanel.get())
                        {
                            uint32_t idx = 0;
                            if (panel.Children().IndexOf(entry.Spacer, idx))
                            {
                                panel.Children().RemoveAt(idx);
                            }

                            if (entry.LayoutKind == BridgeLayoutKind::Grid && entry.InsertedGridColumn >= 0)
                            {
                                if (auto grid = panel.try_as<controls::Grid>())
                                {
                                    auto children = grid.Children();
                                    uint32_t childCount = children.Size();
                                    for (uint32_t i = 0; i < childCount; ++i)
                                    {
                                        if (auto childFe = children.GetAt(i).try_as<xaml::FrameworkElement>())
                                        {
                                            int32_t col = controls::Grid::GetColumn(childFe);
                                            if (col > entry.InsertedGridColumn)
                                            {
                                                controls::Grid::SetColumn(childFe, col - 1);
                                            }
                                        }
                                    }

                                    auto colDefs = grid.ColumnDefinitions();
                                    if (static_cast<uint32_t>(entry.InsertedGridColumn) < colDefs.Size())
                                    {
                                        colDefs.RemoveAt(static_cast<uint32_t>(entry.InsertedGridColumn));
                                    }
                                }
                            }

                            panel.UpdateLayout();
                        }
                    }
                }
                catch (...)
                {
                }

                if (doneEvent)
                {
                    SetEvent(doneEvent);
                }
            });

            if (doneEvent)
            {
                WaitForSingleObject(doneEvent, 300);
                CloseHandle(doneEvent);
            }
        }

        UpdateSharedState(BridgeRuntimeStatus::Uninitialized, BridgeLayoutKind::Unknown, 0);
    }

    void VisualTreeWatcher::StartWorkerThread()
    {
        m_stopping.store(false, std::memory_order_release);
        if (!m_workerThread.joinable())
        {
            m_workerThread = std::thread(&VisualTreeWatcher::WorkerLoop, this);
        }
    }

    void VisualTreeWatcher::StopWorkerThread()
    {
        m_stopping.store(true, std::memory_order_release);
        if (m_wakeEvent)
        {
            SetEvent(m_wakeEvent);
        }
        if (m_workerThread.joinable())
        {
            m_workerThread.join();
        }
    }

    void VisualTreeWatcher::WorkerLoop()
    {
        bool apartmentInitialized = false;
        try
        {
            winrt::init_apartment(winrt::apartment_type::multi_threaded);
            apartmentInitialized = true;
        }
        catch (...)
        {
        }

        while (!m_stopping.load(std::memory_order_acquire))
        {
            if (m_wakeEvent)
            {
                WaitForSingleObject(m_wakeEvent, 500);
            }
            else
            {
                Sleep(500);
            }

            if (m_stopping.load(std::memory_order_acquire))
            {
                break;
            }

            if (!m_sharedState || m_sharedState->Magic != kSharedMagic)
            {
                continue;
            }

            uint32_t clientPid = m_sharedState->ClientPid;
            if (clientPid != 0 && clientPid != m_trackedClientPid)
            {
                if (m_clientProcessHandle)
                {
                    CloseHandle(m_clientProcessHandle);
                    m_clientProcessHandle = nullptr;
                }
                m_clientProcessHandle = OpenProcess(SYNCHRONIZE, FALSE, clientPid);
                m_trackedClientPid = clientPid;
            }

            bool clientExited = false;
            if (m_clientProcessHandle)
            {
                DWORD waitRes = WaitForSingleObject(m_clientProcessHandle, 0);
                if (waitRes == WAIT_OBJECT_0)
                {
                    clientExited = true;
                }
            }

            if (m_sharedState->DisconnectRequested != 0 || clientExited)
            {
                if (m_attached.load(std::memory_order_acquire))
                {
                    RemoveSpacerFromTree();
                }
                if (m_clientProcessHandle)
                {
                    CloseHandle(m_clientProcessHandle);
                    m_clientProcessHandle = nullptr;
                    m_trackedClientPid = 0;
                }
                continue;
            }

            if (m_attached.load(std::memory_order_acquire))
            {
                ApplyCurrentSpacerWidth();
            }
        }

        if (apartmentInitialized)
        {
            winrt::uninit_apartment();
        }
    }

    void VisualTreeWatcher::EnsureSharedHandles()
    {
        if (!m_mappingHandle)
        {
            m_mappingHandle = CreateFileMappingW(
                INVALID_HANDLE_VALUE,
                nullptr,
                PAGE_READWRITE,
                0,
                sizeof(SharedSpacerState),
                kSharedMemoryName);
            if (m_mappingHandle)
            {
                m_sharedState = static_cast<SharedSpacerState*>(MapViewOfFile(
                    m_mappingHandle,
                    FILE_MAP_ALL_ACCESS,
                    0,
                    0,
                    sizeof(SharedSpacerState)));
                if (m_sharedState && m_sharedState->Magic != kSharedMagic)
                {
                    m_sharedState->Magic = kSharedMagic;
                    m_sharedState->Version = kSharedVersion;
                }
            }
        }

        if (!m_wakeEvent)
        {
            m_wakeEvent = CreateEventW(nullptr, FALSE, FALSE, kWakeEventName);
        }
    }

    void VisualTreeWatcher::CloseSharedHandles()
    {
        if (m_clientProcessHandle)
        {
            CloseHandle(m_clientProcessHandle);
            m_clientProcessHandle = nullptr;
            m_trackedClientPid = 0;
        }
        if (m_sharedState)
        {
            UnmapViewOfFile(m_sharedState);
            m_sharedState = nullptr;
        }
        if (m_mappingHandle)
        {
            CloseHandle(m_mappingHandle);
            m_mappingHandle = nullptr;
        }
        if (m_wakeEvent)
        {
            CloseHandle(m_wakeEvent);
            m_wakeEvent = nullptr;
        }
    }

    void VisualTreeWatcher::UpdateSharedState(
        BridgeRuntimeStatus status,
        BridgeLayoutKind layoutKind,
        int32_t activeWidthPx)
    {
        if (!m_sharedState)
        {
            return;
        }

        m_sharedState->Magic = kSharedMagic;
        m_sharedState->Version = kSharedVersion;
        m_sharedState->ExplorerPid = GetCurrentProcessId();
        m_sharedState->Status = static_cast<int32_t>(status);
        m_sharedState->LayoutKind = static_cast<int32_t>(layoutKind);
        m_sharedState->ActiveWidthPx = activeWidthPx;
        InterlockedIncrement(reinterpret_cast<volatile LONG*>(&m_sharedState->Sequence));
    }
}

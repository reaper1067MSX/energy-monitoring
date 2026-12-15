#pragma once

#include <atomic>
#include <functional>
#include <mutex>
#include <thread>
#include <vector>
#include <windows.h>
#ifdef GetCurrentTime
#undef GetCurrentTime
#endif
#include <ocidl.h>
#include <xamlOM.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.System.h>
#include <winrt/Windows.UI.Core.h>
#include <winrt/Windows.UI.Xaml.h>
#include <winrt/Windows.UI.Xaml.Controls.h>

#include "SharedSpacerState.h"

namespace VoltTray::ShellBridge
{
    struct SpacerEntry
    {
        winrt::Windows::UI::Xaml::Controls::Border Spacer{ nullptr };
        winrt::weak_ref<winrt::Windows::UI::Xaml::Controls::Panel> ParentPanel;
        winrt::weak_ref<winrt::Windows::UI::Xaml::FrameworkElement> ClockButton;
        winrt::Windows::System::DispatcherQueue DispatcherQueue{ nullptr };
        winrt::Windows::UI::Core::CoreDispatcher CoreDispatcher{ nullptr };
        BridgeLayoutKind LayoutKind{ BridgeLayoutKind::Unknown };
        int32_t InsertedGridColumn{ -1 };
    };

    class VisualTreeWatcher final :
        public IObjectWithSite,
        public IVisualTreeServiceCallback2
    {
    public:
        VisualTreeWatcher();
        ~VisualTreeWatcher();

        // IUnknown
        HRESULT STDMETHODCALLTYPE QueryInterface(REFIID riid, void** ppvObject) override;
        ULONG STDMETHODCALLTYPE AddRef() override;
        ULONG STDMETHODCALLTYPE Release() override;

        // IObjectWithSite
        HRESULT STDMETHODCALLTYPE SetSite(IUnknown* pUnkSite) override;
        HRESULT STDMETHODCALLTYPE GetSite(REFIID riid, void** ppvSite) override;

        // IVisualTreeServiceCallback
        HRESULT STDMETHODCALLTYPE OnVisualTreeChange(
            ParentChildRelation relation,
            VisualElement element,
            VisualMutationType mutationType) override;

        // IVisualTreeServiceCallback2
        HRESULT STDMETHODCALLTYPE OnElementStateChanged(
            InstanceHandle element,
            VisualElementState elementState,
            LPCWSTR context) override;

    private:
        void StartWorkerThread();
        void StopWorkerThread();
        void WorkerLoop();
        void EnsureSharedHandles();
        void CloseSharedHandles();
        void ApplyCurrentSpacerWidth();
        void RemoveSpacerFromTree();
        static void DispatchToEntry(
            winrt::Windows::System::DispatcherQueue const& dq,
            winrt::Windows::UI::Core::CoreDispatcher const& cd,
            std::function<void()> work);
        void TryAttachToClockButton(winrt::Windows::UI::Xaml::FrameworkElement const& clockButton);
        double ResolveRasterizationScale(winrt::Windows::UI::Xaml::FrameworkElement const& element) const;
        void UpdateSharedState(BridgeRuntimeStatus status, BridgeLayoutKind layoutKind, int32_t activeWidthPx);

        std::atomic<ULONG> m_refCount{ 1 };
        std::atomic<bool> m_stopping{ false };
        std::atomic<bool> m_attached{ false };

        std::mutex m_siteMutex;
        IUnknown* m_site{ nullptr };
        IXamlDiagnostics* m_xamlDiagnostics{ nullptr };
        IVisualTreeService3* m_visualTreeService{ nullptr };

        std::mutex m_uiMutex;
        std::vector<SpacerEntry> m_spacers;
        double m_lastScale{ 1.0 };

        HANDLE m_mappingHandle{ nullptr };
        SharedSpacerState* m_sharedState{ nullptr };
        HANDLE m_wakeEvent{ nullptr };
        HANDLE m_clientProcessHandle{ nullptr };
        uint32_t m_trackedClientPid{ 0 };
        std::thread m_workerThread;
    };
}

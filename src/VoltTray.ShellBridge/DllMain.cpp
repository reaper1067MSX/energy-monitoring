#include <atomic>
#include <windows.h>
#include <unknwn.h>

#include "VisualTreeWatcher.h"

namespace VoltTray::ShellBridge
{
    std::atomic<long> g_activeObjects{ 0 };

    // {7E8B4F91-2C6A-4D3E-9A51-8F2D1C6E4A10}
    static const CLSID CLSID_VoltTrayTap = {
        0x7E8B4F91, 0x2C6A, 0x4D3E, { 0x9A, 0x51, 0x8F, 0x2D, 0x1C, 0x6E, 0x4A, 0x10 }
    };

    class TapClassFactory final : public IClassFactory
    {
    public:
        HRESULT STDMETHODCALLTYPE QueryInterface(REFIID riid, void** ppvObject) override
        {
            if (!ppvObject)
            {
                return E_POINTER;
            }
            if (riid == __uuidof(IUnknown) || riid == __uuidof(IClassFactory))
            {
                *ppvObject = static_cast<IClassFactory*>(this);
                AddRef();
                return S_OK;
            }
            *ppvObject = nullptr;
            return E_NOINTERFACE;
        }

        ULONG STDMETHODCALLTYPE AddRef() override
        {
            return m_refCount.fetch_add(1, std::memory_order_relaxed) + 1;
        }

        ULONG STDMETHODCALLTYPE Release() override
        {
            ULONG count = m_refCount.fetch_sub(1, std::memory_order_acq_rel) - 1;
            if (count == 0)
            {
                delete this;
            }
            return count;
        }

        HRESULT STDMETHODCALLTYPE CreateInstance(IUnknown* pUnkOuter, REFIID riid, void** ppvObject) override
        {
            if (pUnkOuter)
            {
                return CLASS_E_NOAGGREGATION;
            }
            auto* watcher = new (std::nothrow) VisualTreeWatcher();
            if (!watcher)
            {
                return E_OUTOFMEMORY;
            }
            HRESULT hr = watcher->QueryInterface(riid, ppvObject);
            watcher->Release();
            return hr;
        }

        HRESULT STDMETHODCALLTYPE LockServer(BOOL /*fLock*/) override
        {
            return S_OK;
        }

    private:
        std::atomic<ULONG> m_refCount{ 1 };
    };
}

BOOL APIENTRY DllMain(HMODULE hModule, DWORD ul_reason_for_call, LPVOID /*lpReserved*/)
{
    if (ul_reason_for_call == DLL_PROCESS_ATTACH)
    {
        DisableThreadLibraryCalls(hModule);
    }
    return TRUE;
}

STDAPI DllGetClassObject(REFCLSID rclsid, REFIID riid, LPVOID* ppv)
{
    if (!ppv)
    {
        return E_POINTER;
    }

    if (rclsid != VoltTray::ShellBridge::CLSID_VoltTrayTap)
    {
        *ppv = nullptr;
        return CLASS_E_CLASSNOTAVAILABLE;
    }

    auto* factory = new (std::nothrow) VoltTray::ShellBridge::TapClassFactory();
    if (!factory)
    {
        *ppv = nullptr;
        return E_OUTOFMEMORY;
    }

    HRESULT hr = factory->QueryInterface(riid, ppv);
    factory->Release();
    return hr;
}

STDAPI DllCanUnloadNow()
{
    return VoltTray::ShellBridge::g_activeObjects.load(std::memory_order_acquire) == 0 ? S_OK : S_FALSE;
}

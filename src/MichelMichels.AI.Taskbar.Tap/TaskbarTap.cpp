// Native component that runs inside explorer.exe.
//
// The app loads this DLL into Explorer with InitializeXamlDiagnosticsEx. XAML diagnostics then creates
// TapSite (the "TAP", a XAML diagnostics tool) and hands it the IXamlDiagnostics site. From there the DLL
// watches the visual tree of the Windows 11 taskbar and makes its background shapes transparent, so the
// window backdrop that the app sets with SetWindowCompositionAttribute becomes visible.
//
// The app talks to the DLL through a message-only window: WM_SET_BACKGROUND with wParam 1 makes the
// background transparent, 0 restores the original look.

#include <windows.h>
#include <ocidl.h>
#include <xamlOM.h>

// windows.h defines GetCurrentTime as a macro, which breaks the C++/WinRT XAML animation headers.
#undef GetCurrentTime

#include <winrt/base.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.UI.h>
#include <winrt/Windows.UI.Xaml.h>
#include <winrt/Windows.UI.Xaml.Media.h>
#include <winrt/Windows.UI.Xaml.Shapes.h>

#include <string_view>
#include <thread>
#include <vector>

#ifdef TAP_LOG
#include <cstdio>
#endif

namespace
{
    namespace xaml = winrt::Windows::UI::Xaml;

    // {CA046B73-DC2A-4C0C-91E3-2D8C742B4162}, must match TaskbarTapInjector in the app.
    constexpr CLSID TapClassId = { 0xca046b73, 0xdc2a, 0x4c0c, { 0x91, 0xe3, 0x2d, 0x8c, 0x74, 0x2b, 0x41, 0x62 } };

    constexpr wchar_t ControlWindowClassName[] = L"MichelMichels.AI.Taskbar.Tap";
    constexpr UINT WM_SET_BACKGROUND = WM_APP + 1;

    // Names and type of the taskbar background in the Windows 11 taskbar XAML.
    constexpr std::wstring_view BackgroundFillName = L"BackgroundFill";
    constexpr std::wstring_view BackgroundStrokeName = L"BackgroundStroke";
    constexpr std::wstring_view TaskbarBackgroundClassName = L"Taskbar.TaskbarBackground";

    struct BackgroundShape
    {
        InstanceHandle handle;
        winrt::weak_ref<xaml::Shapes::Shape> shape;
        xaml::Media::Brush originalFill{ nullptr };
    };

    // Only touched on the taskbar's XAML UI thread: the visual tree callbacks and the control window both run there.
    HMODULE g_module = nullptr;
    HWND g_controlWindow = nullptr;
    bool g_isTransparent = false;
    std::vector<BackgroundShape> g_shapes;

#ifdef TAP_LOG
    bool g_debugRed = false;
#endif

    void Log([[maybe_unused]] const wchar_t* message)
    {
#ifdef TAP_LOG
        wchar_t path[MAX_PATH];
        if (GetTempPathW(MAX_PATH, path) == 0)
            return;

        wcscat_s(path, L"MichelMichels.AI.Taskbar.Tap.log");
        FILE* file = nullptr;
        if (_wfopen_s(&file, path, L"a, ccs=UTF-8") == 0 && file)
        {
            fwprintf(file, L"%s\n", message);
            fclose(file);
        }
#endif
    }

    void ApplyBackground(BackgroundShape& entry)
    {
        xaml::Shapes::Shape shape = entry.shape.get();
        if (!shape)
            return;

#ifdef TAP_LOG
        if (g_debugRed)
        {
            shape.Fill(xaml::Media::SolidColorBrush(winrt::Windows::UI::Colors::Red()));
            return;
        }
#endif

        if (g_isTransparent)
            shape.Fill(xaml::Media::SolidColorBrush(winrt::Windows::UI::Colors::Transparent()));
        else
            shape.Fill(entry.originalFill);
    }

    void ApplyBackgroundToAll()
    {
        for (BackgroundShape& entry : g_shapes)
        {
            try
            {
                ApplyBackground(entry);
#ifdef TAP_LOG
                wchar_t line[256];
                xaml::Shapes::Shape shape = entry.shape.get();
                swprintf_s(line, L"applied on thread %lu: shape %s, fill is %s", GetCurrentThreadId(),
                    shape ? L"alive" : L"gone",
                    shape && shape.Fill() ? winrt::get_class_name(shape.Fill()).c_str() : L"null");
                Log(line);
#endif
            }
            catch (...)
            {
                // The element went away in the meantime: skip it.
#ifdef TAP_LOG
                wchar_t line[256];
                swprintf_s(line, L"apply failed on thread %lu: 0x%08X", GetCurrentThreadId(), static_cast<unsigned>(winrt::to_hresult()));
                Log(line);
#endif
            }
        }
    }

    LRESULT CALLBACK ControlWindowProc(HWND window, UINT message, WPARAM wParam, LPARAM lParam)
    {
        if (message == WM_SET_BACKGROUND)
        {
#ifdef TAP_LOG
            g_debugRed = wParam == 2;
#endif
            g_isTransparent = wParam != 0;
            ApplyBackgroundToAll();
            return static_cast<LRESULT>(g_shapes.size());
        }

        return DefWindowProcW(window, message, wParam, lParam);
    }

    void EnsureControlWindow()
    {
        if (g_controlWindow)
            return;

        WNDCLASSEXW windowClass{ sizeof(windowClass) };
        windowClass.lpfnWndProc = ControlWindowProc;
        windowClass.hInstance = g_module;
        windowClass.lpszClassName = ControlWindowClassName;
        RegisterClassExW(&windowClass);

        g_controlWindow = CreateWindowExW(0, ControlWindowClassName, L"", 0, 0, 0, 0, 0, HWND_MESSAGE, nullptr, g_module, nullptr);
        Log(g_controlWindow ? L"control window created" : L"control window failed");
    }

    bool HasTaskbarBackgroundAncestor(xaml::DependencyObject element)
    {
        for (xaml::DependencyObject parent = xaml::Media::VisualTreeHelper::GetParent(element); parent; parent = xaml::Media::VisualTreeHelper::GetParent(parent))
        {
            if (winrt::get_class_name(parent) == TaskbarBackgroundClassName)
                return true;
        }

        return false;
    }

    std::wstring_view ToView(BSTR value)
    {
        return value ? std::wstring_view(value, SysStringLen(value)) : std::wstring_view();
    }

    class VisualTreeWatcher : public winrt::implements<VisualTreeWatcher, IVisualTreeServiceCallback2>
    {
    public:
        explicit VisualTreeWatcher(winrt::com_ptr<IXamlDiagnostics> diagnostics) : diagnostics(std::move(diagnostics))
        {
        }

        IFACEMETHODIMP OnVisualTreeChange([[maybe_unused]] ParentChildRelation relation, VisualElement element, VisualMutationType mutationType) noexcept override
        {
            try
            {
                EnsureControlWindow();

                if (mutationType == Remove)
                {
                    std::erase_if(g_shapes, [&](const BackgroundShape& entry) { return entry.handle == element.Handle; });
                    return S_OK;
                }

                std::wstring_view name = ToView(element.Name);

                if (name != BackgroundFillName && name != BackgroundStrokeName)
                    return S_OK;

                winrt::com_ptr<::IInspectable> inspectable;
                winrt::check_hresult(diagnostics->GetIInspectableFromHandle(element.Handle, inspectable.put()));
                xaml::Shapes::Shape shape = inspectable.try_as<xaml::Shapes::Shape>();
                if (!shape || !HasTaskbarBackgroundAncestor(shape))
                    return S_OK;

                BackgroundShape& entry = g_shapes.emplace_back(BackgroundShape{ element.Handle, winrt::make_weak(shape), shape.Fill() });
                if (g_isTransparent)
                    ApplyBackground(entry);

#ifdef TAP_LOG
                wchar_t line[256];
                swprintf_s(line, L"found %s on thread %lu", name == BackgroundFillName ? L"BackgroundFill" : L"BackgroundStroke", GetCurrentThreadId());
                Log(line);
#endif
            }
            catch (...)
            {
                Log(L"OnVisualTreeChange failed");
            }

            return S_OK;
        }

        IFACEMETHODIMP OnElementStateChanged(InstanceHandle, VisualElementState, LPCWSTR) noexcept override
        {
            return S_OK;
        }

    private:
        winrt::com_ptr<IXamlDiagnostics> diagnostics;
    };

    class TapSite : public winrt::implements<TapSite, IObjectWithSite>
    {
    public:
        IFACEMETHODIMP SetSite(IUnknown* newSite) noexcept override
        {
            try
            {
                site.copy_from(newSite);
                if (!site)
                    return S_OK;

                // The control window procedure lives in this DLL, so it must never unload.
                HMODULE pinned = nullptr;
                GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_PIN, reinterpret_cast<LPCWSTR>(&ControlWindowProc), &pinned);

                winrt::com_ptr<IXamlDiagnostics> diagnostics = site.as<IXamlDiagnostics>();
                winrt::com_ptr<IVisualTreeService3> service = site.as<IVisualTreeService3>();
                winrt::com_ptr<VisualTreeWatcher> watcher = winrt::make_self<VisualTreeWatcher>(diagnostics);

                // Advising on the calling thread hangs; it has to happen on another thread.
                std::thread([service, watcher]
                {
                    HRESULT result = service->AdviseVisualTreeChange(watcher.get());
                    Log(SUCCEEDED(result) ? L"advised visual tree" : L"advising visual tree failed");
                }).detach();

                Log(L"site set");
                return S_OK;
            }
            catch (...)
            {
                return winrt::to_hresult();
            }
        }

        IFACEMETHODIMP GetSite(REFIID riid, void** result) noexcept override
        {
            return site ? site->QueryInterface(riid, result) : E_FAIL;
        }

    private:
        winrt::com_ptr<IUnknown> site;
    };

    class TapFactory : public winrt::implements<TapFactory, IClassFactory>
    {
    public:
        IFACEMETHODIMP CreateInstance(IUnknown* outer, REFIID riid, void** result) noexcept override
        {
            *result = nullptr;
            if (outer)
                return CLASS_E_NOAGGREGATION;

            try
            {
                return winrt::make<TapSite>().as(riid, result);
            }
            catch (...)
            {
                return winrt::to_hresult();
            }
        }

        IFACEMETHODIMP LockServer(BOOL) noexcept override
        {
            return S_OK;
        }
    };
}

BOOL APIENTRY DllMain(HMODULE module, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH)
    {
        g_module = module;
        DisableThreadLibraryCalls(module);
    }

    return TRUE;
}

_Use_decl_annotations_ STDAPI DllGetClassObject(REFCLSID classId, REFIID riid, LPVOID* result)
{
    if (classId != TapClassId)
        return CLASS_E_CLASSNOTAVAILABLE;

    try
    {
        return winrt::make<TapFactory>().as(riid, result);
    }
    catch (...)
    {
        return winrt::to_hresult();
    }
}

_Use_decl_annotations_ STDAPI DllCanUnloadNow()
{
    return S_FALSE;
}

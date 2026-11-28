// Copyright (c) 0x5BFA. Licensed under the MIT License.
#include "TrayFlyoutView.h"

#include <corewindow.h>
#include <dwmapi.h>
#include <winrt/Windows.ApplicationModel.Core.h>
#include <winrt/Windows.System.h>
#include <winrt/Windows.UI.Core.h>
#include <winrt/Windows.UI.ViewManagement.h>

#include <array>
#include <atomic>
#include <cwchar>
#include <exception>
#include <memory>

using namespace winrt;
using namespace Windows::ApplicationModel::Core;
using namespace Windows::Foundation;
using namespace Windows::System;
using namespace Windows::UI::Core;
using namespace Windows::UI::ViewManagement;
using namespace Windows::UI::Xaml;

namespace DesktopFlyouts::Uwp1507
{
    namespace
    {
        constexpr UINT ShowStoryboard = 56;
        constexpr UINT HideStoryboard = 57;
        constexpr UINT PrepareWindow = 0x02000000;
        constexpr UINT Uncloak = 0x00200000;
        constexpr UINT Cloak = 0x20000000;
        constexpr std::array<UINT, 4> ShowTargets{78, 80, 77, 79};
        constexpr std::array<UINT, 4> HideTargets{77, 79, 78, 80};

        struct PositionedView
        {
            POINT Origin;
            RECT TransitionClip;
        };

        constexpr PositionedView Position(FlyoutPlacement const& placement)
        {
            auto const [left, top, right, bottom] = placement.TaskbarBounds;
            auto const [width, height] = placement.ViewSize;
            auto const alignedX = placement.RightToLeft ? left : right - width;
            switch (placement.Edge)
            {
            case TaskbarEdge::Left:
                return {{right, bottom - height}, {right, 0, 0, 0}};
            case TaskbarEdge::Top:
                return {{alignedX, bottom}, {0, bottom, 0, 0}};
            case TaskbarEdge::Right:
                return {{left - width, bottom - height}, {0, 0, left, 0}};
            case TaskbarEdge::Bottom:
                return {{alignedX, top - height}, {0, 0, 0, top}};
            }
            throw hresult_invalid_argument();
        }

        static_assert(Position({{0, 1040, 1920, 1080}, {320, 200}, TaskbarEdge::Bottom}).Origin.y == 840);
        static_assert(Position({{0, 1040, 1920, 1080}, {320, 200}, TaskbarEdge::Bottom, true}).Origin.x == 0);
        static_assert(Position({{0, 0, 40, 1080}, {320, 200}, TaskbarEdge::Left}).TransitionClip.left == 40);

        using BeginTransition = HRESULT (WINAPI*)(UINT, GUID const*);
        using SetTransition = HRESULT (WINAPI*)(
            HWND, UINT, RECT const*, RECT const*, RECT const*, RECT const*, RECT const*);
        using EndTransition = HRESULT (WINAPI*)(UINT);
        using RtlGetVersion = LONG (WINAPI*)(OSVERSIONINFOW*);

        void RequireBuild10240()
        {
            auto const getVersion = reinterpret_cast<RtlGetVersion>(
                GetProcAddress(GetModuleHandleW(L"ntdll.dll"), "RtlGetVersion"));
            OSVERSIONINFOW version{};
            version.dwOSVersionInfoSize = sizeof(version);
            if (!getVersion || getVersion(&version) != 0 || version.dwBuildNumber != 10240)
            {
                throw hresult_error(HRESULT_FROM_WIN32(ERROR_NOT_SUPPORTED),
                    L"The tray transition ABI is specific to Windows build 10240.");
            }
        }

        void CheckWindowOperation(HRESULT result, wchar_t const* operation)
        {
            if (FAILED(result))
            {
                wchar_t message[160]{};
                swprintf_s(message, L"DWM probe: %ls returned 0x%08X.\r\n",
                    operation, static_cast<unsigned int>(result));
                OutputDebugStringW(message);
                throw hresult_error(result, operation);
            }
        }

        void SetCloaked(HWND hwnd, bool hide)
        {
            BOOL const value = hide;
            CheckWindowOperation(DwmSetWindowAttribute(hwnd, DWMWA_CLOAK, &value, sizeof(value)),
                hide ? L"DwmSetWindowAttribute(DWMWA_CLOAK, TRUE)" : L"DwmSetWindowAttribute(DWMWA_CLOAK, FALSE)");
        }

        void SetFlyoutVisibility(HWND hwnd, TaskbarEdge edge, RECT const& clip, bool hide)
        {
            auto const dwm = GetModuleHandleW(L"dwmapi.dll");
            auto const begin = reinterpret_cast<BeginTransition>(
                GetProcAddress(dwm, MAKEINTRESOURCEA(145)));
            auto const set = reinterpret_cast<SetTransition>(
                GetProcAddress(dwm, MAKEINTRESOURCEA(141)));
            auto const end = reinterpret_cast<EndTransition>(
                GetProcAddress(dwm, MAKEINTRESOURCEA(140)));
            if (!begin || !set || !end)
            {
                throw hresult_error(HRESULT_FROM_WIN32(ERROR_PROC_NOT_FOUND),
                    L"The Windows 1507 DWM tray transition exports are unavailable.");
            }

            auto const index = static_cast<size_t>(edge);
            auto const storyboard = hide ? HideStoryboard : ShowStoryboard;
            auto const target = PrepareWindow | (hide ? Cloak | HideTargets[index] : Uncloak | ShowTargets[index]);
            GUID const transitionId{};
            CheckWindowOperation(begin(storyboard, &transitionId), L"DwmpBeginTransitionRequestWithGUID");
            try
            {
                CheckWindowOperation(set(hwnd, target, nullptr, nullptr, nullptr, nullptr, &clip),
                    L"DwmpTransitionWindowWithRects");
                SetCloaked(hwnd, hide);
            }
            catch (...)
            {
                end(storyboard);
                throw;
            }
            CheckWindowOperation(end(storyboard), L"DwmpEndTransitionRequest");
        }

        std::atomic_bool activeView{false};

        IAsyncAction RunOnViewAsync(CoreDispatcher dispatcher, std::function<void()> action)
        {
            struct DispatchResult
            {
                std::exception_ptr Failure;
                std::atomic_bool Completed{};
            };
            auto result = std::make_shared<DispatchResult>();
            co_await dispatcher.RunAsync(CoreDispatcherPriority::Normal, [result, action = std::move(action)]
            {
                try
                {
                    action();
                }
                catch (...)
                {
                    result->Failure = std::current_exception();
                }
                result->Completed.store(true);
            });
            if (!result->Completed.load())
            {
                throw hresult_error(RPC_E_DISCONNECTED, L"The flyout view dispatcher stopped.");
            }
            if (result->Failure)
            {
                std::rethrow_exception(result->Failure);
            }
        }

        struct FlyoutSession
        {
            HWND Hwnd{};
            int ViewId{};
            TaskbarEdge Edge{};
            RECT Clip{};
            bool Presented{};
            bool Activated{};
            bool Closing{};
            std::atomic_bool Released{};

            void Release() noexcept
            {
                if (!Released.exchange(true))
                {
                    activeView.store(false);
                }
            }

            void Close()
            {
                if (Closing)
                {
                    return;
                }

                Closing = true;
                auto window = Window::Current();
                try
                {
                    if (Presented)
                    {
                        SetFlyoutVisibility(Hwnd, Edge, Clip, true);
                    }
                }
                catch (...)
                {
                    window.Close();
                    throw;
                }
                window.Close();
            }
        };
    }

    IAsyncAction ShowTrayFlyoutAsync(FlyoutPlacement placement, ContentFactory createContent)
    {
        RequireBuild10240();
        const auto [left, top, right, bottom] = placement.TaskbarBounds;
        const auto [width, height] = placement.ViewSize;
        if (!createContent || right <= left || bottom <= top || width <= 0 || height <= 0 ||
            static_cast<size_t>(placement.Edge) >= ShowTargets.size())
        {
            throw hresult_invalid_argument();
        }
        auto session = std::make_shared<FlyoutSession>();
        if (activeView.exchange(true))
        {
            throw hresult_illegal_method_call(L"A 1507 tray flyout is already active.");
        }
        auto const [origin, clip] = Position(placement);

        CoreDispatcher dispatcher{nullptr};
        session->Edge = placement.Edge;
        session->Clip = clip;
        std::exception_ptr failure;
        try
        {
            dispatcher = CoreApplication::CreateNewView().Dispatcher();
            co_await RunOnViewAsync(dispatcher, [session, createContent = std::move(createContent)]
            {
                auto window = Window::Current();
                auto coreWindow = window.CoreWindow();
                window.Closed([session](auto&&, auto&&)
                {
                    session->Closing = true;
                    session->Release();
                });
                check_hresult(coreWindow.as<ICoreWindowInterop>()->get_WindowHandle(&session->Hwnd));
                if (!session->Hwnd)
                {
                    throw hresult_error(E_HANDLE);
                }
                DWORD processId{};
                if (!GetWindowThreadProcessId(session->Hwnd, &processId))
                {
                    auto const error = GetLastError();
                    CheckWindowOperation(error ? HRESULT_FROM_WIN32(error) : E_FAIL, L"GetWindowThreadProcessId");
                }
                CheckWindowOperation(processId == GetCurrentProcessId() ? S_OK : E_ACCESSDENIED,
                    L"CoreWindow process ownership check");
                SetCloaked(session->Hwnd, true);
                window.Content(createContent([session]
                {
                    if (session->Presented)
                    {
                        session->Close();
                    }
                }));
                coreWindow.KeyDown([session](auto&&, KeyEventArgs const& args)
                {
                    if (session->Presented && args.VirtualKey() == VirtualKey::Escape)
                    {
                        args.Handled(true);
                        session->Close();
                    }
                });
                coreWindow.Activated([session](auto&&, WindowActivatedEventArgs const& args)
                {
                    if (args.WindowActivationState() != CoreWindowActivationState::Deactivated)
                    {
                        session->Activated = true;
                    }
                    else if (session->Presented && session->Activated)
                    {
                        session->Close();
                    }
                });
                session->ViewId = ApplicationView::GetForCurrentView().Id();
                window.Activate();
            });

            // The public view switcher publishes an app-owned secondary view.
            // The system tray uses the shell's private IViewWrapper instead.
            if (!co_await ApplicationViewSwitcher::TryShowAsStandaloneAsync(session->ViewId))
            {
                throw hresult_error(E_FAIL, L"Windows declined to present the secondary XAML view.");
            }

            co_await RunOnViewAsync(dispatcher, [=]
            {
                if (session->Closing)
                {
                    throw hresult_error(RO_E_CLOSED, L"The flyout view closed before presentation.");
                }
                auto const hwnd = session->Hwnd;
                if (GetAncestor(hwnd, GA_ROOT) != hwnd)
                {
                    throw hresult_error(HRESULT_FROM_WIN32(ERROR_NOT_SUPPORTED),
                        L"Windows presented the CoreWindow inside a separate application frame.");
                }
                if (!SetWindowPos(hwnd, HWND_TOPMOST, origin.x, origin.y, width, height,
                    SWP_NOACTIVATE | SWP_NOOWNERZORDER))
                {
                    auto const error = GetLastError();
                    CheckWindowOperation(error ? HRESULT_FROM_WIN32(error) : E_FAIL, L"SetWindowPos");
                }
                SetFlyoutVisibility(hwnd, session->Edge, session->Clip, false);
                session->Presented = true;
            });
        }
        catch (...)
        {
            failure = std::current_exception();
        }

        if (failure)
        {
            if (dispatcher)
            {
                try
                {
                    co_await RunOnViewAsync(dispatcher, [session]
                    {
                        session->Close();
                    });
                }
                catch (...)
                {
                    // Preserve the original failure if the dispatcher has already stopped.
                }
            }
            session->Release();
            std::rethrow_exception(failure);
        }
    }
}

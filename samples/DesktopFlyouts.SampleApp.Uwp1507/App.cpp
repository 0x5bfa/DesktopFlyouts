// Copyright (c) 0x5BFA. Licensed under the MIT License.
#include "TrayFlyoutView.h"

#include <corewindow.h>
#include <winrt/Windows.ApplicationModel.Activation.h>
#include <winrt/Windows.ApplicationModel.Core.h>
#include <winrt/Windows.Foundation.Collections.h>
#include <winrt/Windows.UI.h>
#include <winrt/Windows.UI.Core.h>
#include <winrt/Windows.UI.ViewManagement.h>
#include <winrt/Windows.UI.Xaml.Controls.h>
#include <winrt/Windows.UI.Xaml.Controls.Primitives.h>
#include <winrt/Windows.UI.Xaml.Media.h>

#include <array>
#include <atomic>
#include <cwchar>
#include <memory>
#include <optional>
#include <string>

using namespace DesktopFlyouts::Uwp1507;
using namespace winrt;
using namespace Windows::ApplicationModel::Activation;
using namespace Windows::ApplicationModel::Core;
using namespace Windows::UI;
using namespace Windows::UI::Core;
using namespace Windows::UI::ViewManagement;
using namespace Windows::UI::Xaml;
using namespace Windows::UI::Xaml::Controls;
using namespace Windows::UI::Xaml::Media;

namespace
{
    constexpr Color ViewBackground{255, 255, 255, 255};
    constexpr Color ViewForeground{255, 24, 24, 24};
    constexpr Color ButtonBackground{255, 232, 232, 232};
    constexpr Color ButtonBorder{255, 112, 112, 112};

    TextBlock CreateProbeLabel(hstring const& text)
    {
        TextBlock label;
        label.Text(text);
        label.Foreground(SolidColorBrush(ViewForeground));
        return label;
    }

    Button CreateProbeButton(hstring const& text)
    {
        Button button;
        button.Background(SolidColorBrush(ButtonBackground));
        button.Foreground(SolidColorBrush(ViewForeground));
        button.BorderBrush(SolidColorBrush(ButtonBorder));
        button.BorderThickness(Thickness{1, 1, 1, 1});
        button.Padding(Thickness{12, 6, 12, 6});
        button.Margin(Thickness{0, 6, 0, 0});
        button.MinHeight(32);
        button.Content(CreateProbeLabel(text));
        return button;
    }

    void SetProbeContent(Window const& window, StackPanel const& content)
    {
        Border background;
        background.RequestedTheme(ElementTheme::Light);
        background.Background(SolidColorBrush(ViewBackground));
        background.Padding(Thickness{16, 16, 16, 16});
        background.Child(content);
        window.Content(background);
    }

    std::wstring DescribeError(hresult_error const& error)
    {
        wchar_t code[11]{};
        swprintf_s(code, L"0x%08X", static_cast<unsigned int>(error.code().value));
        return std::wstring(code) + L" " + error.message().c_str();
    }

    HWND GetCoreWindowHandle(Window const& window)
    {
        HWND hwnd{};
        check_hresult(window.CoreWindow().as<ICoreWindowInterop>()->get_WindowHandle(&hwnd));
        check_hresult(hwnd ? S_OK : E_HANDLE);
        return hwnd;
    }

    std::optional<FlyoutPlacement> FindTaskbarPlacement(MONITORINFO const& monitorInfo, SIZE viewSize)
    {
        auto const& monitor = monitorInfo.rcMonitor;
        auto const& work = monitorInfo.rcWork;
        if (work.left < monitor.left || work.top < monitor.top ||
            work.right > monitor.right || work.bottom > monitor.bottom ||
            work.left >= work.right || work.top >= work.bottom)
        {
            return std::nullopt;
        }

        std::array<FlyoutPlacement, 4> const candidates{{
            {{monitor.left, monitor.top, work.left, monitor.bottom}, viewSize, TaskbarEdge::Left},
            {{monitor.left, monitor.top, monitor.right, work.top}, viewSize, TaskbarEdge::Top},
            {{work.right, monitor.top, monitor.right, monitor.bottom}, viewSize, TaskbarEdge::Right},
            {{monitor.left, work.bottom, monitor.right, monitor.bottom}, viewSize, TaskbarEdge::Bottom},
        }};
        std::optional<FlyoutPlacement> result;
        for (auto const& candidate : candidates)
        {
            auto const& bounds = candidate.TaskbarBounds;
            if (bounds.left >= bounds.right || bounds.top >= bounds.bottom)
            {
                continue;
            }
            if (result)
            {
                return std::nullopt;
            }
            result = candidate;
        }
        return result;
    }

    void ReportFlyoutStatus(TextBlock const& status, std::wstring const& message)
    {
        status.Text(message);
        OutputDebugStringW((message + L"\r\n").c_str());
    }

    class XamlViewProbe : public std::enable_shared_from_this<XamlViewProbe>
    {
        struct Session
        {
            int32_t ViewId{};
        };

        CoreDispatcher m_mainDispatcher;
        weak_ref<Button> m_create;
        weak_ref<Button> m_show;
        weak_ref<TextBox> m_log;
        std::shared_ptr<Session> m_session;

        void OnMain(std::function<void(XamlViewProbe&)> action)
        {
            if (m_mainDispatcher.HasThreadAccess())
            {
                action(*this);
            }
            else
            {
                m_mainDispatcher.RunAsync(CoreDispatcherPriority::Normal,
                    [weak = weak_from_this(), action = std::move(action)]
                    {
                        if (auto probe = weak.lock())
                        {
                            action(*probe);
                        }
                    });
            }
        }

        void Report(std::wstring const& line)
        {
            std::wstring const entry = line + L"\r\n";
            OutputDebugStringW(entry.c_str());
            OnMain([entry](XamlViewProbe& probe)
            {
                if (auto log = probe.m_log.get())
                {
                    log.Text(std::wstring(log.Text().c_str()) + entry);
                }
            });
        }

        int32_t ReportView(std::wstring const& label, Window const& window)
        {
            auto const viewId = ApplicationView::GetForCurrentView().Id();
            auto const hwnd = GetCoreWindowHandle(window);

            wchar_t address[2 + sizeof(HWND) * 2 + 1]{};
            swprintf_s(address, L"0x%p", static_cast<void*>(hwnd));
            Report(label + L" view ID=" + std::to_wstring(viewId) +
                L", thread ID=" + std::to_wstring(GetCurrentThreadId()) + L", CoreWindow HWND=" + address);
            return viewId;
        }

        void Finish(std::shared_ptr<Session> const& session)
        {
            OnMain([session](XamlViewProbe& probe)
            {
                if (probe.m_session == session)
                {
                    probe.m_session.reset();
                    if (auto create = probe.m_create.get())
                    {
                        create.IsEnabled(true);
                    }
                    if (auto show = probe.m_show.get())
                    {
                        show.IsEnabled(false);
                    }
                }
            });
        }

        void InitializeSecondary(std::shared_ptr<Session> const& session)
        {
            Window window{nullptr};
            wchar_t const* stage = L"Window.Current";
            try
            {
                window = Window::Current();
                window.Closed([weak = weak_from_this(), session](auto&&, auto&&)
                {
                    if (auto probe = weak.lock())
                    {
                        probe->Report(L"Secondary window closed.");
                        probe->Finish(session);
                    }
                });

                stage = L"Reading the secondary view ID and CoreWindow HWND";
                auto const viewId = ReportView(L"Secondary", window);

                stage = L"Creating the secondary XAML tree";
                StackPanel root;
                auto const label = CreateProbeLabel(L"System XAML in the secondary view");
                ObserveLayout(label, L"Secondary");
                auto const close = CreateProbeButton(L"Close secondary view");
                close.Click([](auto&&, auto&&) { Window::Current().Close(); });
                root.Children().Append(label);
                root.Children().Append(close);
                SetProbeContent(window, root);
                Report(L"Secondary Window.Content set.");

                stage = L"Window.Activate";
                window.Activate();
                Report(L"Secondary Window.Activate returned.");
                OnMain([session, viewId](XamlViewProbe& probe)
                {
                    if (probe.m_session == session)
                    {
                        session->ViewId = viewId;
                        if (auto show = probe.m_show.get())
                        {
                            show.IsEnabled(true);
                        }
                    }
                });
            }
            catch (hresult_error const& error)
            {
                Report(std::wstring(stage) + L": " + DescribeError(error));
                if (window)
                {
                    try
                    {
                        window.Close();
                    }
                    catch (hresult_error const& closeError)
                    {
                        Report(L"Secondary Window.Close: " + DescribeError(closeError));
                    }
                }
                Finish(session);
            }
        }

    public:
        XamlViewProbe(CoreDispatcher const& dispatcher, Button const& create, Button const& show,
            TextBox const& log)
            : m_mainDispatcher(dispatcher), m_create(make_weak(create)), m_show(make_weak(show)),
              m_log(make_weak(log))
        {
        }

        void ObserveLayout(FrameworkElement const& element, std::wstring const& label)
        {
            element.Loaded([weak = weak_from_this(), label](auto&&, auto&&)
            {
                if (auto probe = weak.lock())
                {
                    probe->Report(label + L" XAML Loaded.");
                }
            });
            element.SizeChanged([weak = weak_from_this(), label, recorded = false](
                auto&&, SizeChangedEventArgs const& args) mutable
            {
                auto const size = args.NewSize();
                if (!recorded && size.Width > 0 && size.Height > 0)
                {
                    recorded = true;
                    if (auto probe = weak.lock())
                    {
                        probe->Report(label + L" first XAML layout: " + std::to_wstring(size.Width)
                            + L" x " + std::to_wstring(size.Height) + L" DIPs.");
                    }
                }
            });
        }

        void ObserveMain(Window const& window, FrameworkElement const& label)
        {
            try
            {
                ReportView(L"Main", window);
            }
            catch (hresult_error const& error)
            {
                Report(L"Reading the main view ID and HWND: " + DescribeError(error));
            }
            ObserveLayout(label, L"Main");
        }

        fire_and_forget CreateAsync(Button create)
        {
            auto lifetime = shared_from_this();
            if (m_session)
            {
                co_return;
            }
            auto session = std::make_shared<Session>();
            m_session = session;
            create.IsEnabled(false);
            Report(L"Calling CoreApplication.CreateNewView.");
            try
            {
                auto const view = CoreApplication::CreateNewView();
                auto const dispatcher = view.Dispatcher();
                auto initialized = std::make_shared<std::atomic_bool>(false);
                co_await dispatcher.RunAsync(CoreDispatcherPriority::Normal, [lifetime, session, initialized]
                {
                    lifetime->InitializeSecondary(session);
                    initialized->store(true);
                });
                if (!initialized->load())
                {
                    throw hresult_error(RPC_E_DISCONNECTED, L"The secondary dispatcher stopped.");
                }
            }
            catch (hresult_error const& error)
            {
                Report(L"Creating or dispatching to the secondary view: " + DescribeError(error));
                Finish(session);
            }
        }

        fire_and_forget ShowAsync(Button show)
        {
            auto lifetime = shared_from_this();
            auto session = m_session;
            if (!session)
            {
                co_return;
            }
            show.IsEnabled(false);
            bool shown = false;
            try
            {
                Report(L"Calling TryShowAsStandaloneAsync for the prepared view.");
                shown = co_await ApplicationViewSwitcher::TryShowAsStandaloneAsync(session->ViewId);
                Report(shown ? L"Standalone presentation accepted." : L"Standalone presentation declined.");
            }
            catch (hresult_error const& error)
            {
                Report(L"Standalone presentation: " + DescribeError(error));
            }
            if (!shown && m_session == session)
            {
                show.IsEnabled(true);
            }
        }
    };

    fire_and_forget ShowFlyout(Button button, TextBlock status)
    {
        button.IsEnabled(false);
        status.Text(L"");
        try
        {
            auto const hwnd = GetCoreWindowHandle(Window::Current());
            auto const monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
            MONITORINFO monitorInfo{sizeof(MONITORINFO)};
            if (!monitor || !GetMonitorInfoW(monitor, &monitorInfo))
            {
                ReportFlyoutStatus(status, L"The DWM probe could not read the monitor work area.");
            }
            else if (auto const placement = FindTaskbarPlacement(monitorInfo, {320, 200}))
            {
                OutputDebugStringW(L"DWM probe found a reserved monitor edge. Creating the flyout view.\r\n");
                co_await ShowTrayFlyoutAsync(*placement, [](Dismiss dismiss)
                {
                    auto const close = CreateProbeButton(L"Dismiss");
                    close.Margin(Thickness{16, 16, 16, 16});
                    close.Click([dismiss = std::move(dismiss)](auto&&, auto&&) { dismiss(); });
                    return close;
                });
            }
            else
            {
                ReportFlyoutStatus(status, L"The DWM probe requires a monitor with one edge reserved for the taskbar.");
            }
        }
        catch (hresult_error const& error)
        {
            ReportFlyoutStatus(status, L"DWM probe: " + DescribeError(error));
        }
        button.IsEnabled(true);
    }

    struct App : ApplicationT<App>
    {
        void OnLaunched(LaunchActivatedEventArgs const&)
        {
            auto const window = Window::Current();
            if (window.Content())
            {
                window.Activate();
                return;
            }

            StackPanel root;
            auto const label = CreateProbeLabel(L"System XAML in the main view");
            auto const create = CreateProbeButton(L"Create secondary XAML view");
            auto const show = CreateProbeButton(L"Show prepared view");
            show.IsEnabled(false);
            TextBox log;
            log.IsReadOnly(true);
            log.AcceptsReturn(true);
            log.TextWrapping(TextWrapping::Wrap);
            log.Height(240);
            log.Foreground(SolidColorBrush(ViewForeground));
            log.Background(SolidColorBrush(ViewBackground));
            log.Margin(Thickness{0, 8, 0, 8});

            auto probe = std::make_shared<XamlViewProbe>(window.Dispatcher(), create, show, log);
            probe->ObserveMain(window, label);
            create.Click([probe](IInspectable const& sender, RoutedEventArgs const&)
            {
                probe->CreateAsync(sender.as<Button>());
            });
            show.Click([probe](IInspectable const& sender, RoutedEventArgs const&)
            {
                probe->ShowAsync(sender.as<Button>());
            });

            auto const open = CreateProbeButton(L"Run DWM flyout probe");
            auto const status = CreateProbeLabel(L"");
            open.Click([status](IInspectable const& sender, RoutedEventArgs const&)
            {
                ShowFlyout(sender.as<Button>(), status);
            });
            root.Children().Append(label);
            root.Children().Append(create);
            root.Children().Append(show);
            root.Children().Append(log);
            root.Children().Append(open);
            root.Children().Append(status);
            SetProbeContent(window, root);
            window.Activate();
        }
    };
}

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int)
{
    // UWP starts from the MTA and creates a separate application STA for its XAML view.
    init_apartment(apartment_type::multi_threaded);
    Application::Start([](auto&&) { make<App>(); });
}

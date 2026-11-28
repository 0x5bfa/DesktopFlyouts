// Copyright (c) 0x5BFA. Licensed under the MIT License.
#pragma once

#include <windows.h>
#undef GetCurrentTime
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.UI.Xaml.h>

#include <functional>

namespace DesktopFlyouts::Uwp1507
{
    enum class TaskbarEdge { Left, Top, Right, Bottom };

    struct FlyoutPlacement
    {
        RECT TaskbarBounds; // Screen pixels in the view's DPI context.
        SIZE ViewSize;
        TaskbarEdge Edge;
        bool RightToLeft{};
    };

    using Dismiss = std::function<void()>;
    using ContentFactory = std::function<winrt::Windows::UI::Xaml::UIElement(Dismiss)>;

    // Call from the app's active UI view. The factory and dismiss callback belong
    // to the new XAML view's dispatcher. At most one flyout can be active.
    winrt::Windows::Foundation::IAsyncAction ShowTrayFlyoutAsync(
        FlyoutPlacement placement,
        ContentFactory createContent);
}

# DesktopFlyouts usage guide

DesktopFlyouts provides desktop-hosted XAML flyouts for lightweight panels, context menus, and
optional tray icon integration.

- [Getting started](#getting-started)
- [DesktopFlyout](#desktopflyout)
- [Position requests](#position-requests)
- [Focus and activation](#focus-and-activation)
- [DesktopMenuFlyout](#desktopmenuflyout)
- [SystemTrayIcon](#systemtrayicon)
- [Lifetime and threading](#lifetime-and-threading)
- [Hosted CoreWindow on older Windows](#hosted-corewindow-on-older-windows)
- [API reference](api-reference.md)

Release history and migration notes are in the [changelog](../CHANGE_LOG.md).

## Hosted CoreWindow on older Windows

The .NET 10 `DesktopFlyouts.Uwp` package selects its flyout host from the Windows build:
XamlHostingKit CoreWindow on Windows 10 and desktop XAML Islands on Windows 11. For a Windows 10
desktop app, start System XAML on the application's STA with
`XamlHostingKit.XamlApplication.Start(_ => new App())` from `Main`. Create the `DesktopFlyout`, its
content, and any tray icon in `App.OnLaunched`, after the window is ready.

Add the flyout's content to `Islands`. A tray click can call
`flyout.Show(DesktopFlyoutPosition.ForTrayIcon(tray))`. Dispose the flyout and tray icon before
calling `XamlHostingKit.XamlApplication.Close()` to close the hosted application. The XamlHostingKit main window can host
one `DesktopFlyout` at a time, with at most one island per flyout. Adding a second item to
`Islands` or supplying multiple items through `IslandsSource` throws `NotSupportedException`.
Place multiple sections inside the single island with a XAML panel. The CoreWindow path uses System XAML controls and has a
separate compiled template for older Windows builds. On UWP, `DesktopMenuFlyout` and
`DesktopFlyout.NavigateFocus` require Windows 10 version 1809 (build 17763) or later.
`DesktopMenuFlyout` requires a desktop XAML Islands host.

When desktop transparency is enabled, the CoreWindow backend uses DWM blur on 1507 and system
XAML Acrylic on 1809. On x64 Windows 10 1507 through 22H2, CoreWindow opening and closing request
the native DWM transition with a work-area clip. The first animated opening briefly waits for a
XAML frame before starting the transition. When DWM is unavailable or rejects a request, the
window changes visibility immediately. Swipe tracking updates a XAML transform directly, while
release and restoration use XAML Storyboards without requesting DWM.
`IsFloating` defaults to `false` on CoreWindow. The flyout uses the full work area without
outer insets. Set `IsFloating = true` for a floating surface such as a notification.
The Windows 10 frame omits the border along sides where the displayed island touches the
taskbar or a screen edge, independently of the animation direction.

On 1507, use the unpackaged `DesktopFlyouts.SampleApp.UwpCoreWindow` project. Set
`ProjectPriFileName` to `resources.pri` so XamlHostingKit can load compiled XAML beside the
executable. Its framework-dependent build requires the matching .NET Desktop Runtime in the
guest; a Native AOT publish is self-contained. Test on the target Windows build because native
dependencies vary by release.
See the [UWP sample instructions](development.md#run-the-uwp-sample).

## Getting started

Install the package that matches your XAML stack:

| Package | Target | Minimum Windows version |
| --- | --- | --- |
| `DesktopFlyouts.WinUI` | Windows App SDK / WinUI 3 desktop XAML island hosting | Windows 10, version 1809 (build 17763) |
| `DesktopFlyouts.Uwp` | System XAML via XamlHostingKit on Windows 10 or desktop XAML Islands on Windows 11 | Windows 10, version 1507 (build 10240) for CoreWindow |
| `DesktopFlyouts.Uno` | Uno Platform on Linux / X11 | N/A |

For Windows apps, set `TargetPlatformMinVersion` in the app project and `MinVersion` in the
package manifest to at least the library's minimum. Deployment also depends on the requirements
of the app's .NET and XAML runtimes.

All packages target .NET 10. Newer .NET applications can use these assets when their platform
dependencies support that target. The Uno package is built against Uno Platform 6.6 and supports
its .NET 10 target. Uno Platform 7.0 is required for .NET 11 apps, and libraries built against Uno
Platform 6.x must be rebuilt for Uno Platform 7.0.

The WinUI and UWP packages contain implementations for Windows x86, x64, and ARM64. Set the
application's platform and runtime identifier consistently (`win-x86`, `win-x64`, or `win-arm64`);
NuGet selects the matching implementation. Native AOT is available on supported .NET targets
for x64 and ARM64; x86 applications use JIT. The Uno package contains architecture-neutral
managed code; Linux architecture support also depends on Uno and its native dependencies.

Choose one of these commands:

```console
dotnet add package DesktopFlyouts.WinUI
```

```console
dotnet add package DesktopFlyouts.Uwp
```

```console
dotnet add package DesktopFlyouts.Uno
```

Import `DesktopFlyouts` in C# and use `xmlns:desktop="using:DesktopFlyouts"` in XAML.

Define a flyout with one or more islands:

```xml
<desktop:DesktopFlyout
    x:Class="MyApp.MainDesktopFlyout"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    xmlns:desktop="using:DesktopFlyouts"
    Width="360">

    <desktop:DesktopFlyoutIsland Height="300">
        <Grid Padding="16">
            <TextBlock Text="Hello from a desktop flyout" />
        </Grid>
    </desktop:DesktopFlyoutIsland>
</desktop:DesktopFlyout>
```

Initialize its XAML in the code-behind:

```csharp
using DesktopFlyouts;

namespace MyApp;

public sealed partial class MainDesktopFlyout : DesktopFlyout
{
    public MainDesktopFlyout() => InitializeComponent();
}
```

Create the flyout once on the UI thread and reuse it:

```csharp
private readonly MainDesktopFlyout _flyout = new()
{
    ActivationMode = DesktopFlyoutActivationMode.NoActivateOnOpen,
    IsLightDismissEnabled = false,
};

private void ToggleFlyout()
{
    if (_flyout.TransitionState is not DesktopFlyoutTransitionState.Closed)
        _flyout.Hide();
    else
        _flyout.Show(DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight));
}
```

`Show` requires a position request. This example opens at the bottom-right of the primary monitor's
work area. Use `TransitionState` for toggling so a click during opening also requests a close.

### Start a UWP desktop host

The UWP package hosts content with `DesktopWindowXamlSource`. Disable the generated XAML entry
point in the executable project:

```xml
<DefineConstants>$(DefineConstants);DISABLE_XAML_GENERATED_MAIN</DefineConstants>
```

Start System XAML and the application from an STA entry point:

```csharp
using System;
using Windows.Win32;
using Windows.Win32.System.WinRT;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        PInvoke.RoInitialize(RO_INIT_TYPE.RO_INIT_SINGLETHREADED);
        _ = new App();
    }
}
```

In the `Application` constructor, initialize the XAML manager and create flyouts on that thread.
Each flyout creates its `DesktopWindowXamlSource` on first display; flyouts and menus can
share the application thread:

```csharp
WindowsXamlManager.InitializeForCurrentThread();
SynchronizationContext.SetSynchronizationContext(
    new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));

var flyout = new MainDesktopFlyout();
var menu = new MainDesktopMenuFlyout();
```

Before dispatching each native message, give it to the flyouts so their islands can process
keyboard input:

```csharp
MSG message;
while (PInvoke.GetMessage(&message, HWND.Null, 0U, 0U))
{
    if (!flyout.TryPreTranslateMessage((nint)(&message)) &&
        !menu.TryPreTranslateMessage((nint)(&message)))
    {
        PInvoke.TranslateMessage(&message);
        PInvoke.DispatchMessage(&message);
    }
}
```

Dispatch later operations to the owning XAML thread when calling from another thread. The UWP
samples use separate hosts: `samples/DesktopFlyouts.SampleApp.UwpCoreWindow` for Windows 10
CoreWindow and `samples/DesktopFlyouts.SampleApp.Uwp` for the Windows 11 XAML Islands host.

## Sample apps

The WinUI, UWP, and Uno / X11 sample apps include interactive desktop scenarios with local
demo data. Choose a sample, then use **Toggle open** to preview its work-area placement.

- **Start Menu** opens at the bottom center with pinned and recommended sections.
- **Control Center** includes toggles, sliders, and a network picker. Its settings let you
  experiment with sizing, activation, and dismissal.
- **Notification Center** enters from the right and groups messages by app, with individual
  dismissal and **Clear all**.
- **Widgets** opens at the bottom left and enters from the left.
- **App Notification** previews a backup result. Select **Success**, **Warning**, or **Error**
  while it is open. Use **View details** to expand it. Click or tap the result, or press **Enter**
  or **Space** when it has focus, to activate the card and play its shrink-and-slide exit.
  The preview enters from the right at the bottom right by default.
  Drag it outward at least halfway and release, use
  **Dismiss**, or press **Delete** while focus is in the notification to close it. The auto-close
  delay uses the Windows notification duration on WinUI and UWP, and five seconds on Uno.
  Position and animation direction take effect on the next open.
- **Desktop Switch Indicator** cycles through demo desktop names at the bottom center and closes automatically
  without keeping keyboard focus. The UWP sample uses `NoActivateOnOpen`.
- **Transfer Queue** renders one island per transfer. Keep the flyout open while using
  **Add transfer** and **Clear completed** in the sample window to see the collection update.
  The demo queue holds up to four transfers.

## DesktopFlyout

`DesktopFlyout : DependencyObject, IDisposable` is a nonvisual flyout definition and controller.
It owns the items, opening and closing, placement, activation, and native host lifetime. The
library creates its private `ItemsControl` presenter and island containers; applications do not
construct, style, or replace those visuals. Construction creates no native window.

### Islands and data templates

`Islands` is the default XAML content collection and accepts island definitions, UI elements, or
data items. A `DesktopFlyoutIsland` is a nonvisual definition of one section's content, visibility,
and allocation. Every item is displayed inside a library-owned container:

```xml
<desktop:DesktopFlyout Width="360">
    <desktop:DesktopFlyoutIsland Height="300">
        <Grid Padding="16">
            <TextBlock Text="Content inside a consistent frame" />
        </Grid>
    </desktop:DesktopFlyoutIsland>
</desktop:DesktopFlyout>
```

Use `IslandsOrientation="Vertical"` for stacked sections and `Horizontal` for side-by-side sections.
`Height` controls allocation in vertical layouts; `Width` controls it in horizontal
layouts. These are `GridLength` values: a number for DIPs, `Auto` for desired size, or weighted
stars such as `*` and `2*` for sharing the assigned space. Stars do not implicitly stretch an
automatically sized parent. Set a definition's `Visibility="Collapsed"` to remove its layout space.

For external data, set `IslandsSource` to an enumerable collection and supply `IslandTemplate`
or `IslandTemplateSelector`. Each generated container displays the data through the selected
template. A definition's own `ContentTemplate` takes precedence for that definition's content.
The templates define content only; do not put another `DesktopFlyoutIsland` at a DataTemplate root.

```xml
<desktop:DesktopFlyout Width="360" IslandsSource="{x:Bind ViewModel.Sections}">
    <desktop:DesktopFlyout.IslandTemplate>
        <DataTemplate x:DataType="local:Section">
            <Grid Padding="16">
                <TextBlock Text="{x:Bind Title}" />
            </Grid>
        </DataTemplate>
    </desktop:DesktopFlyout.IslandTemplate>
</desktop:DesktopFlyout>
```

Here `ViewModel.Sections` and `Section.Title` belong to the application. The Transfer Queue example
in each sample includes a complete compiled-binding example. Sources are connected directly;
supported collection-change notifications update the visible items without a snapshot copy.
Direct `Islands` mutation is prohibited while `IslandsSource` is non-null. Setting it to null
restores the original direct collection. Use explicit binding sources or `x:Bind` for properties
on the nonvisual flyout; it does not inherit a `DataContext` or expose `Resources`.

On Windows with dynamic code support disabled, managed collection sources need generated WinRT
collection interfaces. Use a partial collection class marked `[WinRT.GeneratedWinRTExposedType]`,
as in the samples. Custom `DataTemplateSelector` subclasses and their containing types must also
be partial for WinRT source generation.

### Overall dimensions

Set the flyout's `Width`, `Height`, `MinWidth`, `MaxWidth`, `MinHeight`, and `MaxHeight` DPs directly:

```xml
<desktop:DesktopFlyout Width="420" MaxHeight="640" />
```

Dimensions use DIPs. Omit `Width` or `Height` in XAML for `Auto`; it is `double.NaN` in C#.
Defaults follow content, with
`HorizontalAlignment="Left"` and `VerticalAlignment="Top"`. These alignment properties control
sizing, while `Show(position)` controls screen placement. An automatic dimension with the
corresponding alignment set to `Stretch` fills available space subject to min/max constraints:

```xml
<desktop:DesktopFlyout Width="336" VerticalAlignment="Stretch" />
```

When the island stacking axis is stretched and the islands leave unused space, the stack
follows the requested anchor or work-area position along that axis.

An explicit dimension takes precedence over stretching. Requested dimensions and bindings are
never overwritten during placement. The visible frame fits the work area even if a requested
or minimum dimension exceeds it. The root island collection does not scroll; content outside the
visible viewport is clipped. Use a bounded `ScrollViewer` inside an island for scrollable content.
Changes to dimensions, templates, items, visibility, and allocation update an open flyout without
reopening it. Changes during opening are applied after the transition.

### Consistent outer appearance

The template uses an 8-DIP corner radius, a platform shadow, 12-DIP island spacing, a 12-DIP shadow
margin outside the presenter, and a 12-DIP visible screen-edge gap when `IsFloating` is `true`.
The flag defaults to `true` outside the Windows 10 CoreWindow host. The surface background and
border use shared theme resources; the border is 1 DIP normally and 2 DIP in high contrast. The
islands panel adds no outer inset. Presenter styles, container styles, custom frame templates,
backdrop selection, and outer margin overrides are not part of the public flyout API.

Applications control content inside each frame, including its padding and colors. Content is clipped
to the frame's interior. The library defines shared surface, overlay, separator, card, and item state
resources in each flavor's `Themes/DesktopFlyouts_ThemeResources.xaml`. To reference them from
application XAML, merge
`<df:DesktopFlyoutsResources />` after `XamlControlsResources`; the public dictionary class hides the
resource URI. See the [theme resource reference](api-reference.md#theme-resources) for the complete
example and key list. WinUI and UWP use Desktop Acrylic with the same tint and solid fallback colors.
WinUI uses the solid fallback until its Acrylic controller attaches and whenever the controller is
unavailable. UWP XAML Islands flyouts use a solid background when Windows transparency effects
are off or Acrylic is unavailable. They recheck the setting each time they open. Uno uses the
shared solid theme background.

### Flyout clicks

Set `IsClickable` to true and subscribe to `Click` to make the flyout surface respond to clicks
and taps. Buttons keep their own click behavior, and content can handle its routed `Tapped` event
to keep a tap from reaching the flyout. The notification sample calls `HideAfterActivation()`
from its `Click` handler.

### Closing and transitions

`IsLightDismissEnabled` defaults to true and closes the flyout when its host window is deactivated.
`ActivationMode`, `AutoCloseDelay`,
`IsTransitionAnimationEnabled`, `IsSwipeToDismissEnabled`, and `SwipeDismissThreshold` configure
behavior on `DesktopFlyout` itself.

`TransitionState` reports Closed, Opening, Open, or Closing. `TransitionStateChanged` fires when
it changes. `IsOpen` becomes true after opening completes and false after closing completes.

- `Hide` during opening defers closing; a newer `Show` cancels that deferred close.
- `Show` during closing queues reopening; a newer `Hide` cancels it.

Call `HideAfterActivation()` after the flyout content's primary action to close with the Windows
notification activation animation. XAML Islands scale the card to 90% around its center in 333 ms,
then slide it horizontally from 500 to 667 ms. CoreWindow uses its DWM close transition instead.
The method follows the same lifecycle rules as `Hide`.

Windows hosts also respect the system animation setting. `AutoCloseDelay` starts after opening;
zero or negative values disable it. Changing it while open restarts the timer. With swipe dismissal
enabled, the timer pauses while the flyout is hovered, keyboard-focused, pressed, or dragged.
A full countdown starts when interaction ends.

Swipe opposite the active popup direction and release to dismiss. Moving back below
`SwipeDismissThreshold` before release returns the flyout to its original position. The threshold
is measured in DIPs. Set it to `double.NaN` to use 20% of the flyout's width or height along the
swipe axis on Windows 10 and 50% on other supported platforms. The transform follows pointer
movement directly; XAML Storyboards animate dismissal and restoration using the Windows build
profile.
Controls that handle the pointer press keep their own gestures. The flyout also excludes
common interactive controls and scroll viewers that can scroll along the swipe axis. Set
`local:DesktopFlyout.IsSwipeDismissExcluded="True"` on a custom control or region to exclude
it and its descendants. Construct, operate, and dispose the flyout on its owning UI thread.

## Position requests

Pass a `DesktopFlyoutPosition` to each `Show` call. Anchor rectangles and menu points use physical
screen pixels; XAML sizes, margins, and swipe distances use DIPs. Flyouts are measured and clamped
to the selected monitor's work area.

### Work-area placement

Choose a `DesktopFlyoutWorkAreaPosition` and either the primary monitor or the monitor under the
cursor. The selected monitor is retained while the flyout is open, even if the pointer moves.

```csharp
_flyout.Show(DesktopFlyoutPosition.InWorkArea(
    DesktopFlyoutWorkAreaPosition.BottomRight,
    DesktopFlyoutMonitorSelection.Cursor));
```

### Explicit screen anchors

Use `ForAnchor` for a button or another UI element whose screen bounds are available. The side is
required; alignment defaults to `Center`.

```csharp
var anchor = new System.Drawing.Rectangle(x, y, width, height);
_flyout.Show(DesktopFlyoutPosition.ForAnchor(
    anchor,
    DesktopFlyoutAnchorSide.Above,
    DesktopFlyoutAnchorAlignment.Center));
```

Sides are `Above`, `Below`, `Left`, and `Right`; alignments are `Start`, `Center`, and `End` along the
perpendicular axis. Explicit anchor coordinates remain fixed while open. Placement is clamped to
the current work area without changing the requested side.

### Live tray anchors

Use `ForTrayIcon` to follow a tray icon's current bounds:

```csharp
_flyout.Show(DesktopFlyoutPosition.ForTrayIcon(trayIcon));
```

The icon must have shell-reported bounds when first shown, or the show request is ignored. A
temporary lookup failure while open retains the last known anchor. The caller continues to own
the tray icon.

For tray clicks, use `ForTrayIcon` from the click handler. On a mirrored Windows taskbar the
library can use the click to detect and correct a shell-reported rectangle on the opposite side.

For an icon registered by your app or another library, supply a callback that returns its
current bounds in physical screen pixels. Return `null` when the bounds are unavailable.

```csharp
_flyout.Show(DesktopFlyoutPosition.FromTrayIconBounds(GetTrayIconBounds));
```

Placement uses a detected taskbar edge and opens toward the work area. If edge detection fails,
it estimates a side from the nearest monitor edge; if monitor bounds are also unavailable, it uses
`Above`. Supported geometry includes Windows shell taskbars and X11 panels publishing EWMH struts;
third-party bars without supported geometry may not be detected. X11 StatusNotifierItem does not
provide icon bounds, so use the click-point fallback shown under [SystemTrayIcon](#systemtrayicon).

Open flyouts follow work-area changes, including registered appbars. On Windows, the visible
portion of a revealed auto-hide taskbar or registered auto-hide appbar is excluded as well. Space
already reserved by the work area is not subtracted twice. Layout changes during opening are
applied after the transition; repositioning does not restart animations or activate the host.

For icons in the Windows notification-area overflow, placement uses the full overflow window to
choose the contact edge and aligns along the other axis with the icon's row or column. The flyout
meets the overflow host without an extra transparent gap and fits the available space on that side.
When the overflow closes, the flyout returns to the taskbar edge with its usual margins.

### Transition direction

The transition follows placement by default. Override it when the desired animation differs from
placement. For example, `BottomRight` normally enters from below; `RightToLeft` enters from the right:

```csharp
_flyout.Show(DesktopFlyoutPosition.InWorkArea(
    DesktopFlyoutWorkAreaPosition.BottomRight,
    DesktopFlyoutMonitorSelection.Cursor,
    DesktopFlyoutPopupDirection.RightToLeft));
```

`Auto` resolves the transition direction; position and anchor side are specified explicitly.

## Focus and activation

`DesktopFlyout.ActivationMode` controls foreground activation and keyboard focus:

| Mode | Behavior |
| --- | --- |
| `Activate` | Activates the flyout when it opens. This is the default; use it for immediate keyboard interaction. |
| `NoActivateOnOpen` | Restores the previous foreground window after opening. The flyout may still be activated by later user interaction. |
| `NeverActivate` | Prevents activation and focus. Use it for passive UI. |

```csharp
_flyout.ActivationMode = DesktopFlyoutActivationMode.NeverActivate;
_flyout.IsLightDismissEnabled = false;
```

`NavigateFocus` moves focus into the hosted XAML island unless `NeverActivate` is selected, which
suppresses focusable states in the content. `IsLightDismissEnabled="True"` closes the flyout when
its host window is deactivated; set it to `False` for a persistent panel.

### UWP message dispatch

Call `TryPreTranslateMessage(nint message)` for each flyout before translating and dispatching a
native message. It forwards the `MSG` to `DesktopWindowXamlSource` and returns `true` when the
island handled it.

## DesktopMenuFlyout

`DesktopMenuFlyout` is a `DependencyObject` that opens a XAML menu at a physical screen point.
Use it for tray context menus or other menus independent of an application window.

```xml
<desktop:DesktopMenuFlyout
    x:Class="MyApp.MainDesktopMenuFlyout"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    xmlns:desktop="using:DesktopFlyouts">
    <MenuFlyoutItem Text="Settings" />
    <MenuFlyoutSeparator />
    <MenuFlyoutItem Text="Exit" />
</desktop:DesktopMenuFlyout>
```

Initialize this class with `InitializeComponent()` in a code-behind constructor, as for the panel
flyout, and reuse the instance:

```csharp
private readonly MainDesktopMenuFlyout _menu = new();

private void TrayIcon_RightClicked(object? sender, MouseEventReceivedEventArgs e)
{
    if (_menu.IsOpen)
        _menu.Hide();

    _menu.Show(e.Point);
}
```

`Items` is a mutable `IList<MenuFlyoutItemBase>` that accepts direct XAML children. Add
`MenuFlyoutItem`, `MenuFlyoutSeparator`, or other `MenuFlyoutItemBase` types. Use
`MenuFlyoutSubItem` for submenus on WinUI and UWP. `IsOpen` is `true` while the menu is open and
becomes `false` on dismissal or `Hide()`. On Windows, `Show()` may return before the menu opens,
for example when reopening a menu that is still closing.

`Show(System.Drawing.Point)` uses physical screen pixels. For an offset, adjust the point:

```csharp
_menu.Show(new System.Drawing.Point(e.Point.X, e.Point.Y - 32));
```

## SystemTrayIcon

`SystemTrayIcon` is optional; flyout controls also work without a tray icon. Windows uses the Win32
notification area; Uno on Linux uses D-Bus StatusNotifierItem.

### Construction and events

Construction prepares resources but does not display the icon. Subscribe to events, then call
`Show()` to register it:

```csharp
var trayIcon = new SystemTrayIcon(
    iconPath: "Assets/AppIcon.ico",
    tooltip: "My app",
    id: new Guid("ad9ceac0-742a-48d3-a4aa-ef6dbe9f2f7d"));

trayIcon.LeftClicked += TrayIcon_LeftClicked;
trayIcon.RightClicked += TrayIcon_RightClicked;
trayIcon.Show();
```

Windows also accepts an `nint hIcon` instead of a path. The handle is copied internally, so the
caller retains ownership of the original. Uno additionally accepts a string identifier. See
[platform-specific constructors and events](api-reference.md#systemtrayicon).

Windows click events carry the icon center in physical screen pixels. X11 events carry the point
provided by the StatusNotifierItem activation request. Check bounds before choosing a live anchor:

```csharp
private void TrayIcon_LeftClicked(object? sender, MouseEventReceivedEventArgs e)
{
    if (sender is SystemTrayIcon trayIcon && trayIcon.TryGetBounds(out _))
    {
        _flyout.Show(DesktopFlyoutPosition.ForTrayIcon(trayIcon));
    }
    else
    {
        var pointBounds = new System.Drawing.Rectangle(e.Point.X, e.Point.Y, 0, 0);
        _flyout.Show(DesktopFlyoutPosition.ForAnchor(pointBounds, DesktopFlyoutAnchorSide.Above));
    }
}
```

`TryGetBounds` returns `false` and an empty rectangle if geometry is unavailable. It always returns
`false` on X11, where the protocol provides no icon rectangle. Use an explicit side appropriate to
your UI when falling back to the event point. Tray callbacks must reach the flyout's UI thread;
dispatch them there if they arrive on another thread.

### Visibility and updates

`IsVisible` initially returns `false`. `Show()` makes the icon visible and registers it if needed.
Changing `Tooltip` updates an existing icon. On Windows, setting `IsVisible` before `Show()` only
records the value; on Uno, setting it to `true` calls `Show()` and `false` calls `Destroy()`.

```csharp
trayIcon.Tooltip = "New tooltip";
trayIcon.IsVisible = false;
trayIcon.IsVisible = true;
```

`IconPath` is read-only. Replace the icon with `SetIcon(string)` or, on Windows, `SetIcon(nint)`:

```csharp
trayIcon.SetIcon("Assets/AlternateIcon.ico");
```

Windows paths must identify a file loadable by Win32 `LoadImage`. A missing file throws
`FileNotFoundException`; a file that cannot be loaded as an icon throws `ArgumentOutOfRangeException`.

## Lifetime and threading

Create and operate flyouts on their owning UI thread, including `Show`, `Hide`, and `Dispose`.
Reuse each flyout while needed. Dispose flyouts and menus to release their hosts, generated
containers, content attachments, event subscriptions, and native resources:

```csharp
_flyout.Dispose();
_menu.Dispose();
```

Use `trayIcon.Destroy()` to remove the icon while retaining an instance that can be shown again.
It resets `IsVisible` to `false`. When finished, unsubscribe application event handlers and call
`trayIcon.Dispose()`. On Windows this removes the icon, destroys the hidden callback window, and
releases its owned icon handle. On Uno it removes the registration and disposes D-Bus resources.

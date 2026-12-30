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
- [API reference](api-reference.md)

Release history and migration notes are in the [changelog](../CHANGE_LOG.md).

## Getting started

Install the package that matches your XAML stack:

| Package | Target | Minimum Windows version |
| --- | --- | --- |
| `DesktopFlyouts.WinUI` | Windows App SDK / WinUI 3 desktop XAML island hosting | Windows 10, version 1809 (build 17763) |
| `DesktopFlyouts.Uwp` | UWP / WinUI 2 desktop XAML island hosting | Windows 10, version 1903 (build 18362) |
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

For Uno 6.6 on Linux, set `<SkiaSharpVersion>4.148.0</SkiaSharpVersion>` in the app project to
match the native SkiaSharp binaries to the managed version used by Svg.Skia. See the
[Uno sample](../samples/DesktopFlyouts.SampleApp.Uno/DesktopFlyouts.SampleApp.Uno.csproj).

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
sample hosts the shared Playground in a Win32 window. See
[MainWindow.cs](../samples/DesktopFlyouts.SampleApp.Uwp/MainWindow.cs) and
[App.xaml.cs](../samples/DesktopFlyouts.SampleApp.Uwp/App.xaml.cs).

## Sample apps

The WinUI, UWP, and Uno / X11 apps share the [Playground](../samples/DesktopFlyouts.SampleApp.Shared)
and its [views](../samples/DesktopFlyouts.SampleApp.Shared/Views). Each host links the shared
code-behind and tray icon. The two Windows apps also share their package images.
[The shared project](../samples/DesktopFlyouts.SampleApp.Shared/DesktopFlyouts.SampleApp.Shared.projitems)
selects the matching Start Menu and Widgets layouts at build time.

Choose a preset on **Playground** and select **Show**. The preview is a real
desktop flyout. **Keep open** starts enabled and temporarily suspends light dismiss and
auto close so you can edit the flyout from the sample window. Turn it off to try those behaviors.

- In **Layout**, drag the width or height slider, enter a value in DIPs, or choose **Auto**.
  Clear a maximum to remove the limit. The status bar shows the measured islands panel size,
  display scale, reading direction and visible island count while open. Expand **Diagnostics**
  to see the most recent changes.
- In **Islands**, change orientation, reorder sections, toggle visibility, change content,
  or allocate space with Auto, Pixel and Star lengths. Transfer Queue edits its data source instead.
- **Placement** supports work-area positions, physical anchor rectangles, a live tray icon
  and simulated tray bounds. Use **Hide** and **Show** after changing placement, popup
  direction or reading direction. The latter temporarily sets the UI culture during opening.
  Uno does not expose live tray bounds. Use an anchor or simulated bounds there.
- Use **Appearance** to switch open islands between **Light** and **Dark**. **Default** follows
  the system taskbar theme on Windows and the desktop theme on Linux. Use **Transitions** and **Behavior** to
  change animation, activation and dismissal. The tray icon and menu controls are on the same page.
- Search by property name or choose **Modified only** to compare with the selected preset.
  Reset individual values, a section, or the whole preset. Switching presets discards edits.
  The top-right menu saves or loads one local JSON snapshot of flyout settings. Each save
  replaces the previous snapshot. Tray settings and demo content state are separate.
- **Code** generates copyable XAML and C# examples for layout and behavior. They use placeholder
  content for preset visuals and omit preview-only theme, language and **Keep open** overrides.

### Playground presets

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
  The demo queue holds up to four transfers. Choose **Detailed**, **Compact** or
  **CompactCompleted** under **Islands**. The last option uses a template selector to
  display only completed transfers in the compact style.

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

Each time the flyout opens, its content follows the reading direction of the current UI culture.
In right-to-left (RTL) layouts, horizontal islands start on the right. Screen placement and
transitions stay the same. Set `FlowDirection` on a child element to override its direction.

For external data, set `IslandsSource` to an enumerable collection and supply `IslandTemplate`
or `IslandTemplateSelector`. Each generated container displays the data through the selected
template. A definition's own `ContentTemplate` takes precedence for that definition's content.
If neither template is set, the selector receives the item or the definition's content and
its container. Changing the item or selector updates the template. Resizing alone preserves it.
Templates define content only. Do not put another `DesktopFlyoutIsland` at a DataTemplate root.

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
sizing. The position passed to `Show` or `TryShow` controls screen placement. An automatic dimension
with the corresponding alignment set to `Stretch` fills available space subject to min/max constraints.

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
margin outside the presenter, and a 12-DIP visible screen-edge gap. The surface background and
border use shared theme resources; the border is 1 DIP normally and 2 DIP in high contrast. The
islands panel adds no outer inset. Presenter styles, container styles, custom frame templates,
backdrop selection, and outer margin overrides are not part of the public flyout API.

Applications control content inside each frame, including its padding and colors. Content is clipped
to the frame's interior. The library defines shared surface, overlay, separator, card, and item state
resources in the presenter style dictionary. To reference them from application XAML, merge
`<df:DesktopFlyoutsResources />` after `XamlControlsResources`; the public dictionary class hides the
resource URI. See the [theme resource reference](api-reference.md#theme-resources) for the complete
example and key list. WinUI and UWP use Desktop Acrylic with the same tint and solid fallback colors.
WinUI uses the solid fallback until its Acrylic controller attaches and whenever the controller is
unavailable. UWP applies Acrylic through its Composition brush. Uno uses the shared solid theme
background.

### Closing and transitions

By default, an unhandled Escape key or a switch to another window closes the flyout.
Set `IsLightDismissEnabled` to `false` to keep it open in both cases.
`ActivationMode`, `AutoCloseDelay`,
`IsTransitionAnimationEnabled`, `IsSwipeToDismissEnabled`, and `SwipeDismissThreshold` configure
behavior on `DesktopFlyout` itself.

`TransitionState` reports Closed, Opening, Open, or Closing. `TransitionStateChanged` fires when
it changes. `IsOpen` becomes true after opening completes and false after closing completes.

`TryShow` returns `true` when the flyout accepts a request. Opening finishes asynchronously.
`Show` follows the same rules and ignores the return value.

- During opening, `Hide` defers closing. Calling `Show` or `TryShow` cancels that deferred close.
- During closing, `Show` or `TryShow` queues a reopen. The flyout resolves the position after
  closing, so the queued request can still fail if the icon disappears. `Hide` cancels the reopen.

Call `HideAfterActivation()` after the flyout content's primary action to close with the Windows
notification activation animation. The card scales to 90% around its center in 333 ms, then
slides horizontally from 500 to 667 ms. The method follows the same lifecycle rules as `Hide`.

Windows hosts also respect the system animation setting. `AutoCloseDelay` starts after opening;
zero or negative values disable it. Changing it while open restarts the timer. With swipe dismissal
enabled, the timer pauses while the flyout is hovered, keyboard-focused, pressed, or dragged.
A full countdown starts when interaction ends.

Swipe opposite the active popup direction and release to dismiss. Moving back below
`SwipeDismissThreshold` before release returns the flyout to its original position. The threshold
is measured in DIPs. Set it to `double.NaN` to use half the flyout's width or height along the
swipe axis. Buttons and other interactive controls keep their own gestures. Construct, operate,
and dispose the flyout on its owning UI thread.

## Position requests

Pass a `DesktopFlyoutPosition` to `Show` or `TryShow`. Anchor rectangles and menu points use physical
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

Use `TryShow` with `ForTrayIcon` to follow a tray icon and choose a fallback when the shell
cannot supply its initial bounds. The fallback uses the bottom right of the monitor under the cursor.

```csharp
if (!_flyout.TryShow(DesktopFlyoutPosition.ForTrayIcon(trayIcon)))
{
    _flyout.Show(DesktopFlyoutPosition.InWorkArea(
        DesktopFlyoutWorkAreaPosition.BottomRight,
        DesktopFlyoutMonitorSelection.Cursor));
}
```

If no fallback is needed, call `Show` directly. A temporary lookup failure while open retains
the last known anchor. The caller continues to own the tray icon.

For tray clicks, use `ForTrayIcon` from the click handler. On a mirrored Windows taskbar the
library can use the click to detect and correct a shell-reported rectangle on the opposite side.
For keyboard shortcuts, both tray factories can also use the notification area bounds to detect
mirrored coordinates before the first click.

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
activation moves outside the flyout and its owned popups. On Windows, if the system denies
foreground activation in `Activate` mode, a light-dismissible flyout returns to `Closed`.
Tab and Shift+Tab cycle through the flyout controls. Closing disables input until the next show.
On Windows, Alt+F4 closes the active flyout. It can be shown again using the same instance.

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
provided by the StatusNotifierItem activation request. Use the event point as a fallback when the icon
rectangle is unavailable.

```csharp
private void TrayIcon_LeftClicked(object? sender, MouseEventReceivedEventArgs e)
{
    if (sender is SystemTrayIcon trayIcon && _flyout.TryShow(DesktopFlyoutPosition.ForTrayIcon(trayIcon)))
    {
        return;
    }

    var pointBounds = new System.Drawing.Rectangle(e.Point, System.Drawing.Size.Empty);
    _flyout.Show(DesktopFlyoutPosition.ForAnchor(pointBounds, DesktopFlyoutAnchorSide.Above));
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

Create and operate flyouts on their owning UI thread, including `Show`, `TryShow`, `Hide`, and `Dispose`.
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

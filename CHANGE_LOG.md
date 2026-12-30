# Changelog

## [4.3.0](https://github.com/0x5bfa/DesktopFlyouts/releases/tag/v4.3.0)

### Sample apps

- Add a single-page Playground to WinUI, UWP and Uno with live layout and island editing,
  placement and reading direction previews, template switching, diagnostics, local preset
  storage and copyable XAML and C# examples. Turn off **Keep open** to test automatic dismissal.
- Share Playground views, code-behind and assets across the three sample apps. Keep the
  platform-specific Start Menu and Widgets layouts alongside the common views.
- Keep the UWP editor stable when switching presets and keep slider labels readable in Light mode.
- Align the Uno sample's Linux SkiaSharp binaries with its managed dependencies.

### DesktopFlyout layout

- Resolve Uno theme resources from the library and run flyout transitions on the Skia composition visual.

- Select the template for each island using its content when switching templates while open.
  Preserve that selection across layout changes.
- Match the island backdrop to the effective XAML theme during live light and dark theme changes.
- Keep WinUI acrylic backdrops connected when an open flyout changes size or alignment.
- Follow the current UI culture each time a flyout opens on WinUI, UWP, and Uno. In RTL,
  horizontal islands start on the right. Preserve explicit child `FlowDirection` values,
  physical screen placement, and transition directions.
- Consolidate measurement and placement in `DesktopFlyoutLayoutPanel`, removing the Windows
  host's `Canvas`. The host HWND stays monitor-sized during resizing. The public API is unchanged.

## [4.2.0](https://github.com/0x5bfa/DesktopFlyouts/releases/tag/v4.2.0)

### Tray icon placement

- Add `DesktopFlyout.TryShow(position)` so apps can choose a fallback when the initial tray
  icon bounds are unavailable. `Show` keeps its existing signature and behavior.
- Reuse the first synchronous tray lookup for initial placement and correct mirrored Windows
  tray coordinates before requesting taskbar visibility.
- Correct RTL tray placement before the first click when Windows exposes notification area bounds.
  Keep the native clipping region aligned with XAML in mirrored applications.

### Activation, focus, and interaction

- Focus activating flyouts as they appear, cycle Tab navigation and dismiss on unhandled Escape
  when light dismissal is enabled. Block input during closing.
- Close light-dismissible Windows flyouts when foreground activation is denied. Defer dismissal
  until after native activation handling and keep owned popups within the flyout.
- Exclude Windows flyout hosts from the shell's full-screen detection to avoid triggering
  the automatic Do not disturb rule when a flyout opens.

### Host lifecycle and stability

- Release the XAML Island before Windows destroys its child window when a flyout or menu
  host is destroyed externally.
- Keep Windows flyout hosts reusable after a close request, including Alt+F4 on an active flyout.
- Release Windows XAML Island resources when initialization fails and fix native callback and
  interop pointer lifetime handling.
- Reset failed flyout transitions so the next show can proceed and taskbar resources are released.

## [4.1.0](https://github.com/0x5bfa/DesktopFlyouts/releases/tag/v4.1.0)

### Tray icon placement

- Anchor tray-triggered flyouts to the icon's visible position when a mirrored Windows taskbar
  reports the icon on the opposite side.

### Flyout interaction

- Fix the first WinUI desktop flyout opening in apps that have not loaded any window content yet.
- Add `HideAfterActivation()` with the Windows notification shrink-and-slide transition.
- Fix swipe tracking in XAML islands. Swipes follow the pointer on the active axis, settle back
  below the dismissal threshold, and leave interactive controls available. Timed swipe-enabled
  flyouts pause while hovered, keyboard-focused, pressed, or being dragged.
- Resolve non-finite swipe thresholds to half the flyout's size along the swipe axis.
- Keep the remaining islands at the anchor or work-area position when items are removed from a
  stretched flyout.

### Theme resources

- Align flyout default colors with Windows Fluent theme tokens. WinUI and Uno use the token resources
  available to each target, with local fallbacks matching the same Fluent colors where needed.

### Breaking changes and migration

- **Breaking change:** Rename the exposed flyout theme resources to the `DesktopFlyout` prefix.
  Update app resource overrides and `ThemeResource` references from
  `FlyoutOverlayBackgroundBrush`, `FlyoutSeparatorPrimaryBackgroundBrush`,
  `FlyoutSeparatorSecondaryBackgroundBrush`, `DesktopFlyoutIslandBorderBrush`, and
  `DesktopFlyoutIslandBorderThickness` to the keys listed in the
  [4.1.0 API reference](https://github.com/0x5bfa/DesktopFlyouts/blob/v4.1.0/docs/api-reference.md#theme-resources).
  Remove direct merges of the old `DesktopFlyout.xaml` dictionary. Merge
  `<df:DesktopFlyoutsResources />` into
  `Application.Resources` after `XamlControlsResources` when application XAML uses these keys.
  Presenter styles live in `Themes/Generic.xaml`.
- **Breaking change:** The UWP package now declares Windows 10 version 1903 (build 18362) as
  its minimum, matching the system XAML hosting APIs it uses. Set the app project's minimum
  OS version and the package manifest's `MinVersion` to `10.0.18362.0` or later. The WinUI
  package declares Windows 10 version 1809 (build 17763) as its minimum.
- **Breaking change:** `DesktopMenuFlyout` now derives from `DependencyObject` and exposes a
  typed `IList<MenuFlyoutItemBase>` as `Items`. Continue declaring XAML menu items directly or
  populate `Items` in code in place of `ItemsSource`. Remove styles and templates targeting
  `DesktopMenuFlyout`, any inherited control properties set on it, and overrides of
  `OnApplyTemplate` or `OnItemsChanged`. Customize the individual menu items as needed.
- Keep `DesktopMenuFlyout.IsOpen` aligned with the Windows menu and reopen after native close
  completes. On Uno / X11, rapid show requests use the latest screen point.
- Include the compiled flyout templates in the UWP NuGet package so apps can load the default styles.
- Merge presenter styles and shared theme resources into each flavor's `Themes/Generic.xaml`.
- Share acrylic color and opacity settings across WinUI and UWP. Keep WinUI island backgrounds
  opaque when the acrylic controller cannot render the material on its target.
- Expose standardized theme-aware surface, overlay, separator, card, and item-state resources from
  all library flavors. Apply the surface background and border resources to islands by default, with
  system window and text colors in the high-contrast theme.

## [4.0.0](https://github.com/0x5bfa/DesktopFlyouts/releases/tag/v4.0.0)

### Breaking changes and migration

- Drop the .NET 9 target and require .NET 10 or later. Applications targeting
  .NET 9 must upgrade to .NET 10. The Uno package remains built against Uno Platform 6.6; Uno
  applications targeting .NET 11 require a future package build against Uno Platform 7.0.
- Rename `DesktopFlyoutIsland.IslandWidth` and `IslandHeight` to `Width` and
  `Height`. Update XAML attributes and C# property references on `DesktopFlyoutIsland` instances.

### Flyouts and tray icons

- Add the default island presenter style on Uno so islands render with their built-in styling.
- Keep the Windows notification-area overflow open while interacting with an open
  `DesktopMenuFlyout` on Windows builds that honor menu popup notifications.

## [3.1.0](https://github.com/0x5bfa/DesktopFlyouts/releases/tag/v3.1.0)

Add `DesktopFlyoutPosition.FromTrayIconBounds` for tray icons registered by your app or another
library. Supply a callback that returns the icon's current bounds in physical screen pixels.
Open flyouts follow the icon as it moves and retain the last valid bounds during temporary lookup
failures.

[Full changelog](https://github.com/0x5bfa/DesktopFlyouts/compare/v3.0.0...v3.1.0)

## [3.0.0](https://github.com/0x5bfa/DesktopFlyouts/releases/tag/v3.0.0)

DesktopFlyouts 3.0 introduces a simpler flyout model with consistent appearance, data-bound
islands, and more reliable desktop integration across WinUI 3, UWP / WinUI 2, and Uno / X11.

### Highlights

- Use one WinUI or UWP NuGet package across Windows x86, x64, and ARM64. The Uno package
  contains an AnyCPU managed assembly for Linux / X11 hosts with supported native dependencies.
  Windows x86 applications use JIT rather than Native AOT.
- Display data-bound island collections with item templates and selectors, and update content,
  dimensions, orientation, and visibility while a flyout is open.
- Keep tray flyouts aligned as icons, monitors, DPI, work areas, and taskbars change. Improve
  notification-area overflow placement and keep auto-hide taskbars visible while a flyout is open.
- Use system-adaptive Acrylic with solid fallbacks that respect accessibility and transparency
  settings. Add standalone UWP Composition Acrylic and Mica effects for Windows 11+.
- Improve transitions, swipe gestures, runtime theme updates, and stability during rapid
  open/close cycles and disposal. Reuse WinUI island backdrops across open/close cycles, and
  fix fractional-DPI sizing and extra outer island gaps.
- Support AOT island collections and expand the samples with settings, flyout, and data-template
  examples. Simplify the UWP sample into a single application.

### Breaking changes and migration

- **Nonvisual definitions:** `DesktopFlyout` and `DesktopFlyoutIsland` are now `DependencyObject`
  definitions rather than UI elements. Keep the flyout on its UI thread and dispose it when done.
  Move `Resources` and content appearance settings into application resources or the content UI;
  use explicit binding sources or `x:Bind` instead of an inherited `DataContext`.
- **Library-owned appearance:** presenter styles, custom frame/container templates, backdrop
  selection, outer margins, and `PressedScale` are no longer configurable. Customize the content
  inside each island. The library provides borders, corners, shadows, and 12-DIP island spacing.
- **Sizing:** replace `FlyoutWidth` / `FlyoutHeight` with `Width` / `Height` and their min/max
  properties. Use `double.NaN` for Auto, or Auto with the corresponding alignment set to `Stretch`
  to fill available space. Use `IslandWidth` / `IslandHeight` for island allocation and set content
  dimensions on the contained UI. Frames fit the work area without overwriting requested sizes.
- **Collections:** `Islands` is now `IList<object>`. Use `IslandTemplate` / `IslandTemplateSelector`
  for data items. `IslandsSource` connects directly to the source; clear it before editing
  `Islands`. Root island collections no longer scroll; put a bounded `ScrollViewer` inside an
  island when its content needs scrolling.
- **Dismissal:** rename `HideOnLostFocus` to `IsLightDismissEnabled` in C# and XAML. The default
  remains `true`.
- **Placement:** every `Show` call now requires a `DesktopFlyoutPosition`. Update removed APIs
  using the following replacements:

| Previous API | Replacement |
| --- | --- |
| `Show()` | `Show(DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight))` |
| `Show(Point)` | `Show(DesktopFlyoutPosition.ForAnchor(bounds, side))` |
| `DesktopFlyoutPosition.ForTaskbarAnchor(Rectangle)` | `ForTrayIcon(trayIcon)` for a live tray anchor, or `ForAnchor(bounds, side)` for fixed bounds |
| `DesktopFlyoutPosition.InWorkArea(DesktopFlyoutPlacementMode, ...)` | Use the matching `DesktopFlyoutWorkAreaPosition` member; numeric values differ, so do not cast |

See the [usage guide](https://github.com/0x5bfa/DesktopFlyouts/blob/v3.0.0/docs/README.md) and
[API reference](https://github.com/0x5bfa/DesktopFlyouts/blob/v3.0.0/docs/api-reference.md) for examples
and API details.

[Full changelog](https://github.com/0x5bfa/DesktopFlyouts/compare/v2.2.0...v3.0.0)

## [2.2.0](https://github.com/0x5bfa/DesktopFlyouts/releases/tag/v2.2.0)

- Rename the Windows App SDK library project from `DesktopFlyouts.Wasdk` to
  `DesktopFlyouts.WinUI`, and standardize sample project names by platform.
- Update solution, build, and packaging references to the renamed projects. The WinUI NuGet
  package remains `DesktopFlyouts.WinUI`.

## [2.1.0](https://github.com/0x5bfa/DesktopFlyouts/releases/tag/v2.1.0)

- Align flyout content and backdrop themes with the system theme.
- Update dependencies.

## [2.0.0](https://github.com/0x5bfa/DesktopFlyouts/releases/tag/v2.0.0)

- Introduce `DesktopFlyoutPosition` requests for explicit anchors, taskbar anchors, and work-area
  positions, including side, alignment, monitor selection, and transition direction.
- Replace the `Placement` and `PopupDirection` XAML properties with position requests supplied to
  `Show`. Use `Show(DesktopFlyoutPosition.InWorkArea(position, monitor, transitionDirection))` for
  work-area placement, or `Show(DesktopFlyoutPosition.ForAnchor(bounds, side))` for a screen anchor.
- Expose transition state and handle repeated requests during animations: defer closing during
  opening, queue reopening during closing, and allow newer requests to cancel deferred work.
- Respect the Windows animation setting and marshal setting changes to the UI thread.
- Switch NuGet publishing to Trusted Signing.

## [1.6.0](https://github.com/0x5bfa/DesktopFlyouts/releases/tag/v1.6.0)

- Keep CsWin32-generated interop types internal to the library.
- Fix UWP `RectInt32` namespace resolution.

## [1.5.0](https://github.com/0x5bfa/DesktopFlyouts/releases/tag/v1.5.0)

- Add Uno Platform support on Linux / X11, including system tray integration.
- Replace the Windows App SDK metapackage with individual component package references.

## [1.4.0](https://github.com/0x5bfa/DesktopFlyouts/releases/tag/v1.4.0)

- Change the public namespace from `U5BFA.Libraries` to `DesktopFlyouts`. Update C# imports and
  XAML namespace declarations to `using DesktopFlyouts;` and `using:DesktopFlyouts` respectively.
- Add left and right double-click events to `SystemTrayIcon`, expand icon construction and
  replacement APIs, and improve icon resource cleanup and path validation.
- Support runtime island visibility changes with an `ItemsControl`-based layout.
- Fix placement on the anchor's monitor, top-anchored resizing and repositioning, and freeform
  island sizing. Handle press and swipe gestures per island.
- Clear connected backdrops before disposing islands.

## [1.2.0](https://github.com/0x5bfa/DesktopFlyouts/releases/tag/v1.2.0)

- Rename the project and controls from TrayIconFlyout to DesktopFlyouts. Rename NuGet packages
  to `DesktopFlyouts.WinUI` and `DesktopFlyouts.Uwp`.
- Add activation modes, `AutoCloseDelay`, `PressedScale`, swipe-to-dismiss settings, and
  left-center and right-center placement options.
- Improve keyboard focus navigation and the non-activating mode.
- Add system-backdrop hosting and accent color prevalence support.
- Fix runtime resizing and overlap with auto-hide taskbars.
- Adopt Central Package Management and expand the sample applications.

## [1.0.0](https://github.com/0x5bfa/DesktopFlyouts/releases/tag/v1.0.0)

- Initial tagged release, published under the TrayIconFlyout name for WinUI 3 and UWP / WinUI 2.
- Provide desktop-hosted panel flyouts, menu flyouts, and a system tray icon helper.

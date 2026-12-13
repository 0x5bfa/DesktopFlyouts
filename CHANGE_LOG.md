# Changelog

## Unreleased

### Tray icon placement

- Anchor tray-triggered flyouts to the icon's visible position when a mirrored Windows taskbar
  reports the icon on the opposite side.

### UWP hosting

- Add `DesktopFlyout.IsFloating` to select the library's outer placement insets.
  **Behavior change for Windows 10 CoreWindow:** The default is now `false`. Set
  `IsFloating = true` on surfaces that should keep the floating inset, such as toasts. Omit the
  Windows 10 border where the island touches the taskbar or a screen edge.

- **Breaking change for CoreWindow:** A flyout supports only one island. Move multiple sections into
  a panel inside that island, or provide at most one item through `IslandsSource`.
- Port the seven UWP XAML flyout examples to the CoreWindow sample, using one island per example.
- Add a separate XamlHostingKit settings window to the CoreWindow sample.

- Use an opaque background for XAML Islands flyouts when Windows transparency effects are off
  or Acrylic is unavailable.
- Refresh XAML Islands flyout backgrounds on reopen so they reflect the current Windows
  transparency setting.
- Ship the XamlHostingKit CoreWindow backend and the existing XAML Islands backend in
  `DesktopFlyouts.Uwp` for .NET 10. The library selects CoreWindow on Windows 10 and XAML Islands
  on Windows 11. The separate samples each initialize their respective host.
- Update the XamlHostingKit dependency to 0.2.0.
- Load the UWP presenter templates from a separate Windows 10 dictionary to avoid a System XAML startup crash.
- Keep taskbar-edge placement and native blur in the CoreWindow backend. Use DWM transitions for
  CoreWindow opening and closing on x64 Windows 10 1507 through 22H2; show or hide immediately when
  DWM is unavailable or rejects a request, without an HWND animation fallback.
- Give System XAML a chance to render the first CoreWindow flyout frame before starting the
  DWM opening transition. Complete DWM transitions through the host window's message loop so
  dismissals can finish even if XAML stops ticking.
- Preserve the borderless tool-window style so CoreWindow flyouts meet the taskbar edge
  and stay out of the taskbar app list.
- **Breaking change:** Remove the `DesktopFlyouts.XamlApplication` startup wrapper. Windows 10
  desktop apps start and close their CoreWindow host with `XamlHostingKit.XamlApplication`; the
  library chooses the flyout backend from the OS build.
- Report tray callback-window and shell registration failures, and use the same module
  instance to register and create the callback window.
- Annotate the Windows 10 version 1809 requirement for UWP `DesktopMenuFlyout` and
  `DesktopFlyout.NavigateFocus`. Apps targeting older builds can guard calls with
  `OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763)`.

### Flyout interaction

- Add opt-in `DesktopFlyout.Click` handling for clicks and taps on the flyout surface.
- Keep child-handled presses and same-axis scrolling available to embedded controls. Use
  `DesktopFlyout.IsSwipeDismissExcluded` to reserve gestures in custom content.
- Add `HideAfterActivation()` with the Windows notification shrink-and-slide transition on XAML
  Islands; CoreWindow uses its DWM close transition.
- Fix swipe tracking in XAML islands. Swipes follow the pointer on the active axis, settle back
  below the dismissal threshold, and leave interactive controls available. Timed swipe-enabled
  flyouts pause while hovered, keyboard-focused, pressed, or being dragged.
- Apply pointer movement directly to a XAML `TranslateTransform` during swipe tracking, then use
  XAML Storyboards for dismissal and restoration, including hosted CoreWindow on Windows 10 1507
  without calling `Windows.UI.Composition`. Select threshold, opacity, exit distance, and restore
  timing from the running Windows build's swipe profile.
- Keep the remaining islands at the anchor or work-area position when items are removed from a
  stretched flyout.

### Sample apps

- Add a separate `DesktopFlyouts.SampleApp.UwpCoreWindow` project for the Windows 10 CoreWindow
  host. It targets build 10240 without WinUI 2.8 and contains a code-built `UserControl` with a
  single button.
- Set the WinUI 2.8 / XAML Islands UWP sample's minimum Windows version to build 22000.
- Move the Windows 10 remote debug profiles to the CoreWindow sample and keep only the packaged
  profile on the Windows 11 XAML Islands sample.
- Load the sample's WinUI 2 dictionaries only when starting the XAML Islands host.
- Derive the CoreWindow sample notification-area icon identifier from its executable path.
- Open App Notification at the bottom right by default. Clicking the flyout surface or pressing
  Enter or Space on the result plays the activation exit. View details expands the result in place. A
  swipe past the platform threshold or Delete dismisses it. Use the Windows notification duration on Windows
  and five seconds on Uno.

- Restore the Start Menu visuals and center it at the bottom, update the Notification Center and
  Widgets placements, and use a non-activating opening mode for the UWP Desktop Switch Indicator to avoid its
  `NeverActivate` input hooks.

- Add interactive Start Menu, Control Center, Notification Center, App Notification, and Transfer
  Queue examples, and show desktop names in the Desktop Switch Indicator.
- Use per-sample configuration for preview placement and editable settings.

- Rename the WinUI, UWP, and Uno examples to App Notification, Control Center, Desktop Switch
  Indicator, Notification Center, Start Menu, and Widgets. Remove the Severity and Sticky small
  examples.

### Theme resources

- Align flyout default colors with Windows Fluent theme tokens. WinUI and Uno use the token resources
  available to each target, with local fallbacks matching the same Fluent colors where needed.

### Breaking changes and migration

- **Breaking change:** Rename the exposed flyout theme resources to the `DesktopFlyout` prefix.
  Update app resource overrides and `ThemeResource` references from
  `FlyoutOverlayBackgroundBrush`, `FlyoutSeparatorPrimaryBackgroundBrush`,
  `FlyoutSeparatorSecondaryBackgroundBrush`, `DesktopFlyoutIslandBorderBrush`, and
  `DesktopFlyoutIslandBorderThickness` to the keys listed in the
  [API reference](docs/api-reference.md#theme-resources). Remove direct merges of the old
  `DesktopFlyout.xaml` dictionary. Merge `<df:DesktopFlyoutsResources />` into
  `Application.Resources` after `XamlControlsResources` when application XAML uses these keys.
  Presenter styles live in `Themes/DesktopFlyouts.xaml`.
- **Breaking change:** `DesktopMenuFlyout` now derives from `DependencyObject` and exposes a
  typed `IList<MenuFlyoutItemBase>` as `Items`. Continue declaring XAML menu items directly or
  populate `Items` in code in place of `ItemsSource`. Remove styles and templates targeting
  `DesktopMenuFlyout`, any inherited control properties set on it, and overrides of
  `OnApplyTemplate` or `OnItemsChanged`. Customize the individual menu items as needed.
- Keep `DesktopMenuFlyout.IsOpen` aligned with the Windows menu and reopen after native close
  completes. On Uno / X11, rapid show requests use the latest screen point.
- Include the compiled flyout templates in the UWP NuGet package so apps can load the default styles.
- Select explicit Windows 10 or Windows 11 presenter styles by OS build. Uno uses the Linux styles.
  Load the styles from `Themes/DesktopFlyouts.xaml` and theme resources from
  `Themes/DesktopFlyouts_ThemeResources.xaml`.
- Share acrylic color and opacity settings across WinUI and UWP. Keep WinUI island backgrounds
  opaque when the acrylic controller cannot render the material on its target.
- Expose standardized theme-aware surface, overlay, separator, card, and item-state resources from
  all library flavors. Apply the surface background and border resources to islands by default, with
  system window and text colors in the high-contrast theme.
- Document XAML API availability and the built-in volume and network flyouts on Windows 10
  1507, 1809, and 1903 in the [Windows 10 flyout research](docs/windows-compatibility-research.md).
- Document the [Windows 10 1507 shell flyout activation path](docs/windows-compatibility-research.md#activation-request-and-experience-selection)
  and the options for opening a system flyout or showing an app-owned flyout.
- Retire the separate 1507 native UWP probe. Use the unified UWP sample's
  CoreWindow startup and unpackaged profiles to test desktop hosting on Windows 10.

## [4.0.0](https://github.com/0x5bfa/DesktopFlyouts/releases/tag/v4.0.0)

### Breaking changes and migration

- Drop the .NET 9 target and require .NET 10 or later. Applications targeting
  .NET 9 must upgrade to .NET 10. The Uno package remains built against Uno Platform 6.6; Uno
  applications targeting .NET 11 require a future package build against Uno Platform 7.0.
- Rename `DesktopFlyoutIsland.IslandWidth` and `IslandHeight` to `Width` and
  `Height`. Update XAML attributes and C# property references on `DesktopFlyoutIsland` instances.

### Misc

- Define presenter styles in XAML, place default styles after their base styles, and add the
  missing Uno island presenter style.
- Use dependency property generation for WinUI, UWP, and Uno.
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

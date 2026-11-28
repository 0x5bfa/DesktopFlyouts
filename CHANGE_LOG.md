# Changelog

## Unreleased

- Avoid loading `Windows.Graphics.RectInt32` in the .NET Framework CoreWindow backend so it can start on Windows 10 version 1507.

- Fix window class registration on the .NET Framework CoreWindow backend by
  using the native WNDCLASSW layout for popup and tray windows.

- Create the tray callback window with the same module instance used to register
  its class, and report callback-window or shell-registration failures instead
  of silently leaving the icon unavailable.

- Keep the CoreWindow sample running with the desktop message loop while
  its flyout is hidden, so it can receive notification icon callbacks.

- Register the C# CoreWindow sample's tray icon after the host is ready and
  retain the application instance returned by the startup factory until shutdown.

- Create the C# CoreWindow sample's flyout and XAML content on the host's STA
  after startup so the tray click can attach the visual tree.

- Queue CoreWindow flyout transitions and taskbar updates on the Win32 message
  loop to avoid rejected WinRT dispatcher callbacks on .NET Framework. Apply
  flyout animations directly to the CoreWindow composition visual.

- Size the CoreWindow popup to the resolved flyout bounds so desktop blur stays
  inside the flyout. Let the sample island fill the flyout's requested height.

- Place CoreWindow flyouts anchored to tray icons flush against the taskbar edge.

- Animate the CoreWindow flyout and its desktop blur together during opening,
  closing, and swipe to dismiss.

- Make the C# CoreWindow sample's `Program` start and run the XAML application,
  while `App` owns its `DesktopFlyout` and `SystemTrayIcon`. The CoreWindow
  backend now supplies the shared `DesktopFlyout` host implementation.

- Avoid registering `UISettings.AnimationsEnabledChanged` in the .NET Framework
  CoreWindow backend, where the WinRT projection does not provide its event
  accessor. Refresh the animation setting through the host's system-setting messages.

- Load the CoreWindow flyout styles from compiled XAML resources so the .NET
  Framework XAML runtime can resolve the library's internal presenter types,
  and copy the compiled style resource to the app output.

- **Breaking change:** `XamlApplication.Start` now accepts only the application initializer,
  and `Run` takes no arguments. The scope no longer exposes `Content`, `Toggle`, or `Dismiss`.
  Move flyout and tray setup into `App`, use `DesktopFlyout.Show` / `Hide`, and call
  `XamlApplication.Current.Exit()` to end the message loop.

- Use the shared `SystemTrayIcon` in the C# CoreWindow sample and include the
  sample's XAML and manifest in its project.

### Flyout interaction

- Add `HideAfterActivation()` with the Windows notification shrink-and-slide transition.
- Fix swipe tracking in XAML islands. Swipes follow the pointer on the active axis, settle back
  below the dismissal threshold, and leave interactive controls available. Timed swipe-enabled
  flyouts pause while hovered, keyboard-focused, pressed, or being dragged.
- Resolve non-finite swipe thresholds to half the flyout's size along the swipe axis.
- Keep the remaining islands at the anchor or work-area position when items are removed from a
  stretched flyout.

### Sample apps

- Open App Notification at the bottom right by default. Selecting the result or pressing Enter
  or Space on it plays the activation exit. View details expands the result in place. A
  half-width swipe or Delete dismisses it. Use the Windows notification duration on Windows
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
- Document XAML API availability and the built-in volume and network flyouts on Windows 10
  1507, 1809, and 1903 in the [Windows 10 flyout research](docs/windows-compatibility-research.md).
- Add a [native Windows 10 1507 UWP probe](docs/development.md#build-the-1507-native-uwp-probe)
  to the solution with diagnostics for secondary XAML view creation and standalone presentation,
  plus a probe for taskbar-edge placement and the original DWM tray transitions.
- Configure [native UWP remote debugging](docs/development.md#remote-debug-the-1507-native-uwp-sample)
  for the 1507 sample and initialize its entry thread for UWP XAML startup.
- Give the 1507 sample visible labels and buttons on build 10240.
- Use the monitor work area for taskbar-edge placement in the 1507 DWM probe.
- Report the failing window operation and HRESULT in the 1507 DWM probe.
- Add an [unpackaged Win32 popup sample for 1507](docs/development.md#run-the-1507-win32-popup-sample)
  to test hosted system XAML, DWM blur-behind, and tray-edge animation on build 10240.
  Fall back to legacy presenter initialization and report startup HRESULTs in the error dialog.
  Keep the popup and its DWM backdrop inside the monitor work area during the slide.
  Read tray animation timing and easing from the active Windows theme.
  Load the popup layout from a XAML file deployed beside the executable.
- Add `DesktopFlyouts.UwpCoreWindow` and a C# sample for the hosted CoreWindow
  tray popup on older Windows 10 builds.
- Add Visual Studio remote launch profiles for the C# CoreWindow sample on
  Windows 10 1507 and 1809.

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

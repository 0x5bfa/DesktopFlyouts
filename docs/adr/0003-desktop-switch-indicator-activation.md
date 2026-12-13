# 0003. Keep the desktop switch indicator non-activating

- Status: Accepted
- Decision date: 2026-12-04

## Context

The Windows desktop switch indicator briefly displays the destination desktop
name. Keyboard input should stay with the application selected by the desktop
switch. This differs from the interaction model of Control Center, which can
move keyboard focus to its quick actions.

On Windows 11 build `26300.10075`, `CAudioFlyoutController::VirtualDesktopSwitched`
sends the desktop name to the Hardware Confirmator, which also hosts volume and
brightness indicators. The Confirmator sets `WS_EX_NOACTIVATE` on its host HWND
before displaying it. The shell XAML host uses `ShowWindow(SW_SHOWNA)`, and the
text view uses a `TextBlock`.

## Decision

Use the shared `DesktopFlyout` with text-only content for the sample indicator.
Keep `NeverActivate` in the WinUI sample. The Windows XAML Islands host uses
non-activating window styles, handles mouse activation, and uses a thread-local
CBT hook to guard activation and focus. The flyout also suppresses XAML focus.

Keep the UWP sample on `NoActivateOnOpen` while its `NeverActivate` input hooks
remain unvalidated for this scenario. The UWP setting covers initial display.
It allows later activation, so it only meets part of the system indicator's
focus behavior.

## Alternatives considered

- **Use a dedicated host for passive indicators.** Set `WS_EX_NOACTIVATE` before
  showing the HWND, use `SW_SHOWNA` for display, and keep the text view free of
  focusable controls. This would match the system's window-level approach more
  closely. Removing focus hooks or restoration in that host would require
  runtime evidence that it stays non-activating throughout its lifetime.
- **Enable `NeverActivate` for the UWP sample.** This would request the same
  behavior as WinUI. Validate the UWP input path before relying on it for
  protection after the indicator opens.

## Consequences

- The WinUI sample retains the existing protection against focus changes. The
  UWP sample has a narrower activation policy. The samples use demo names and
  their own display trigger.
- Validate any change using foreground and focus events during display, click,
  and automatic dismissal. When testing a real desktop switch, confirm the
  destination application receives keyboard input and that the indicator never
  becomes active. Checking only the final focused window can miss a transient
  activation followed by restoration.

## References

- [DesktopFlyout activation modes](../../src/DesktopFlyouts.Shared/Flyout/DesktopFlyoutActivationMode.cs)
- [XAML Island window activation](../../src/DesktopFlyouts.Shared/Hosting/XamlIslandHostWindow.cs)
- [WinUI sample activation settings](../../samples/DesktopFlyouts.SampleApp.WinUI/TrayIconManager.cs)
- [UWP sample activation settings](../../samples/DesktopFlyouts.SampleApp.Uwp/TrayIconManager.cs)
- `twinui.dll` (`10.0.26100.9549`) — `CAudioFlyoutController::VirtualDesktopSwitched`.
- `Windows.Internal.HardwareConfirmator.dll` (`10.0.26100.9818`) — `HardwareConfirmatorHost::EnsureFrame`.
- `twinui.pcshell.dll` (`10.0.26100.9278`) — `XamlExplorerHostWindow::put_IsVisible`.

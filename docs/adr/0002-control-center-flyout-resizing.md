# 0002. Keep taskbar flyout resizing driven by content

- Status: Accepted
- Decision date: 2026-12-04

## Context

DesktopFlyouts remeasures content changes in an open flyout on the next
rendering frame. It resolves the new bounds from the requested anchor and
applies the position and size together. On Windows, the XAML Islands backend
updates the content bounds and the visible window region within the monitor-sized
host. The CoreWindow backend moves and resizes its native window.

On Windows 11 build `26300.10075`, Control Center calls `SetViewAdapterSize`
when its root grid raises `SizeChanged`. It also passes the grid's
`DesiredSize.Height` to `ShellViewCoordinator.ReportEdgeGestureOffset`. This
ties both the view size and the edge gesture offset to the content layout.
Whether the shell host interpolates the resulting bounds remains unverified.
The 250 ms expand and 450 ms collapse timings found in Notification Center's
XBF apply to its notification grid.

## Decision

Keep the current content-driven layout and anchor resolution. For a flyout
anchored to the bottom taskbar, preserve the taskbar-facing edge as the content
grows or shrinks. Keep the current one-frame layout update for size changes
while the flyout is open.

## Alternatives considered

- **Match Control Center's visible resize behavior.** First measure the visible
  bounds, fixed edge, and update timing when switching between the main view
  and a detail view, such as Wi-Fi. Include different display scaling settings
  and an edge gesture. If the measurements show a gap worth addressing, use the
  same content measurement to update the visible bounds and, where applicable,
  the gesture travel distance. Match the observed timing and anchor behavior.
- **Use the same hosting implementation as Control Center.** This would require
  the private shell view adapter and coordinator, including the host-side
  sizing behavior. The current hosting backends already support content-driven
  resizing and have their own compatibility requirements.

## Consequences

- The default resize path still applies the measured layout without
  interpolating its width or height. Exact timing, clipping, and input-region
  parity with Control Center remain unverified.
- The shell findings come from static analysis on one Windows 11 build.
  A future parity change needs a runtime comparison on the target builds.

## References

- [Open flyout layout and bounds updates](../../src/DesktopFlyouts.Shared/Flyout/DesktopFlyout.Layout.cs)
- [Anchor and work-area resolution](../../src/DesktopFlyouts.Shared/Flyout/DesktopFlyout.Placement.cs)
- [Windows hosting decision](0001-windows-xaml-hosting.md)
- `Windows.UI.QuickActions.dll` (`10.0.26100.9818`) — `ControlCenterPage::OnRootGridSizeChanged` and `ControlCenterPage::SetViewAdapterSize`.

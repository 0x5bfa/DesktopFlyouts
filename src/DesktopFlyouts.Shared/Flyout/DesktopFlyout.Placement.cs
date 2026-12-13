// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Drawing;

#if !HAS_UNO
using System.Collections.Generic;
#endif

#if UWP
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
#elif WASDK
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
#endif

namespace DesktopFlyouts;

public partial class DesktopFlyout
{
	private DesktopFlyoutPosition? _effectivePosition;
	private DesktopFlyoutPosition? _requestedPosition;
	private Rectangle? _lastTrayIconBounds;
	private Rectangle _monitorReferenceBounds;
	private double _lastLayoutScale;
	private bool _placementUpdatePending;
	private DispatcherTimer? _environmentTimer;
	private Rectangle _activeWorkArea;
#if UWP
	private Rectangle _coreWindowTransitionClip;
	private Rectangle? _coreWindowTaskbarBounds;
#endif
	private bool _placeAgainstAnchor;
#if !HAS_UNO
	private TaskbarFlyoutVisibilityLease? _taskbarFlyoutVisibilityLease;
	private TaskbarOverflowFlyoutMonitor? _taskbarOverflowFlyoutMonitor;
	private TaskbarLayoutMonitor? _taskbarLayoutMonitor;
	private List<Windows.Win32.Foundation.HWND> _barWindows = [];
#endif

	private DesktopFlyoutPosition GetPositionWithAnchorGap(double scale)
	{
		var request = _effectivePosition ?? DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight);
		if (IsFloating && request.Anchor is Rectangle anchor && !_placeAgainstAnchor)
		{
			var gap = (int)Math.Ceiling(DesktopFlyoutChromeMetrics.AnchorGap * scale);
			anchor.Offset(request.AnchorSide switch { DesktopFlyoutAnchorSide.Left => -gap, DesktopFlyoutAnchorSide.Right => gap, _ => 0 },
				request.AnchorSide switch { DesktopFlyoutAnchorSide.Above => -gap, DesktopFlyoutAnchorSide.Below => gap, _ => 0 });
			request = DesktopFlyoutPosition.ForAnchor(anchor, request.AnchorSide, request.AnchorAlignment, request.TransitionDirection);
		}
		return request;
	}

	private void InvalidatePlacement()
	{
		if (_disposed || _requestedPosition is null)
		{
			return;
		}

		_placementUpdatePending = true;
		QueueOpenLayoutUpdate();
	}

	private void StartEnvironmentMonitoring()
	{
		StopEnvironmentMonitoring();
#if !HAS_UNO
#if UWP
		if (_host is CoreWindowHostWindow coreHost)
		{
			_taskbarLayoutMonitor = TaskbarLayoutMonitor.TryCreate(_barWindows,
				coreHost.TryPost, InvalidatePlacement);
		}
		else
#endif
#if UWP
		{
			_taskbarLayoutMonitor = TaskbarLayoutMonitor.TryCreate(_barWindows, action =>
			{
				_ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => action());
				return true;
			}, InvalidatePlacement);
		}
#elif WASDK
		_taskbarLayoutMonitor = TaskbarLayoutMonitor.TryCreate(_barWindows,
			action => DispatcherQueue.TryEnqueue(() => action()), InvalidatePlacement);
#endif
#endif
		// Shells do not report every icon rearrangement or appbar registration as a WinEvent.
		// Sample only while visible; native notifications provide the immediate update path.
		_environmentTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
		_environmentTimer.Tick += EnvironmentTimer_Tick;
		_environmentTimer.Start();
	}

	private void StopEnvironmentMonitoring()
	{
		if (_environmentTimer is not null)
		{
			_environmentTimer.Stop();
			_environmentTimer.Tick -= EnvironmentTimer_Tick;
			_environmentTimer = null;
		}
#if !HAS_UNO
		_taskbarLayoutMonitor?.Dispose();
		_taskbarLayoutMonitor = null;
#endif
	}

	private bool RefreshPlacement(bool apply = true)
	{
		if (_disposed || _requestedPosition is null || _host?.IsReady != true)
		{
			return false;
		}

		if (!_requestedPosition.TryResolveTrayIcon(out var position))
		{
			if (_lastTrayIconBounds is not Rectangle lastBounds)
			{
				return false;
			}

			position = DesktopFlyoutPosition.FromTaskbarBounds(lastBounds);
		}

		var trayBounds = position.IsTaskbarAnchor ? position.Anchor : null;
		var reference = position.Anchor ?? _monitorReferenceBounds;
#if UWP
		if (UsesCoreWindow && trayBounds is null && position.Anchor.HasValue)
		{
			// A line on a shared monitor boundary belongs to the side where the flyout opens.
			if (position.AnchorSide == DesktopFlyoutAnchorSide.Left && reference.Width == 0)
			{
				reference.Offset(-1, 0);
			}
			else if (position.AnchorSide == DesktopFlyoutAnchorSide.Above && reference.Height == 0)
			{
				reference.Offset(0, -1);
			}
		}
#endif
		Rectangle monitorBounds;
		Rectangle workArea;
		TaskbarEdge? taskbarEdge = null;
		Rectangle? overflowBounds = null;
#if !HAS_UNO
		workArea = WindowHelpers.ReadDisplayArea(reference, out monitorBounds, out var taskbarBounds, out var windows);
		_barWindows = windows;
		_taskbarLayoutMonitor?.SetWindows(windows);
		if (taskbarBounds is Rectangle taskbar)
		{
			taskbarEdge = WindowHelpers.GetTaskbarEdge(taskbar, monitorBounds);
		}

		if (_taskbarOverflowFlyoutMonitor?.TryGetBounds(out var overflow) == true && overflow.IntersectsWith(monitorBounds))
		{
			overflowBounds = overflow;
		}

		if (trayBounds is Rectangle trayIcon && overflowBounds is null && taskbarBounds is Rectangle bar)
		{
			var edgeAnchor = WindowHelpers.GetTaskbarEdgeAnchor(trayIcon, bar, monitorBounds, out _);
			position = DesktopFlyoutPosition.FromTaskbarBounds(edgeAnchor);
		}
#else
		workArea = WindowHelpers.GetFlyoutWorkAreaRect(position, _monitorReferenceBounds.Location);
		if (!WindowHelpers.TryGetMonitorScreenRect(reference, out monitorBounds))
		{
			monitorBounds = workArea;
		}

		if (trayBounds is Rectangle trayIcon && WindowHelpers.TryGetTaskbarInfoForBounds(trayIcon, out _, out var edge))
		{
			taskbarEdge = edge;
		}
#endif
#if UWP
		// The DWM clip is fixed to the display work area, independent of the popup anchor.
		var transitionClip = workArea;
#endif
		position = position.ResolveTaskbarAnchor(taskbarEdge, monitorBounds, overflowBounds);
#if !HAS_UNO
		if (trayBounds is Rectangle overflowIcon && overflowBounds is Rectangle overflowArea)
		{
			var anchor = DesktopFlyoutPositionResolver.GetOverflowAnchor(overflowIcon, overflowArea,
				position.AnchorSide);
			position = DesktopFlyoutPosition.ForAnchor(anchor, position.AnchorSide, position.AnchorAlignment, position.TransitionDirection);
			workArea = DesktopFlyoutPositionResolver.GetWorkAreaOutsideAnchor(workArea, anchor, position.AnchorSide);
		}
#endif
		var placeAgainstAnchor = overflowBounds is not null;
		var scale = _host.XamlIslandRasterizationScale;
#if UWP
		if (UsesCoreWindow)
		{
			scale = CoreWindowHostWindow.GetMonitorScale(monitorBounds);
		}
#endif
		var changed = _activeWorkArea != workArea || _monitorReferenceBounds != monitorBounds
			|| _effectivePosition?.Anchor != position.Anchor || _effectivePosition?.AnchorSide != position.AnchorSide
			|| _effectivePosition?.AnchorAlignment != position.AnchorAlignment || _effectivePosition?.WorkAreaPosition != position.WorkAreaPosition
			|| _placeAgainstAnchor != placeAgainstAnchor
#if UWP
			|| (UsesCoreWindow && _coreWindowTaskbarBounds != taskbarBounds)
#endif
			|| _lastLayoutScale != scale;
		if (apply)
		{
			_placeAgainstAnchor = placeAgainstAnchor;
			_effectivePosition = position;
			_activeWorkArea = workArea;
#if UWP
			_coreWindowTransitionClip = transitionClip;
			_coreWindowTaskbarBounds = taskbarBounds;
#endif
			_monitorReferenceBounds = monitorBounds;
			_lastLayoutScale = scale;
			_placementUpdatePending = false;
			_lastTrayIconBounds = trayBounds;
			if (changed && IsStretched(IslandsOrientation is Orientation.Vertical))
			{
				Presenter.InvalidateLayout();
			}
#if !HAS_UNO
			if (trayBounds is Rectangle currentTray)
			{
				EnsureTaskbarFlyoutVisibilityLease(currentTray);
			}
#endif
		}

		return changed;
	}

	private void EnvironmentTimer_Tick(object? sender, object e)
	{
		if (!_disposed && RefreshPlacement(apply: false))
		{
			InvalidatePlacement();
		}
	}

#if !HAS_UNO
	private void UpdateTaskbarFlyoutVisibilityLease(DesktopFlyoutPosition position)
	{
		_taskbarOverflowFlyoutMonitor?.Dispose();
		_taskbarOverflowFlyoutMonitor = null;

		if (!position.IsTaskbarAnchor || position.Anchor is not Rectangle anchorBounds)
		{
			ReleaseTaskbarFlyoutVisibilityLease();
			return;
		}

#if UWP
		if (_host is CoreWindowHostWindow coreHost)
		{
			_taskbarOverflowFlyoutMonitor = TaskbarOverflowFlyoutMonitor.TryCreate(
				anchorBounds, coreHost.TryPost, OnTaskbarOverflowFlyoutClosed);
			return;
		}
#endif
#if UWP
		_taskbarOverflowFlyoutMonitor = TaskbarOverflowFlyoutMonitor.TryCreate(
			anchorBounds,
			action =>
			{
				_ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => action());
				return true;
			},
			OnTaskbarOverflowFlyoutClosed);
#elif WASDK
		_taskbarOverflowFlyoutMonitor = TaskbarOverflowFlyoutMonitor.TryCreate(
			anchorBounds,
			action => DispatcherQueue.TryEnqueue(() => action()),
			OnTaskbarOverflowFlyoutClosed);
#endif

		EnsureTaskbarFlyoutVisibilityLease(anchorBounds);
	}

	private void EnsureTaskbarFlyoutVisibilityLease(Rectangle anchorBounds)
	{
		if (_taskbarFlyoutVisibilityLease?.IsForAnchor(anchorBounds) == true)
		{
			return;
		}

		var newLease = TaskbarFlyoutVisibilityLease.TryAcquire(anchorBounds);
		var previousLease = _taskbarFlyoutVisibilityLease;
		_taskbarFlyoutVisibilityLease = newLease;
		previousLease?.Dispose();
	}

	private void ReleaseTaskbarFlyoutVisibilityLease()
	{
		_taskbarOverflowFlyoutMonitor?.Dispose();
		_taskbarOverflowFlyoutMonitor = null;
		_taskbarFlyoutVisibilityLease?.Dispose();
		_taskbarFlyoutVisibilityLease = null;
	}

	private void OnTaskbarOverflowFlyoutClosed()
	{
		_taskbarOverflowFlyoutMonitor = null;
		InvalidatePlacement();
	}

	private void HostWindow_DisplayAreaChanged(object? sender, EventArgs e)
	{
		InvalidatePlacement();
	}
#endif
}

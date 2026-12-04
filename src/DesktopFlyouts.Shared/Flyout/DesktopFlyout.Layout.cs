// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Drawing;
using Windows.Graphics;

#if UWP
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
#elif WASDK
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
#endif

namespace DesktopFlyouts;

public partial class DesktopFlyout
{
	private double HostShadowMargin => UsesCoreWindow ? 0 : DesktopFlyoutChromeMetrics.ShadowMargin;
	private DesktopFlyoutPopupDirection _activePopupDirection = DesktopFlyoutPopupDirection.BottomToTop;
	private bool _isUpdatingOpenFlyoutLayout;
	private bool _isOpenFlyoutLayoutUpdateQueued;
	private bool _layoutUpdatePending;
#if !HAS_UNO
	private Rectangle _hostBounds;
#endif

	internal bool IsContentSized(bool isVertical)
	{
		return isVertical
		? double.IsNaN(Height) && VerticalAlignment is not VerticalAlignment.Stretch
		: double.IsNaN(Width) && HorizontalAlignment is not HorizontalAlignment.Stretch;
	}

	private bool IsStretched(bool isVertical)
	{
		return isVertical
			? double.IsNaN(Height) && VerticalAlignment is VerticalAlignment.Stretch
			: double.IsNaN(Width) && HorizontalAlignment is HorizontalAlignment.Stretch;
	}

	internal double GetIslandStackOffset(bool isVertical, double viewportLength, double unusedLength)
	{
		if (unusedLength <= 0 || _position is null || !IsStretched(isVertical))
		{
			return 0;
		}

		// Place the occupied stack as if it were content-sized along the stacking axis.
		var scale = _lastLayoutScale;
		var workArea = GetVisualWorkArea(scale);
		var request = GetPlacementRequest(scale);
		var viewportPixels = (int)Math.Ceiling(viewportLength * scale);
		var stackPixels = (int)Math.Ceiling((viewportLength - unusedLength) * scale);
		var viewportSize = isVertical ? new Size(1, viewportPixels) : new Size(viewportPixels, 1);
		var stackSize = isVertical ? new Size(1, stackPixels) : new Size(stackPixels, 1);
		var viewport = DesktopFlyoutPositionResolver.Resolve(request, workArea, viewportSize).Bounds;
		var stack = DesktopFlyoutPositionResolver.Resolve(request, workArea, stackSize).Bounds;
		var offset = isVertical ? stack.Top - viewport.Top : stack.Left - viewport.Left;
		return Math.Max(0, Math.Min(offset / scale, unusedLength));
	}

	internal void OnIslandLayoutChanged()
	{
		Presenter_LayoutInvalidated(this, EventArgs.Empty);
	}

	private DesktopFlyoutPopupDirection UpdateFlyoutRegion(bool activateHost = false)
	{
		if (_host?.IsReady != true || RootGrid is null)
		{
			return _activePopupDirection;
		}

#if !HAS_UNO
		if (!UsesCoreWindow) UpdateHostBounds(activateHost);
#endif
		var scale = GetLayoutScale();
		var frame = _hostContainer.DesiredSize;
		var workArea = GetVisualWorkArea(scale);
		var shadow = Math.Ceiling(HostShadowMargin * scale);
		var regionWidth = Math.Max(1, (int)Math.Ceiling(Math.Min(Math.Max(0, frame.Width * scale - 2 * shadow), workArea.Width)));
		var regionHeight = Math.Max(1, (int)Math.Ceiling(Math.Min(Math.Max(0, frame.Height * scale - 2 * shadow), workArea.Height)));
		var resolvedPosition = DesktopFlyoutPositionResolver.Resolve(
			GetPlacementRequest(scale),
			workArea,
			new Size(regionWidth, regionHeight));
		var visualBounds = resolvedPosition.Bounds;
#if !HAS_UNO
		var monitor = _hostBounds;
#else
		var monitor = _monitorReferenceBounds;
#endif
		// DWM applies blur to the entire parent HWND in CoreWindow mode.
		var bounds = UsesCoreWindow ? visualBounds : DesktopFlyoutChromeMetrics.IncludeShadow(visualBounds, monitor, scale);
		_hostContainer.SetShadowInsets(new((visualBounds.Left - bounds.Left) / scale, (visualBounds.Top - bounds.Top) / scale,
			(bounds.Right - visualBounds.Right) / scale, (bounds.Bottom - visualBounds.Bottom) / scale));

#if UWP
		if (UsesCoreWindow)
		{
			var region = new RectInt32 { X = bounds.X, Y = bounds.Y, Width = bounds.Width, Height = bounds.Height };
			_host.MoveAndResize(region, activateHost);
			_hostContainer.Width = bounds.Width / scale;
			_hostContainer.Height = bounds.Height / scale;
			_hostContainer.Arrange(new(0, 0, _hostContainer.Width, _hostContainer.Height));
			_hostContainer.UpdateLayout();
			return resolvedPosition.TransitionDirection;
		}
#endif
#if !HAS_UNO
		// Apply position and size in one XAML layout without resizing the native viewport.
		var hostLayout = DesktopFlyoutHostLayout.Create(_hostBounds, bounds, scale);
		_hostContainer.Width = hostLayout.DipRegion.Width;
		_hostContainer.Height = hostLayout.DipRegion.Height;
		Canvas.SetLeft(_hostContainer, hostLayout.DipRegion.X);
		Canvas.SetTop(_hostContainer, hostLayout.DipRegion.Y);
		_hostCanvas!.UpdateLayout();
		_host.SetHWndRectRegion(new RectInt32
		{
			X = hostLayout.RelativePhysicalRegion.X,
			Y = hostLayout.RelativePhysicalRegion.Y,
			Width = hostLayout.RelativePhysicalRegion.Width,
			Height = hostLayout.RelativePhysicalRegion.Height,
		});
#else
		var region = new RectInt32() { X = bounds.X, Y = bounds.Y, Width = bounds.Width, Height = bounds.Height };
		_host.MoveAndResize(region, activateHost);
		_hostContainer.Arrange(new(0, 0, bounds.Width / scale, bounds.Height / scale));
		_hostContainer.UpdateLayout();
#endif

		return resolvedPosition.TransitionDirection;
	}

	private void UpdateOpenFlyoutLayout()
	{
		if (_disposed ||
			!IsOpen ||
			_isPopupAnimationPlaying ||
			IsSwipeDismissInProgress ||
			_isUpdatingOpenFlyoutLayout ||
			_isOpenFlyoutLayoutUpdateQueued ||
			RootGrid is null ||
			_host?.IsReady != true)
		{
			return;
		}

		// Coalesce property and LayoutUpdated notifications into one content layout per frame.
		_isOpenFlyoutLayoutUpdateQueued = true;
		CompositionTarget.Rendering += OpenFlyoutLayout_Rendering;
	}

	private void CancelOpenFlyoutLayoutUpdate()
	{
		if (!_isOpenFlyoutLayoutUpdateQueued)
		{
			return;
		}

		CompositionTarget.Rendering -= OpenFlyoutLayout_Rendering;
		_isOpenFlyoutLayoutUpdateQueued = false;
	}

	private void MeasureFlyoutLayout()
	{
		var scale = GetLayoutScale();
		var area = GetVisualWorkArea(scale);
		var shadow = Math.Ceiling(HostShadowMargin * scale) / scale;
		_hostContainer.SetAvailableSize(new(area.Width / scale + 2 * shadow, area.Height / scale + 2 * shadow), new Thickness(shadow));
		Presenter.ApplyTemplate();
		_hostContainer.Measure(new(area.Width / scale + 2 * shadow, area.Height / scale + 2 * shadow));
	}

	private double GetLayoutScale()
	{
		if (UsesCoreWindow)
		{
			return _lastLayoutScale > 0 ? _lastLayoutScale : 1.0D;
		}
		return _host?.XamlIslandRasterizationScale ?? 1.0D;
	}

	private Rectangle GetVisualWorkArea(double scale)
	{
		var area = DesktopFlyoutChromeMetrics.InsetWorkArea(_activeWorkArea, scale);
		if (_placeAgainstAnchor && _position is not null)
		{
			area = _position.AnchorSide switch
			{
				DesktopFlyoutAnchorSide.Above => Rectangle.FromLTRB(area.Left, area.Top, area.Right, _activeWorkArea.Bottom),
				DesktopFlyoutAnchorSide.Below => Rectangle.FromLTRB(area.Left, _activeWorkArea.Top, area.Right, area.Bottom),
				DesktopFlyoutAnchorSide.Left => Rectangle.FromLTRB(area.Left, area.Top, _activeWorkArea.Right, area.Bottom),
				_ => Rectangle.FromLTRB(_activeWorkArea.Left, area.Top, area.Right, area.Bottom),
			};
		}
		return area;
	}

#if !HAS_UNO
	private void UpdateHostBounds(bool activate)
	{
		var bounds = WindowHelpers.TryGetMonitorScreenRect(_monitorReferenceBounds, out var monitorBounds)
			? monitorBounds
			: _activeWorkArea;
		if (_hostBounds == bounds)
		{
			return;
		}

		_host?.Maximize(bounds, activate);
		_hostBounds = bounds;
	}

	private void PrepareHostContainerLayout(bool activate = false)
	{
		if (!UsesCoreWindow) UpdateHostBounds(activate);
		_hostContainer.Width = double.NaN;
		_hostContainer.Height = double.NaN;
	}
#endif

	private void Presenter_LayoutInvalidated(object? sender, EventArgs e)
	{
		if (!_isUpdatingOpenFlyoutLayout)
		{
			_layoutUpdatePending = true;
			UpdateOpenFlyoutLayout();
		}
	}

	private void OpenFlyoutLayout_Rendering(object? sender, object e)
	{
		CancelOpenFlyoutLayoutUpdate();

		if (_disposed ||
			!IsOpen ||
			_isPopupAnimationPlaying ||
			IsSwipeDismissInProgress ||
			_isUpdatingOpenFlyoutLayout ||
			RootGrid is null ||
			_host?.IsReady != true)
		{
			return;
		}

		_isUpdatingOpenFlyoutLayout = true;

		try
		{
			RefreshPlacement();
#if !HAS_UNO
			PrepareHostContainerLayout();
#endif
			MeasureFlyoutLayout();
			_layoutUpdatePending = false;
			UpdateFocusSuppression();
			_activePopupDirection = UpdateFlyoutRegion();
			UpdateSwipeDismissManipulationMode();
			SetOpenTransform();
		}
		finally
		{
			_isUpdatingOpenFlyoutLayout = false;
		}

		if (_placementUpdatePending || _layoutUpdatePending)
		{
			UpdateOpenFlyoutLayout();
		}
	}
}

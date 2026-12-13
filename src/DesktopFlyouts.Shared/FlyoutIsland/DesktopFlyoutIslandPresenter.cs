// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Numerics;
#if UWP
using Windows.UI;
using DrawingRectangle = System.Drawing.Rectangle;
using Rect = Windows.Foundation.Rect;
#endif

#if UWP
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Composition;
#elif WASDK
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Hosting;
#if !HAS_UNO
using Microsoft.UI.Composition;
#endif
#endif

#if !HAS_UNO
using Windows.UI.ViewManagement;
#endif

namespace DesktopFlyouts;

internal sealed partial class DesktopFlyoutIslandPresenter : ContentControl
{
	private readonly DesktopFlyout _owner;
	private object? _item;
	private DesktopFlyoutIsland? _definition;
	private Grid? _root;
	private ContentPresenter? _contentPresenter;
#if UWP
	private DesktopFlyoutContactEdges _frameBorderEdges;
#endif
	private bool _hasItem;
#if !HAS_UNO
	private CompositionRoundedRectangleGeometry? _clipGeometry;
	private CompositionGeometricClip? _contentClip;
	private ThemeShadow? _rootShadow;
#endif
#if WASDK && !HAS_UNO
	private SystemBackdropElement? _backdrop;
	private DesktopFlyoutAcrylicBackdrop? _ownedBackdrop;
#endif

	internal GridLength IslandWidth
	{
		get
		{
			return _definition?.Width ?? GridLength.Auto;
		}
	}

	internal GridLength IslandHeight
	{
		get
		{
			return _definition?.Height ?? GridLength.Auto;
		}
	}

	internal DesktopFlyoutIslandPresenter(DesktopFlyout owner)
	{
		_owner = owner;
		Style = DesktopFlyoutsResources.GetPresenterStyle("DesktopFlyoutIslandPresenterStyle");

		Loaded += (_, _) => { UpdateChrome(force: true); UpdateContentClip(); };
		Unloaded += (_, _) => { ClearOwnerBackdrop(); ReleaseClip(); };
		SizeChanged += (_, _) => _owner.OnIslandLayoutChanged();
	}

	internal void SetItem(object item)
	{
		ClearItem();
		_item = item;
		_hasItem = true;
		_definition = item as DesktopFlyoutIsland;
		if (_definition is not null)
		{
			_definition.Attach(this);
			_definition.Changed += Definition_Changed;
		}
		RefreshContent();
	}

	private void Definition_Changed(object? sender, EventArgs e)
	{
		RefreshContent();
		_owner.Presenter.InvalidateLayout();
	}

	internal void RefreshContent()
	{
		ContentTemplate = _definition?.ContentTemplate ?? _owner.IslandTemplate;
		ContentTemplateSelector = _definition?.ContentTemplate is null ? _owner.IslandTemplateSelector : null;
		Content = _definition is null ? _item : _definition.Content;
		Visibility = _definition?.Visibility ?? Visibility.Visible;
		UpdateContentClip();
	}

	internal void ClearItem()
	{
		if (_definition is not null)
		{
			_definition.Changed -= Definition_Changed;
			_definition.Detach(this);
		}
		_definition = null;
		_item = null;
		_hasItem = false;
		Content = null;
		ClearOwnerBackdrop();
#if WASDK && !HAS_UNO
		if (_ownedBackdrop is not null)
		{
			_ownedBackdrop.ControllerConnectionChanged -= UpdateBackdropBackground;
			_ownedBackdrop = null;
		}
#endif
		ReleaseClip();
	}

	protected override void OnApplyTemplate()
	{
#if WASDK && !HAS_UNO
		ClearOwnerBackdrop();
#endif
		base.OnApplyTemplate();

		_root = GetTemplateChild("PART_RootGrid") as Grid
			?? throw new InvalidOperationException($"Could not find PART_RootGrid in the given {nameof(DesktopFlyoutIslandPresenter)}'s style.");
		_contentPresenter = GetTemplateChild("PART_MainContentPresenter") as ContentPresenter
			?? throw new InvalidOperationException("The library island template has no main content presenter.");
#if UWP
		_frameBorderEdges = DesktopFlyoutContactEdges.None;
#endif

		_root.SizeChanged += (_, _) => UpdateContentClip();
		_contentPresenter.SizeChanged += (_, _) => UpdateContentClip();

#if !HAS_UNO
		if (!_owner.UsesCoreWindow
#if UWP
			&& OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362)
#endif
		)
		{
			_rootShadow = _root.Shadow as ThemeShadow;
		}
#endif

#if WASDK && !HAS_UNO
		_backdrop = GetTemplateChild("PART_Backdrop") as SystemBackdropElement
			?? throw new InvalidOperationException("The library island template has no system backdrop element.");
#endif

		UpdateChrome();
	}

#if UWP
	internal void UpdateCoreWindowBorder(UIElement host, DrawingRectangle windowBounds, double scale,
		DrawingRectangle screen, DrawingRectangle? taskbar)
	{
		if (_root is null)
		{
			return;
		}

		var edges = DesktopFlyoutContactEdges.None;
		if (ActualWidth > 0 && ActualHeight > 0)
		{
			var frame = TransformToVisual(host).TransformBounds(new Rect(0, 0, ActualWidth, ActualHeight));
			var physicalFrame = DrawingRectangle.FromLTRB(
				windowBounds.Left + (int)Math.Round(frame.Left * scale),
				windowBounds.Top + (int)Math.Round(frame.Top * scale),
				windowBounds.Left + (int)Math.Round(frame.Right * scale),
				windowBounds.Top + (int)Math.Round(frame.Bottom * scale));
			edges = DesktopFlyoutChromeMetrics.GetContactEdges(physicalFrame, screen, taskbar);
		}
		if (_frameBorderEdges == edges)
		{
			return;
		}

		UpdateEdge(DesktopFlyoutContactEdges.Left, "LeftVisible", "LeftHidden");
		UpdateEdge(DesktopFlyoutContactEdges.Top, "TopVisible", "TopHidden");
		UpdateEdge(DesktopFlyoutContactEdges.Right, "RightVisible", "RightHidden");
		UpdateEdge(DesktopFlyoutContactEdges.Bottom, "BottomVisible", "BottomHidden");

		void UpdateEdge(DesktopFlyoutContactEdges edge, string visible, string hidden)
		{
			if (((_frameBorderEdges ^ edges) & edge) == 0)
			{
				return;
			}
			if (VisualStateManager.GoToState(this, (edges & edge) == 0 ? visible : hidden, useTransitions: false))
			{
				_frameBorderEdges ^= edge;
			}
		}
	}
#endif

	internal void UpdateChrome(bool force = false)
	{
		if (_root is null || !_hasItem)
		{
			return;
		}

		var light = TaskbarTheme.IsLight();
		RequestedTheme = light ? ElementTheme.Light : ElementTheme.Dark;

#if !HAS_UNO
		var highContrast = new AccessibilitySettings().HighContrast;
		if (highContrast)
		{
			if (!_owner.UsesCoreWindow
#if UWP
				&& OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362)
#endif
			)
			{
				_root.Shadow = null;
			}
			var settings = new UISettings();
			ClearOwnerBackdrop();
			_root.Background = new SolidColorBrush(settings.GetColorValue(UIColorType.Background));
			return;
		}
		if (!_owner.UsesCoreWindow
#if UWP
			&& OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362)
#endif
		)
		{
			_root.Shadow ??= _rootShadow;
		}
#endif

#if WASDK && !HAS_UNO
		if (_backdrop is not null)
		{
			if (_ownedBackdrop is null || _ownedBackdrop.UseLightTheme != light)
			{
				ClearOwnerBackdrop();
				if (_ownedBackdrop is not null)
				{
					_ownedBackdrop.ControllerConnectionChanged -= UpdateBackdropBackground;
				}
				_ownedBackdrop = new DesktopFlyoutAcrylicBackdrop(light);
				_ownedBackdrop.ControllerConnectionChanged += UpdateBackdropBackground;
			}
			else if (force)
			{
				ClearOwnerBackdrop();
			}

			UpdateBackdropBackground();
			if (!ReferenceEquals(_backdrop.SystemBackdrop, _ownedBackdrop))
			{
				_backdrop.SystemBackdrop = _ownedBackdrop;
			}
		}
#elif UWP
		if (_owner.UsesCoreWindow)
		{
			var color = light ? Color.FromArgb(255, 243, 243, 243) : Color.FromArgb(255, 32, 32, 32);
			if (CoreWindowHostWindow.IsWindows1809 && _owner.IsHostBackdropBrushEnabled)
			{
				_root.Background = new AcrylicBrush
				{
					BackgroundSource = AcrylicBackgroundSource.Backdrop,
					TintColor = color,
					TintOpacity = 0.75,
					FallbackColor = color,
				};
			}
			else
			{
				if (_owner.IsHostBackdropBrushEnabled) color.A = 204;
				_root.Background = new SolidColorBrush(color);
			}
		}
		else if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763))
		{
			var useAccent = TaskbarTheme.UsesAccentColor();
			if (force || _root.Background is not DesktopFlyoutBackdropBrush brush || brush.UseLightTheme != light || brush.UseAccent != useAccent)
			{
				var compositor = ElementCompositionPreview.GetElementVisual(_root).Compositor;
				_root.Background = new DesktopFlyoutBackdropBrush(compositor, DesktopFlyoutBackdropKind.DesktopAcrylic,
					light, useAccent, _owner.IsHostBackdropBrushEnabled);
			}
		}
#else
		// Theme resources supply Uno's default surface background.
#endif
	}

#if WASDK && !HAS_UNO
	private void UpdateBackdropBackground()
	{
		if (!_hasItem || _root is null || _ownedBackdrop is null)
		{
			return;
		}

		if (_ownedBackdrop.HasConnectedController)
		{
			_root.Background = null;
			return;
		}

		var fallbackColor = _ownedBackdrop.FallbackColor;
		if (_root.Background is not SolidColorBrush brush || brush.Color != fallbackColor)
		{
			_root.Background = new SolidColorBrush(fallbackColor);
		}
	}
#endif

	internal void ClearOwnerBackdrop()
	{
#if WASDK && !HAS_UNO
		if (_backdrop?.SystemBackdrop is DesktopFlyoutSystemBackdrop backdrop)
		{
			backdrop.ClearFrom(_backdrop);
		}
#elif UWP
		if (!_owner.UsesCoreWindow && _root?.Background is DesktopFlyoutBackdropBrush)
		{
			_root.Background = null;
		}
#endif
	}

	private void UpdateContentClip()
	{
		if (_contentPresenter is null || !_hasItem)
		{
			return;
		}
#if !HAS_UNO
		if (!_owner.UsesCoreWindow
#if UWP
			&& OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763)
#endif
		)
		{
			var visual = ElementCompositionPreview.GetElementVisual(_contentPresenter);
			_clipGeometry ??= visual.Compositor.CreateRoundedRectangleGeometry();
			_contentClip ??= visual.Compositor.CreateGeometricClip(_clipGeometry);
			_clipGeometry.CornerRadius = new Vector2((float)_contentPresenter.CornerRadius.TopLeft);
			_clipGeometry.Size = new Vector2(
				(float)Math.Max(0, Math.Min(_contentPresenter.ActualWidth, (_root?.ActualWidth ?? 0) - 2)),
				(float)Math.Max(0, Math.Min(_contentPresenter.ActualHeight, (_root?.ActualHeight ?? 0) - 2)));
			visual.Clip = _contentClip;
			return;
		}
#endif
		_contentPresenter.Clip = new RectangleGeometry { Rect = new(0, 0,
			Math.Max(0, Math.Min(_contentPresenter.ActualWidth, (_root?.ActualWidth ?? 0) - 2)),
			Math.Max(0, Math.Min(_contentPresenter.ActualHeight, (_root?.ActualHeight ?? 0) - 2))) };
	}

	private void ReleaseClip()
	{
#if !HAS_UNO
		if (_owner.UsesCoreWindow
#if UWP
			|| !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763)
#endif
		)
		{
			if (_contentPresenter is not null) _contentPresenter.Clip = null;
			return;
		}

		if (_contentPresenter is not null && _contentClip is not null)
		{
			ElementCompositionPreview.GetElementVisual(_contentPresenter).Clip = null;
		}

		_contentClip?.Dispose();
		_clipGeometry?.Dispose();
		_contentClip = null;
		_clipGeometry = null;
#endif
	}
}

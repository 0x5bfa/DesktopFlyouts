// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Numerics;

#if UWP
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Animation;
#elif WASDK
#if !HAS_UNO
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
#else
using Microsoft.UI.Xaml.Hosting;
#endif
using Microsoft.UI.Xaml.Media.Animation;
#endif

namespace DesktopFlyouts;

public partial class DesktopFlyout
{
	private bool IsVerticalSlide => _activePopupDirection is DesktopFlyoutPopupDirection.BottomToTop or DesktopFlyoutPopupDirection.TopToBottom;

#if UWP
	private double _slideX, _slideY;
#endif
	private Storyboard? _activationCloseStoryboard;

	private void StartActivationCloseAnimation()
	{
		var rootGrid = _presenterRootGrid!;
		rootGrid.RenderTransform = new CompositeTransform();
		rootGrid.RenderTransformOrigin = new(0.5, 0.5);

		// Windows 11 ToastStoryboard_Activated shrinks around the center, then slides out.
		var storyboard = new Storyboard { Duration = new Duration(TimeSpan.FromMilliseconds(667)) };
		AddTrack("ScaleX", 0, 1, 333, 0.9, new(0.17, 0), new(0, 1));
		AddTrack("ScaleY", 0, 1, 333, 0.9, new(0.17, 0), new(0, 1));
		AddTrack("TranslateX", 500, 0, 667, 400, new(1, 0), new(1, 1));

		_activationCloseStoryboard = storyboard;
		storyboard.Completed += ActivationCloseStoryboard_Completed;
		storyboard.Begin();

		void AddTrack(string property, int startMilliseconds, double from, int endMilliseconds, double to,
			Windows.Foundation.Point controlPoint1, Windows.Foundation.Point controlPoint2)
		{
			var track = new DoubleAnimationUsingKeyFrames { EnableDependentAnimation = true };
			track.KeyFrames.Add(new LinearDoubleKeyFrame
			{
				KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(startMilliseconds)),
				Value = from,
			});
			track.KeyFrames.Add(new SplineDoubleKeyFrame
			{
				KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(endMilliseconds)),
				KeySpline = new KeySpline { ControlPoint1 = controlPoint1, ControlPoint2 = controlPoint2 },
				Value = to,
			});
			Storyboard.SetTarget(track, rootGrid);
			Storyboard.SetTargetProperty(track, $"(UIElement.RenderTransform).(CompositeTransform.{property})");
			storyboard.Children.Add(track);
		}
	}

	private void StopActivationCloseAnimation()
	{
		if (_activationCloseStoryboard is not { } storyboard)
		{
			return;
		}

		_activationCloseStoryboard = null;
		storyboard.Completed -= ActivationCloseStoryboard_Completed;
		storyboard.Stop();
		_presenterRootGrid?.ClearValue(UIElement.RenderTransformProperty);
		_presenterRootGrid?.ClearValue(UIElement.RenderTransformOriginProperty);
	}

	private IFlyoutAnimation CreateFlyoutTranslationAnimation(bool opening, bool fromCurrentTransform = false)
	{
		var popupDirection = _activePopupDirection;
		var isVertical = IsVerticalSlide;
		var closedOffset = isVertical ? GetClosedYOffset(popupDirection) : GetClosedXOffset(popupDirection);
		var currentOffset = isVertical ? GetRootTranslationY() : GetRootTranslationX();
		var from = opening
			? fromCurrentTransform ? currentOffset : closedOffset
			: fromCurrentTransform ? currentOffset : 0;
		var to = opening ? 0 : fromCurrentTransform ? GetSwipeDismissEndOffset() : closedOffset;
		var duration = GetFlyoutSlideTiming(opening, isVertical, out var controlPoint1, out var controlPoint2);
		if (fromCurrentTransform && (!opening || s_swipeDismissStyle == SwipeDismissStyle.Windows10Early))
		{
			// The swipe timeline uses 0.4 ms per DIP. Early Windows 10 also reverses this timeline to restore.
			var ticks = Math.Abs((long)(to * 4) - (long)(from * 4)) * 1000;
			duration = TimeSpan.FromTicks(Math.Max(TimeSpan.TicksPerMillisecond, ticks));
			controlPoint1 = Vector2.Zero;
			controlPoint2 = Vector2.One;
		}

#if UWP
		if (_host is CoreWindowHostWindow coreHost)
		{
			if (!fromCurrentTransform)
			{
				duration = TimeSpan.FromMilliseconds(opening ? 500 : 167);
				controlPoint1 = new Vector2(0.1F, 0.9F);
				controlPoint2 = new Vector2(0.2F, 1.0F);
			}

			if (CoreWindowHostWindow.IsWindows1809)
			{
				var root = _presenterRootGrid ?? throw new InvalidOperationException($"{DesktopFlyoutPresenter.RootGridPartName} is not initialized.");
				var property = isVertical ? "Translation.Y" : "Translation.X";
				// 1809 rejects GetElementVisual on an element that uses UIElement.Translation.
				var compositor = Window.Current.Compositor;
				if (fromCurrentTransform)
				{
					return CompositionFlyoutAnimation.CreateTranslation(
						root, property, (float)from, (float)to, duration, controlPoint1, controlPoint2, compositor: compositor);
				}

				// The layout panel clips both the content and its brush at the fixed HWND bounds.
				var distance = GetCoreWindow1809SlideDistance(closedOffset);
				return CompositionFlyoutAnimation.CreateTranslation(root, property,
					opening ? distance : 0, opening ? 0 : distance, duration, controlPoint1, controlPoint2,
					fadeIn: opening, compositor: compositor);
			}

			return new CoreWindowHwndSlideAnimation(coreHost, duration, controlPoint1, controlPoint2, progress =>
			{
				var offset = from + (to - from) * progress;
				SetRootTranslation(isVertical ? 0 : offset, isVertical ? offset : 0);
			});
		}

		if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763))
		{
			throw new PlatformNotSupportedException("Composition flyout animations require Windows build 17763 or later.");
		}
#endif
		var rootGrid = _presenterRootGrid ?? throw new InvalidOperationException($"{DesktopFlyoutPresenter.RootGridPartName} is not initialized.");
#if HAS_UNO
		var targetProperty = isVertical ? "Offset.Y" : "Offset.X";
#else
		var targetProperty = isVertical ? "Translation.Y" : "Translation.X";
#endif
		return CompositionFlyoutAnimation.CreateTranslation(
			rootGrid, targetProperty, (float)from, (float)to, duration, controlPoint1, controlPoint2);
	}

	private static TimeSpan GetFlyoutSlideTiming(bool opening, bool isVertical, out Vector2 controlPoint1, out Vector2 controlPoint2)
	{
		controlPoint1 = opening ? new Vector2(0.1F, 0.9F) : new Vector2(0.2F, 0.0F);
		controlPoint2 = opening ? new Vector2(0.4F, 1.0F) : new Vector2(0.9F, 0.0F);
		return opening
			? isVertical ? TimeSpan.FromMilliseconds(267) : TimeSpan.FromMilliseconds(167)
			: isVertical ? TimeSpan.FromMilliseconds(200) : TimeSpan.FromMilliseconds(167);
	}

	private void SetOpenTransform()
	{
		if (_presenterRootGrid is not null)
		{
			_presenterRootGrid.Opacity = 1;
		}
		SetRootTranslation(0, 0);
	}

	private void SetClosedTransform(DesktopFlyoutPopupDirection popupDirection)
	{
		var x = GetClosedXOffset(popupDirection);
		var y = GetClosedYOffset(popupDirection);
#if UWP
		if (UsesCoreWindow && CoreWindowHostWindow.IsWindows1809)
		{
			if (_presenterRootGrid is { } root) root.Opacity = 0;
			SetRootTranslation(GetCoreWindow1809SlideDistance(x), GetCoreWindow1809SlideDistance(y));
			return;
		}
#endif
		if (_presenterRootGrid is not null)
		{
			_presenterRootGrid.Opacity = 1;
		}
		SetRootTranslation(x, y);
	}

	private double GetRootTranslationX()
	{
#if UWP
		if (UsesCoreWindow)
		{
			return _slideX;
		}
		if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763)) return 0;
#endif
#if HAS_UNO
		return _presenterRootGrid is null ? 0 : ElementCompositionPreview.GetElementVisual(_presenterRootGrid).Offset.X;
#else
		return _presenterRootGrid?.Translation.X ?? 0;
#endif
	}

	private double GetRootTranslationY()
	{
#if UWP
		if (UsesCoreWindow)
		{
			return _slideY;
		}
		if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763)) return 0;
#endif
#if HAS_UNO
		return _presenterRootGrid is null ? 0 : ElementCompositionPreview.GetElementVisual(_presenterRootGrid).Offset.Y;
#else
		return _presenterRootGrid?.Translation.Y ?? 0;
#endif
	}

	private void SetRootTranslation(double x, double y)
	{
#if UWP
		if (UsesCoreWindow)
		{
			_slideX = x;
			_slideY = y;
			if (CoreWindowHostWindow.IsWindows1809)
			{
				if (_presenterRootGrid is { } root) root.Translation = new Vector3((float)x, (float)y, 0);
			}
			else
			{
				ApplyCoreWindowSlideOffset();
			}
			return;
		}
		if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763)) return;
#endif
		if (_presenterRootGrid is not null)
		{
#if HAS_UNO
			ElementCompositionPreview.GetElementVisual(_presenterRootGrid).Offset = new Vector3((float)x, (float)y, 0);
#else
			_presenterRootGrid.Translation = new Vector3((float)x, (float)y, 0);
#endif
		}
	}

#if UWP
	private static float GetCoreWindow1809SlideDistance(double offset) => 80 * Math.Sign(offset);

	private void ApplyCoreWindowSlideOffset()
	{
		if (_host is CoreWindowHostWindow host)
		{
			var scale = GetLayoutScale();
			host.SetSlideOffset((int)Math.Round(_slideX * scale), (int)Math.Round(_slideY * scale));
		}
	}
#endif

	private double GetClosedXOffset(DesktopFlyoutPopupDirection popupDirection)
	{
		return popupDirection switch
		{
			DesktopFlyoutPopupDirection.LeftToRight => -Math.Ceiling(_layoutPanel.ContentBounds.Right),
			DesktopFlyoutPopupDirection.RightToLeft => Math.Ceiling(_layoutPanel.ActualWidth - _layoutPanel.ContentBounds.Left),
			_ => 0,
		};
	}

	private double GetClosedYOffset(DesktopFlyoutPopupDirection popupDirection)
	{
		return popupDirection switch
		{
			DesktopFlyoutPopupDirection.TopToBottom => -Math.Ceiling(_layoutPanel.ContentBounds.Bottom),
			DesktopFlyoutPopupDirection.BottomToTop => Math.Ceiling(_layoutPanel.ActualHeight - _layoutPanel.ContentBounds.Top),
			_ => 0,
		};
	}
}

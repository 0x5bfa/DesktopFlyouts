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
	private bool IsVerticalSlide
	{
		get
		{
			return _activePopupDirection is DesktopFlyoutPopupDirection.BottomToTop or DesktopFlyoutPopupDirection.TopToBottom;
		}
	}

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

	private IFlyoutAnimation CreateFlyoutTranslationAnimation(bool opening)
	{
		var closedOffset = IsVerticalSlide ? GetClosedYOffset(_activePopupDirection) : GetClosedXOffset(_activePopupDirection);
		var duration = GetFlyoutSlideTiming(opening, IsVerticalSlide, out var controlPoint1, out var controlPoint2);
		return CreateTranslationAnimation(opening ? closedOffset : 0, opening ? 0 : closedOffset,
			duration, controlPoint1, controlPoint2);
	}

	private IFlyoutAnimation CreateTranslationAnimation(double from, double to, TimeSpan duration,
		Vector2 controlPoint1, Vector2 controlPoint2, bool? fadeIn = null)
	{
		var isVertical = IsVerticalSlide;
#if UWP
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
			rootGrid, targetProperty, (float)from, (float)to, duration, controlPoint1, controlPoint2, fadeIn);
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
		ResetSwipeDismissTransform();
		if (_presenterRootGrid is not null)
		{
			_presenterRootGrid.Opacity = 1;
		}
		SetRootTranslation(0, 0);
	}

	private void SetClosedTransform(DesktopFlyoutPopupDirection popupDirection)
	{
		ResetSwipeDismissTransform();
#if UWP
		if (UsesCoreWindow)
		{
			return;
		}
#endif
		var x = GetClosedXOffset(popupDirection);
		var y = GetClosedYOffset(popupDirection);
		if (_presenterRootGrid is not null)
		{
			_presenterRootGrid.Opacity = 1;
		}
		SetRootTranslation(x, y);
	}

	private void SetRootTranslation(double x, double y)
	{
#if UWP
		if (UsesCoreWindow)
		{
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

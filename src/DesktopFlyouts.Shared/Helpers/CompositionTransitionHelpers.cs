// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Numerics;

#if UWP
using Windows.UI.Composition;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Hosting;
#elif WASDK
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
#endif

namespace DesktopFlyouts;

internal static class CompositionTransitionHelpers
{
	internal static TimeSpan GetFlyoutSlideTiming(bool opening, bool isVertical, out Vector2 controlPoint1, out Vector2 controlPoint2)
	{
		controlPoint1 = opening ? new Vector2(0.1F, 0.9F) : new Vector2(0.2F, 0.0F);
		controlPoint2 = opening ? new Vector2(0.4F, 1.0F) : new Vector2(0.9F, 0.0F);
		return opening
			? isVertical ? TimeSpan.FromMilliseconds(267) : TimeSpan.FromMilliseconds(167)
			: isVertical ? TimeSpan.FromMilliseconds(200) : TimeSpan.FromMilliseconds(167);
	}

	internal static CompositionAnimationOperation CreateTranslationAnimation(
		UIElement target, string targetProperty, float from, float to, TimeSpan duration, Vector2 controlPoint1, Vector2 controlPoint2)
	{
		var compositor = ElementCompositionPreview.GetElementVisual(target).Compositor;
		var animation = compositor.CreateScalarKeyFrameAnimation();
		var easing = compositor.CreateCubicBezierEasingFunction(controlPoint1, controlPoint2);

		animation.InsertKeyFrame(0.0F, from);
		animation.InsertKeyFrame(1.0F, to, easing);
		animation.Duration = duration;
		return new(target, targetProperty, animation, duration);
	}
}

internal interface IFlyoutAnimation : IDisposable
{
	event EventHandler? Completed;
	void Start();
}

internal sealed class CompositionAnimationOperation : IFlyoutAnimation
{
#if UWP_CORE_WINDOW
	private readonly Visual _target;
	private readonly string _targetProperty;
#else
	private readonly UIElement _target;
#endif
	private readonly CompositionAnimation _animation;
#if HAS_UNO
	// Uno's Skia compositor does not implement CompositionScopedBatch completion.
	private readonly DispatcherTimer _completionTimer;
#else
	private readonly CompositionScopedBatch _batch;
#endif
	private bool _isStarted;
	private bool _isDisposed;

	internal CompositionAnimationOperation(UIElement target, string targetProperty, CompositionAnimation animation, TimeSpan duration)
	{
#if UWP_CORE_WINDOW
		_target = ElementCompositionPreview.GetElementVisual(target);
		_targetProperty = targetProperty;
#else
		_target = target;
		animation.Target = targetProperty;
#endif
		_animation = animation;
#if HAS_UNO
		_completionTimer = new DispatcherTimer { Interval = duration };
		_completionTimer.Tick += CompletionTimer_Tick;
#else
		var compositor = ElementCompositionPreview.GetElementVisual(target).Compositor;
		_batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
		_batch.Completed += Batch_Completed;
#endif
	}

	public event EventHandler? Completed;

	public void Start()
	{
		if (_isDisposed || _isStarted)
		{
			return;
		}

		_isStarted = true;
#if UWP_CORE_WINDOW
		_target.StartAnimation(_targetProperty, _animation);
#else
		_target.StartAnimation(_animation);
#endif
#if HAS_UNO
		_completionTimer.Start();
#else
		_batch.End();
#endif
	}

#if HAS_UNO
	private void CompletionTimer_Tick(object? sender, object e)
	{
		_completionTimer.Stop();
		if (!_isDisposed)
		{
			Completed?.Invoke(this, EventArgs.Empty);
		}
	}
#else
	private void Batch_Completed(object? sender, CompositionBatchCompletedEventArgs e)
	{
		if (!_isDisposed)
		{
			Completed?.Invoke(this, EventArgs.Empty);
		}
	}
#endif

	public void Dispose()
	{
		if (_isDisposed)
		{
			return;
		}

		_isDisposed = true;
#if HAS_UNO
		_completionTimer.Tick -= CompletionTimer_Tick;
		_completionTimer.Stop();
#else
		_batch.Completed -= Batch_Completed;
#endif
#if UWP_CORE_WINDOW
		_target.StopAnimation(_targetProperty);
#else
		_target.StopAnimation(_animation);
#endif
#if !HAS_UNO
		_batch.Dispose();
#endif
		_animation.Dispose();
	}
}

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
		UIElement target, string targetProperty, float from, float to, TimeSpan duration, Vector2 controlPoint1, Vector2 controlPoint2,
		bool? fadeIn = null, Compositor? compositor = null)
	{
		compositor ??= ElementCompositionPreview.GetElementVisual(target).Compositor;
		var animation = compositor.CreateScalarKeyFrameAnimation();
		var easing = compositor.CreateCubicBezierEasingFunction(controlPoint1, controlPoint2);

		animation.InsertKeyFrame(0.0F, from);
		animation.InsertKeyFrame(1.0F, to, easing);
		animation.Duration = duration;
		CompositionAnimation? fade = null;
		if (fadeIn is bool opening)
		{
			var opacity = compositor.CreateScalarKeyFrameAnimation();
			opacity.Target = "Opacity";
			opacity.Duration = TimeSpan.FromMilliseconds(opening ? 110 : 83);
			opacity.InsertKeyFrame(0, opening ? 0 : 1);
			opacity.InsertKeyFrame(1, opening ? 1 : 0, compositor.CreateCubicBezierEasingFunction(Vector2.Zero, new Vector2(0.58F, 1)));
			fade = opacity;
		}
		return new(target, targetProperty, animation, duration, fade);
	}
}

internal interface IFlyoutAnimation : IDisposable
{
	event EventHandler? Completed;
	void Start();
}

internal sealed class CompositionAnimationOperation : IFlyoutAnimation
{
	private readonly UIElement _target;
	private readonly CompositionAnimation _animation;
	private readonly CompositionAnimation? _fade;
#if HAS_UNO
	// Uno's Skia compositor does not implement CompositionScopedBatch completion.
	private readonly DispatcherTimer _completionTimer;
#else
	private readonly CompositionScopedBatch _batch;
#endif
	private bool _isStarted;
	private bool _isDisposed;

	internal CompositionAnimationOperation(UIElement target, string targetProperty, CompositionAnimation animation, TimeSpan duration,
		CompositionAnimation? fade)
	{
		_target = target;
		animation.Target = targetProperty;
		_animation = animation;
		_fade = fade;
#if HAS_UNO
		_completionTimer = new DispatcherTimer { Interval = duration };
		_completionTimer.Tick += CompletionTimer_Tick;
#else
		_batch = animation.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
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
		_target.StartAnimation(_animation);
		if (_fade is not null) _target.StartAnimation(_fade);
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
		_target.StopAnimation(_animation);
		if (_fade is not null)
		{
			_target.StopAnimation(_fade);
			_fade.Dispose();
		}
#if !HAS_UNO
		_batch.Dispose();
#endif
		_animation.Dispose();
	}
}

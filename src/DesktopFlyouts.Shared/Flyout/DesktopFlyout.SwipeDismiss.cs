// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;

#if UWP
using Windows.Devices.Input;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Animation;
#elif WASDK
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
#endif

namespace DesktopFlyouts;

public partial class DesktopFlyout
{
	private static readonly SwipeDismissProfile s_swipeDismissProfile =
#if HAS_UNO
		SwipeDismissProfile.Default;
#else
		OperatingSystem.IsWindowsVersionAtLeast(10, 0)
			? SwipeDismissProfile.ForWindowsBuild(Environment.OSVersion.Version.Build)
			: SwipeDismissProfile.Default;
#endif

	private IFlyoutAnimation? _swipeDismissRestoreAnimation;
	private TranslateTransform? _swipeDismissTransform;
	private Transform? _swipeDismissOriginalTransform;
#if !HAS_UNO
	private SwipeDismissPointerCapture? _swipeDismissPointerCapture;
#endif
	private uint? _pressPointerId;
#if UWP
	private Windows.Foundation.Point _coreWindowSwipeStartPoint;
#endif
	private int _swipeDismissGesture;
	private bool _isSwipeDismissDragging;
	private double _swipeDismissOffset;
	private bool IsSwipeDismissInProgress
	{
		get
		{
			return _isSwipeDismissDragging || _swipeDismissRestoreAnimation is not null;
		}
	}

#if !HAS_UNO
	private readonly struct SwipeDismissPointerCapture(UIElement element, Pointer pointer)
	{
		internal UIElement Element { get; } = element;
		internal Pointer Pointer { get; } = pointer;
	}
#endif

	private void AttachSwipeDismissHandlers()
	{
#if UWP
		if (UsesCoreWindow)
		{
			_layoutPanel.PointerMoved += HostContainer_PointerMoved;
		}
		else
#endif
		{
			_layoutPanel.ManipulationStarting += HostContainer_ManipulationStarting;
			_layoutPanel.ManipulationStarted += HostContainer_ManipulationStarted;
			_layoutPanel.ManipulationDelta += HostContainer_ManipulationDelta;
			_layoutPanel.ManipulationCompleted += HostContainer_ManipulationCompleted;
		}
		_layoutPanel.PointerPressed += HostContainer_PointerPressed;
		_layoutPanel.AddHandler(UIElement.PointerReleasedEvent, (PointerEventHandler)HostContainer_PointerReleased, true);
		_layoutPanel.PointerCaptureLost += HostContainer_PointerCaptureLost;
		_layoutPanel.PointerCanceled += HostContainer_PointerCanceled;
	}

	private void DetachSwipeDismissHandlers()
	{
#if UWP
		if (UsesCoreWindow)
		{
			_layoutPanel.PointerMoved -= HostContainer_PointerMoved;
		}
		else
#endif
		{
			_layoutPanel.ManipulationStarting -= HostContainer_ManipulationStarting;
			_layoutPanel.ManipulationStarted -= HostContainer_ManipulationStarted;
			_layoutPanel.ManipulationDelta -= HostContainer_ManipulationDelta;
			_layoutPanel.ManipulationCompleted -= HostContainer_ManipulationCompleted;
		}
		_layoutPanel.PointerPressed -= HostContainer_PointerPressed;
		_layoutPanel.RemoveHandler(UIElement.PointerReleasedEvent, (PointerEventHandler)HostContainer_PointerReleased);
		_layoutPanel.PointerCaptureLost -= HostContainer_PointerCaptureLost;
		_layoutPanel.PointerCanceled -= HostContainer_PointerCanceled;
	}

	private void HostContainer_PointerPressed(object sender, PointerRoutedEventArgs e)
	{
		if (e.Handled || _pressPointerId.HasValue || !CanStartSwipeDismiss() ||
			e.OriginalSource is not UIElement element || !IsSwipeDismissSource(element))
		{
			return;
		}

		var isMouse = e.Pointer.PointerDeviceType == PointerDeviceType.Mouse;
		var isPrimaryPress = isMouse
			? e.GetCurrentPoint(_layoutPanel).Properties.IsLeftButtonPressed
			: e.Pointer.IsInContact;
		if (!isPrimaryPress)
		{
			return;
		}

		_pressPointerId = e.Pointer.PointerId;
		StopAutoCloseTimer();
#if !HAS_UNO
		// Keep receiving mouse input across the native window region while preserving its source.
#if UWP
		if (UsesCoreWindow)
		{
			_coreWindowSwipeStartPoint = GetCoreWindowSwipePoint(e);
		}
#endif
		if ((UsesCoreWindow || isMouse) && element.CapturePointer(e.Pointer))
		{
			_swipeDismissPointerCapture = new(element, e.Pointer);
		}
#endif
	}

#if UWP
	private void HostContainer_PointerMoved(object sender, PointerRoutedEventArgs e)
	{
		if (_pressPointerId != e.Pointer.PointerId)
		{
			return;
		}

		var point = GetCoreWindowSwipePoint(e);
		var dx = point.X - _coreWindowSwipeStartPoint.X;
		var dy = point.Y - _coreWindowSwipeStartPoint.Y;
		var translation = IsVerticalSlide ? dy : dx;
		var crossAxis = IsVerticalSlide ? dx : dy;
		if (!_isSwipeDismissDragging)
		{
			if (Math.Abs(translation) < 4 || Math.Abs(translation) < Math.Abs(crossAxis) * 1.2)
			{
				return;
			}

			BeginSwipeDismiss();
		}

		UpdateSwipeDismiss(translation);
		e.Handled = true;
	}

	private Windows.Foundation.Point GetCoreWindowSwipePoint(PointerRoutedEventArgs e)
	{
		// The child HWND moves during a swipe. Measure pointer movement in screen space.
		var point = e.GetCurrentPoint(_layoutPanel).Position;
		var origin = ((CoreWindowHostWindow)_host!).ContentOrigin;
		var scale = GetLayoutScale();
		return new(point.X + origin.X / scale, point.Y + origin.Y / scale);
	}
#endif

	private void HostContainer_PointerReleased(object sender, PointerRoutedEventArgs e)
	{
		if (UsesCoreWindow && _pressPointerId == e.Pointer.PointerId && _isSwipeDismissDragging)
		{
			FinishSwipeDismiss();
			e.Handled = true;
		}
		EndFlyoutPress(e.Pointer.PointerId);
		if (UsesCoreWindow)
		{
			ReleaseSwipeDismissPointerCapture();
		}
	}

	private void HostContainer_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
	{
#if !HAS_UNO
		if (_swipeDismissPointerCapture is { } capture && e.Pointer.PointerId == capture.Pointer.PointerId &&
			ReferenceEquals(e.OriginalSource, capture.Element))
		{
			_swipeDismissPointerCapture = null;
			if (UsesCoreWindow || e.GetCurrentPoint(_layoutPanel).Properties.IsLeftButtonPressed)
			{
				CancelSwipeDismiss();
			}
		}
#endif
		EndFlyoutPress(e.Pointer.PointerId);
	}

	private void HostContainer_PointerCanceled(object sender, PointerRoutedEventArgs e)
	{
		if (e.Pointer.PointerDeviceType == PointerDeviceType.Mouse)
		{
			ReleaseSwipeDismissPointerCapture();
			_isPointerOverFlyout = false;
			if (IsSwipeToDismissEnabled)
			{
				RestartAutoCloseTimer();
			}
		}
		CancelSwipeDismiss();
		EndFlyoutPress(e.Pointer.PointerId);
	}

	private void HostContainer_ManipulationStarting(object sender, ManipulationStartingRoutedEventArgs e)
	{
		if (ReferenceEquals(e.Container, _layoutPanel) &&
			(!CanStartSwipeDismiss() || (!ReferenceEquals(e.OriginalSource, _layoutPanel) && !IsSwipeDismissSource(e.OriginalSource))))
		{
			e.Mode = ManipulationModes.None;
		}
	}

	private void HostContainer_ManipulationStarted(object sender, ManipulationStartedRoutedEventArgs e)
	{
		// The container can get a manipulation even when a child handled the original press.
		if (!_pressPointerId.HasValue || !ReferenceEquals(e.Container, _layoutPanel) ||
			!CanStartSwipeDismiss() || _presenterRootGrid is not { } rootGrid)
		{
			return;
		}

		var source = e.OriginalSource;
		if (ReferenceEquals(source, _layoutPanel))
		{
			// WinUI reports the manipulation container. Find the element under the original press.
			var position = _layoutPanel.TransformToVisual(null).TransformPoint(e.Position);
			// The UWP WinRT projection supports enumeration without a collection Count getter.
			using var hits = VisualTreeHelper.FindElementsInHostCoordinates(position, rootGrid).GetEnumerator();
			source = hits.MoveNext() ? hits.Current : null;
		}
		if (!IsSwipeDismissSource(source))
		{
			return;
		}

		BeginSwipeDismiss();
		e.Handled = true;
	}

	private void BeginSwipeDismiss()
	{
		_swipeDismissGesture++;
		_swipeDismissOffset = 0;
		_isSwipeDismissDragging = true;
		StopAutoCloseTimer();
		EnsureSwipeDismissTransform();
	}

	private void HostContainer_ManipulationDelta(object sender, ManipulationDeltaRoutedEventArgs e)
	{
		if (_isSwipeDismissDragging && ReferenceEquals(e.Container, _layoutPanel))
		{
			var translation = e.Cumulative.Translation;
			UpdateSwipeDismiss(IsVerticalSlide ? translation.Y : translation.X);
			e.Handled = true;
		}
	}

	private void HostContainer_ManipulationCompleted(object sender, ManipulationCompletedRoutedEventArgs e)
	{
		if (!_isSwipeDismissDragging || !ReferenceEquals(e.Container, _layoutPanel))
		{
			return;
		}

		var translation = e.Cumulative.Translation;
		UpdateSwipeDismiss(IsVerticalSlide ? translation.Y : translation.X);
		e.Handled = true;

		// Some hosts end the manipulation before delivering PointerCanceled.
		var gesture = _swipeDismissGesture;
		void FinishGesture()
		{
			if (_isSwipeDismissDragging && _swipeDismissGesture == gesture)
			{
				FinishSwipeDismiss();
			}
		}
#if UWP
		_ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, FinishGesture);
#elif WASDK
		DispatcherQueue.TryEnqueue(FinishGesture);
#endif
	}

	private void UpdateSwipeDismissManipulationMode()
	{
#if UWP
		if (UsesCoreWindow)
		{
			if (_disposed || !IsSwipeToDismissEnabled || !IsOpen || _isTransitionInProgress)
			{
				ReleaseSwipeDismissPointerCapture();
			}
			return;
		}
#endif
		var mode = !_disposed && IsSwipeToDismissEnabled && IsOpen && !_isTransitionInProgress
			? IsVerticalSlide ? ManipulationModes.TranslateY : ManipulationModes.TranslateX
			: ManipulationModes.System;
		_layoutPanel.ManipulationMode = mode;
		if (mode == ManipulationModes.System)
		{
			ReleaseSwipeDismissPointerCapture();
		}
	}

	private void ReleaseSwipeDismissPointerCapture()
	{
#if !HAS_UNO
		if (_swipeDismissPointerCapture is { } capture)
		{
			_swipeDismissPointerCapture = null;
			capture.Element.ReleasePointerCapture(capture.Pointer);
		}
#endif
	}

	private bool CanStartSwipeDismiss()
	{
		return IsSwipeToDismissEnabled && IsOpen && !_isTransitionInProgress &&
			!IsSwipeDismissInProgress && GetSwipeDismissEndOffset() != 0;
	}

	private bool IsSwipeDismissSource(object? source)
	{
		for (var element = source as DependencyObject; element is not null && element != _layoutPanel;
			element = VisualTreeHelper.GetParent(element))
		{
			if (GetIsSwipeDismissExcluded(element) ||
				element is ButtonBase or TextBox or RichEditBox or PasswordBox or Selector or Slider or ScrollBar or Thumb or ToggleSwitch)
			{
				return false;
			}

			if (element is ScrollViewer scrollViewer && (IsVerticalSlide
				? scrollViewer.VerticalScrollMode != ScrollMode.Disabled && scrollViewer.ScrollableHeight > 0
				: scrollViewer.HorizontalScrollMode != ScrollMode.Disabled && scrollViewer.ScrollableWidth > 0))
			{
				return false;
			}

			if (element == _presenterRootGrid)
			{
				return true;
			}
		}

		return false;
	}

	private double GetSwipeDismissEndOffset()
	{
		var offset = IsVerticalSlide ? GetClosedYOffset(_activePopupDirection) : GetClosedXOffset(_activePopupDirection);
		return s_swipeDismissProfile.GetEndOffset(offset, GetSwipeDismissSize());
	}

	private void UpdateSwipeDismiss(double cumulativeTranslation)
	{
		var endOffset = GetSwipeDismissEndOffset();
		_swipeDismissOffset = SwipeDismissProfile.ClampOffset(cumulativeTranslation, endOffset);
		var threshold = s_swipeDismissProfile.GetThreshold(SwipeDismissThreshold, GetSwipeDismissSize(), endOffset);
		EnsureSwipeDismissTransform();
		SetSwipeDismissOffset(_swipeDismissOffset);
		_presenterRootGrid!.Opacity = Math.Abs(_swipeDismissOffset) >= threshold
			? s_swipeDismissProfile.ThresholdOpacity : 1;
	}

	private void SetSwipeDismissOffset(double offset)
	{
		if (_swipeDismissTransform is { } transform)
		{
			if (IsVerticalSlide)
			{
				transform.Y = offset;
			}
			else
			{
				transform.X = offset;
			}
		}
	}

	private void EnsureSwipeDismissTransform()
	{
		if (_swipeDismissTransform is not null || _presenterRootGrid is not { } root)
		{
			return;
		}

		_swipeDismissOriginalTransform = root.RenderTransform;
		_swipeDismissTransform = new TranslateTransform();
		root.RenderTransform = _swipeDismissTransform;
	}

	private void ResetSwipeDismissTransform()
	{
		if (_presenterRootGrid is { } root && _swipeDismissTransform is not null)
		{
			root.RenderTransform = _swipeDismissOriginalTransform;
		}
		_swipeDismissTransform = null;
		_swipeDismissOriginalTransform = null;
		if (_presenterRootGrid is not null)
		{
			_presenterRootGrid.Opacity = 1;
		}
	}

	private void CancelSwipeDismiss()
	{
		if (_isSwipeDismissDragging)
		{
			_isSwipeDismissDragging = false;
			AnimateSwipeDismissRestore();
		}
	}

	private void EndFlyoutPress(uint pointerId)
	{
		if (_pressPointerId == pointerId)
		{
			_pressPointerId = null;
			RestartAutoCloseTimer();
		}
	}

	private double GetSwipeDismissSize()
	{
		return IsVerticalSlide ? _layoutPanel.ContentBounds.Height : _layoutPanel.ContentBounds.Width;
	}

	private bool HasReachedSwipeDismissThreshold(double endOffset)
	{
		var threshold = s_swipeDismissProfile.GetThreshold(SwipeDismissThreshold, GetSwipeDismissSize(), endOffset);
		return Math.Abs(_swipeDismissOffset) >= threshold;
	}

	private void AnimateSwipeDismissRestore()
	{
		var offset = _swipeDismissOffset;

		if (!AreTransitionAnimationsEnabled || offset == 0)
		{
			ResetSwipeDismissTransform();
			CompleteSwipeDismissRestore();
			return;
		}

		_swipeDismissRestoreAnimation = CreateSwipeRestoreAnimation(offset);
		_swipeDismissRestoreAnimation.Completed += SwipeDismissRestoreAnimation_Completed;
		_swipeDismissRestoreAnimation.Start();
	}

	private IFlyoutAnimation CreateSwipeRestoreAnimation(double offset)
	{
		EnsureSwipeDismissTransform();
		var storyboard = new Storyboard();
		var duration = s_swipeDismissProfile.GetRestoreDuration(offset, IsVerticalSlide);
		var track = new DoubleAnimationUsingKeyFrames { EnableDependentAnimation = true };
		track.KeyFrames.Add(new LinearDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(TimeSpan.Zero), Value = offset });
		switch (s_swipeDismissProfile.Restore)
		{
			case SwipeDismissRestore.Rebound:
				AddEasingKeyFrame(150, 0, new CubicEase { EasingMode = EasingMode.EaseOut });
				AddEasingKeyFrame(180, Math.CopySign(4, offset), new SineEase { EasingMode = EasingMode.EaseOut });
				AddEasingKeyFrame(210, 0, new CubicEase { EasingMode = EasingMode.EaseOut });
				break;
			case SwipeDismissRestore.Slide:
				GetFlyoutSlideTiming(opening: true, IsVerticalSlide, out var controlPoint1, out var controlPoint2);
				track.KeyFrames.Add(new SplineDoubleKeyFrame
				{
					KeyTime = KeyTime.FromTimeSpan(duration),
					Value = 0,
					KeySpline = new KeySpline
					{
						ControlPoint1 = new(controlPoint1.X, controlPoint1.Y),
						ControlPoint2 = new(controlPoint2.X, controlPoint2.Y),
					},
				});
				break;
			default:
				track.KeyFrames.Add(new LinearDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(duration), Value = 0 });
				break;
		}
		track.Duration = new Duration(duration);
		Storyboard.SetTarget(track, _swipeDismissTransform);
		Storyboard.SetTargetProperty(track, IsVerticalSlide ? nameof(TranslateTransform.Y) : nameof(TranslateTransform.X));
		storyboard.Duration = new Duration(duration);
		storyboard.Children.Add(track);
		return new SwipeDismissStoryboardAnimation(storyboard);

		void AddEasingKeyFrame(int milliseconds, double value, EasingFunctionBase easing)
		{
			track.KeyFrames.Add(new EasingDoubleKeyFrame
			{
				KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(milliseconds)),
				Value = value,
				EasingFunction = easing,
			});
		}
	}

	private IFlyoutAnimation CreateSwipeExitAnimation()
	{
		var offset = _swipeDismissOffset;
		var distance = GetSwipeDismissEndOffset();
		var duration = SwipeDismissProfile.GetLinearDuration(offset, distance);
		EnsureSwipeDismissTransform();
		var storyboard = new Storyboard();
		var track = new DoubleAnimation
		{
			From = offset,
			To = distance,
			Duration = new Duration(duration),
			EnableDependentAnimation = true,
		};
		Storyboard.SetTarget(track, _swipeDismissTransform);
		Storyboard.SetTargetProperty(track, IsVerticalSlide ? nameof(TranslateTransform.Y) : nameof(TranslateTransform.X));
		storyboard.Duration = new Duration(duration);
		storyboard.Children.Add(track);
		return new SwipeDismissStoryboardAnimation(storyboard);
	}

	private void CompleteSwipeDismissRestore()
	{
		ResetSwipeDismissTransform();
		SetOpenTransform();
		RestartAutoCloseTimer();
		if (_layoutUpdatePending || _placementUpdatePending)
		{
			QueueOpenLayoutUpdate();
		}
	}

	private void StopSwipeDismissRestoreAnimation()
	{
		if (_swipeDismissRestoreAnimation is null)
		{
			return;
		}

		var animation = _swipeDismissRestoreAnimation;
		_swipeDismissRestoreAnimation = null;
		animation.Completed -= SwipeDismissRestoreAnimation_Completed;
		animation.Dispose();
	}

	private void FinishSwipeDismiss()
	{
		_isSwipeDismissDragging = false;
		if (HasReachedSwipeDismissThreshold(GetSwipeDismissEndOffset()))
		{
			Hide(CloseTransition.Swipe);
		}
		else
		{
			AnimateSwipeDismissRestore();
		}
	}

	private void SwipeDismissRestoreAnimation_Completed(object? sender, EventArgs e)
	{
		if (sender is not IFlyoutAnimation animation || !ReferenceEquals(_swipeDismissRestoreAnimation, animation))
		{
			return;
		}

		animation.Completed -= SwipeDismissRestoreAnimation_Completed;
		_swipeDismissRestoreAnimation = null;
		animation.Dispose();
		if (!_disposed)
		{
			CompleteSwipeDismissRestore();
		}
	}

	private sealed class SwipeDismissStoryboardAnimation(Storyboard storyboard) : IFlyoutAnimation
	{
		private bool _started;
		private bool _disposed;

		public event EventHandler? Completed;

		public void Start()
		{
			if (_disposed)
			{
				return;
			}

			if (_started)
			{
				storyboard.Resume();
				return;
			}

			_started = true;
			storyboard.Completed += OnCompleted;
			storyboard.Begin();
		}

		private void OnCompleted(object? sender, object e) => Completed?.Invoke(this, EventArgs.Empty);

		public void Dispose()
		{
			if (_disposed)
			{
				return;
			}

			_disposed = true;
			storyboard.Completed -= OnCompleted;
			storyboard.Stop();
		}
	}
}

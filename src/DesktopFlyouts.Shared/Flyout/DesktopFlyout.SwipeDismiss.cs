// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
#if !HAS_UNO
using System.Diagnostics;
#endif

#if UWP
using Windows.Devices.Input;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
#elif WASDK
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
#endif

namespace DesktopFlyouts;

public partial class DesktopFlyout
{
	private enum SwipeDismissStyle
	{
		Default,
		Windows10Early,
		Windows10Late,
	}

	private static readonly SwipeDismissStyle s_swipeDismissStyle = GetSwipeDismissStyle();

	private static SwipeDismissStyle GetSwipeDismissStyle()
	{
#if !HAS_UNO
		if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 10240) &&
			!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
		{
			return OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763)
				? SwipeDismissStyle.Windows10Late : SwipeDismissStyle.Windows10Early;
		}
#endif
		return SwipeDismissStyle.Default;
	}

	private IFlyoutAnimation? _swipeDismissRestoreAnimation;
#if !HAS_UNO
	private SwipeDismissPointerCapture? _swipeDismissPointerCapture;
#endif
	private uint? _pressPointerId;
#if UWP
	private Windows.Foundation.Point _coreWindowSwipeStartPoint;
#endif
	private int _swipeDismissGesture;
	private bool _isSwipeDismissDragging;
	private bool IsSwipeDismissInProgress => _isSwipeDismissDragging || _swipeDismissRestoreAnimation is not null;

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
		_layoutPanel.PointerReleased += HostContainer_PointerReleased;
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
		_layoutPanel.PointerReleased -= HostContainer_PointerReleased;
		_layoutPanel.PointerCaptureLost -= HostContainer_PointerCaptureLost;
		_layoutPanel.PointerCanceled -= HostContainer_PointerCanceled;
	}

	private void HostContainer_PointerPressed(object sender, PointerRoutedEventArgs e)
	{
		if (_pressPointerId.HasValue || !CanStartSwipeDismiss() ||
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

			_isSwipeDismissDragging = true;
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
		if (!ReferenceEquals(e.Container, _layoutPanel) || !CanStartSwipeDismiss() || _presenterRootGrid is not { } rootGrid)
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

		_swipeDismissGesture++;
		_isSwipeDismissDragging = true;
		StopAutoCloseTimer();
		e.Handled = true;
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
			if (element is ButtonBase or TextBox or RichEditBox or PasswordBox or ComboBox or Slider or ScrollBar or ToggleSwitch)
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
		if (offset != 0 && s_swipeDismissStyle != SwipeDismissStyle.Default)
		{
			return Math.CopySign(Math.Max(Math.Abs(offset), GetSwipeDismissSize() + 35), offset);
		}
		return offset;
	}

	private void UpdateSwipeDismiss(double cumulativeTranslation)
	{
		var endOffset = GetSwipeDismissEndOffset();
		var direction = Math.Sign(endOffset);
		var distance = Math.Max(0, Math.Min(direction * cumulativeTranslation, Math.Abs(endOffset)));
		var offset = direction * distance;
		SetSwipeDismissOffset(offset);
		// Windows marks the commit point with a discrete opacity change.
		var dismissedOpacity = s_swipeDismissStyle == SwipeDismissStyle.Default ? 0.99 : 0.5;
		_presenterRootGrid!.Opacity = distance >= GetResolvedSwipeDismissThreshold() ? dismissedOpacity : 1;
	}

	private void SetSwipeDismissOffset(double offset)
	{
		SetRootTranslation(IsVerticalSlide ? 0 : offset, IsVerticalSlide ? offset : 0);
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

	private double GetSwipeDismissOffset() => IsVerticalSlide ? GetRootTranslationY() : GetRootTranslationX();

	private double GetSwipeDismissSize() => IsVerticalSlide ? _layoutPanel.ContentBounds.Height : _layoutPanel.ContentBounds.Width;

	private double GetResolvedSwipeDismissThreshold()
	{
		var threshold = double.IsFinite(SwipeDismissThreshold)
			? SwipeDismissThreshold
			: GetSwipeDismissSize() * (s_swipeDismissStyle == SwipeDismissStyle.Default ? 0.5 : 0.2);
		return Math.Max(1.0D, Math.Min(threshold, Math.Abs(GetSwipeDismissEndOffset())));
	}

	private void AnimateSwipeDismissRestore()
	{
		_presenterRootGrid!.Opacity = 1;
		var offset = GetSwipeDismissOffset();

		if (!AreTransitionAnimationsEnabled || offset == 0)
		{
			CompleteSwipeDismissRestore();
			return;
		}

#if !HAS_UNO
		_swipeDismissRestoreAnimation = s_swipeDismissStyle == SwipeDismissStyle.Windows10Late
			? new SwipeDismissRestoreAnimation(offset, SetSwipeDismissOffset)
			: CreateFlyoutTranslationAnimation(opening: true, fromCurrentTransform: true);
#else
		_swipeDismissRestoreAnimation = CreateFlyoutTranslationAnimation(opening: true, fromCurrentTransform: true);
#endif
		_swipeDismissRestoreAnimation.Completed += SwipeDismissRestoreAnimation_Completed;
		_swipeDismissRestoreAnimation.Start();
	}

	private void CompleteSwipeDismissRestore()
	{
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
		if (Math.Abs(GetSwipeDismissOffset()) >= GetResolvedSwipeDismissThreshold())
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

#if !HAS_UNO
	private sealed class SwipeDismissRestoreAnimation(double from, Action<double> setOffset) : IFlyoutAnimation
	{
		private readonly Stopwatch _clock = new();
		private bool _running;

		public event EventHandler? Completed;

		public void Start()
		{
			_running = true;
			_clock.Start();
			CompositionTarget.Rendering += OnRendering;
		}

		private void OnRendering(object? sender, object args)
		{
			var milliseconds = _clock.Elapsed.TotalMilliseconds;
			var rebound = Math.CopySign(4, from);
			// CancelingDrag uses CubicEase, SineEase, and CubicEase with their default EaseOut mode.
			if (milliseconds < 150)
			{
				setOffset(from * Cube(1 - milliseconds / 150));
			}
			else if (milliseconds < 180)
			{
				setOffset(rebound * Math.Sin(Math.PI / 2 * ((milliseconds - 150) / 30)));
			}
			else if (milliseconds < 210)
			{
				setOffset(rebound * Cube(1 - (milliseconds - 180) / 30));
			}
			else
			{
				Dispose();
				setOffset(0);
				Completed?.Invoke(this, EventArgs.Empty);
			}
		}

		private static double Cube(double value) => value * value * value;

		public void Dispose()
		{
			if (_running)
			{
				_running = false;
				CompositionTarget.Rendering -= OnRendering;
				_clock.Stop();
			}
		}
	}
#endif
}

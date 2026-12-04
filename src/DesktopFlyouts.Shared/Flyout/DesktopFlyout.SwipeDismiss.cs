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
			_hostContainer.PointerMoved += HostContainer_PointerMoved;
		}
		else
#endif
		{
			_hostContainer.ManipulationStarting += HostContainer_ManipulationStarting;
			_hostContainer.ManipulationStarted += HostContainer_ManipulationStarted;
			_hostContainer.ManipulationDelta += HostContainer_ManipulationDelta;
			_hostContainer.ManipulationCompleted += HostContainer_ManipulationCompleted;
		}
		_hostContainer.PointerPressed += HostContainer_PointerPressed;
		_hostContainer.PointerReleased += HostContainer_PointerReleased;
		_hostContainer.PointerCaptureLost += HostContainer_PointerCaptureLost;
		_hostContainer.PointerCanceled += HostContainer_PointerCanceled;
	}

	private void DetachSwipeDismissHandlers()
	{
#if UWP
		if (UsesCoreWindow)
		{
			_hostContainer.PointerMoved -= HostContainer_PointerMoved;
		}
		else
#endif
		{
			_hostContainer.ManipulationStarting -= HostContainer_ManipulationStarting;
			_hostContainer.ManipulationStarted -= HostContainer_ManipulationStarted;
			_hostContainer.ManipulationDelta -= HostContainer_ManipulationDelta;
			_hostContainer.ManipulationCompleted -= HostContainer_ManipulationCompleted;
		}
		_hostContainer.PointerPressed -= HostContainer_PointerPressed;
		_hostContainer.PointerReleased -= HostContainer_PointerReleased;
		_hostContainer.PointerCaptureLost -= HostContainer_PointerCaptureLost;
		_hostContainer.PointerCanceled -= HostContainer_PointerCanceled;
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
			? e.GetCurrentPoint(_hostContainer).Properties.IsLeftButtonPressed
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
		var translation = IsVerticalDirection ? dy : dx;
		var crossAxis = IsVerticalDirection ? dx : dy;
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
		var point = e.GetCurrentPoint(_hostContainer).Position;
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
			if (UsesCoreWindow || e.GetCurrentPoint(_hostContainer).Properties.IsLeftButtonPressed)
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
		if (ReferenceEquals(e.Container, _hostContainer) &&
			(!CanStartSwipeDismiss() || (!ReferenceEquals(e.OriginalSource, _hostContainer) && !IsSwipeDismissSource(e.OriginalSource))))
		{
			e.Mode = ManipulationModes.None;
		}
	}

	private void HostContainer_ManipulationStarted(object sender, ManipulationStartedRoutedEventArgs e)
	{
		if (!ReferenceEquals(e.Container, _hostContainer) || !CanStartSwipeDismiss() || RootGrid is not { } rootGrid)
		{
			return;
		}

		var source = e.OriginalSource;
		if (ReferenceEquals(source, _hostContainer))
		{
			// WinUI reports the manipulation container. Find the element under the original press.
			var position = _hostContainer.TransformToVisual(null).TransformPoint(e.Position);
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
		if (_isSwipeDismissDragging && ReferenceEquals(e.Container, _hostContainer))
		{
			var translation = e.Cumulative.Translation;
			UpdateSwipeDismiss(IsVerticalDirection ? translation.Y : translation.X);
			e.Handled = true;
		}
	}

	private void HostContainer_ManipulationCompleted(object sender, ManipulationCompletedRoutedEventArgs e)
	{
		if (!_isSwipeDismissDragging || !ReferenceEquals(e.Container, _hostContainer))
		{
			return;
		}

		var translation = e.Cumulative.Translation;
		UpdateSwipeDismiss(IsVerticalDirection ? translation.Y : translation.X);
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
			if (_disposed || !IsSwipeToDismissEnabled || !IsOpen || _isPopupAnimationPlaying)
			{
				ReleaseSwipeDismissPointerCapture();
			}
			return;
		}
#endif
		var mode = !_disposed && IsSwipeToDismissEnabled && IsOpen && !_isPopupAnimationPlaying
			? IsVerticalDirection ? ManipulationModes.TranslateY : ManipulationModes.TranslateX
			: ManipulationModes.System;
		_hostContainer.ManipulationMode = mode;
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
		return IsSwipeToDismissEnabled && IsOpen && !_isPopupAnimationPlaying &&
			!IsSwipeDismissInProgress && GetSwipeDismissEndOffset() != 0;
	}

	private bool IsSwipeDismissSource(object? source)
	{
		for (var element = source as DependencyObject; element is not null && element != _hostContainer;
			element = VisualTreeHelper.GetParent(element))
		{
			if (element is ButtonBase or TextBox or RichEditBox or PasswordBox or ComboBox or Slider or ScrollBar or ToggleSwitch)
			{
				return false;
			}

			if (element == RootGrid)
			{
				return true;
			}
		}

		return false;
	}

	private double GetSwipeDismissEndOffset()
	{
		return IsVerticalDirection ? GetClosedYOffset(_activePopupDirection) : GetClosedXOffset(_activePopupDirection);
	}

	private void UpdateSwipeDismiss(double cumulativeTranslation)
	{
		var endOffset = GetSwipeDismissEndOffset();
		var direction = Math.Sign(endOffset);
		var distance = Math.Max(0, Math.Min(direction * cumulativeTranslation, Math.Abs(endOffset)));
		var offset = direction * distance;
		SetRootTranslation(IsVerticalDirection ? 0 : offset, IsVerticalDirection ? offset : 0);
		// Windows marks the commit point with a discrete opacity change.
		RootGrid!.Opacity = distance >= GetResolvedSwipeDismissThreshold() ? 0.99 : 1;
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


	private double GetSwipeDismissDistance()
	{
		return Math.Abs(IsVerticalDirection ? GetRootTranslationY() : GetRootTranslationX());
	}

	private double GetResolvedSwipeDismissThreshold()
	{
		var bounds = _hostContainer.ContentBounds;
		var size = IsVerticalDirection ? bounds.Height : bounds.Width;
		var threshold = double.IsNaN(SwipeDismissThreshold) || double.IsInfinity(SwipeDismissThreshold) ? size / 2 : SwipeDismissThreshold;
		return Math.Max(1.0D, Math.Min(threshold, Math.Abs(GetSwipeDismissEndOffset())));
	}

	private void AnimateSwipeDismissRestore()
	{
		RootGrid!.Opacity = 1;

		if (!AreTransitionAnimationsEnabled || GetSwipeDismissDistance() == 0)
		{
			CompleteSwipeDismissRestore();
			return;
		}

		_swipeDismissRestoreAnimation = CreateFlyoutTranslationAnimation(opening: true, fromCurrentTransform: true);
		_swipeDismissRestoreAnimation.Completed += SwipeDismissRestoreAnimation_Completed;
		_swipeDismissRestoreAnimation.Start();
	}

	private void CompleteSwipeDismissRestore()
	{
		SetOpenTransform();
		RestartAutoCloseTimer();
		if (_layoutUpdatePending || _placementUpdatePending)
		{
			UpdateOpenFlyoutLayout();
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
		if (GetSwipeDismissDistance() >= GetResolvedSwipeDismissThreshold())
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
}

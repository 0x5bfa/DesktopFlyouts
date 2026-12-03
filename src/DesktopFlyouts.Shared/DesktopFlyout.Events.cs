// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;

#if (UWP || WASDK) && !HAS_UNO
using Windows.UI.ViewManagement;
#endif

#if UWP
using Windows.Devices.Input;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
#elif WASDK
using Microsoft.UI.Input;
#if !HAS_UNO
using Microsoft.UI.Xaml.Media;
#endif
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
#endif

namespace DesktopFlyouts;

public partial class DesktopFlyout
{
	private void Presenter_TemplateChanged(object? sender, EventArgs e)
	{
		if (_disposed || ReferenceEquals(RootGrid, Presenter.RootGrid))
		{
			return;
		}

		var transition = TransitionState;
		var wasAnimating = IsTransitionAnimationRunning;
		StopTransitionAnimation();
		StopSwipeDismissRestoreAnimation();
		RestoreFocusSuppression();
		ResetPressedScale();
		_isSwipeDismissDragging = false;
		ReleaseSwipeDismissMouseCapture();
		_isPointerOverFlyout = false;
		_hasFlyoutKeyboardFocus = false;
		DetachRootHandlers();
		RootGrid = Presenter.RootGrid;
		if (RootGrid is null)
		{
			RestartAutoCloseTimer();
			return;
		}

		RootGrid.SizeChanged += RootGrid_SizeChanged;
		UpdateRootScaleCenterPoint();
		RootGrid.GettingFocus += RootGrid_GettingFocus;
		RootGrid.GotFocus += RootGrid_FocusChanged;
		RootGrid.LostFocus += RootGrid_FocusChanged;
		RootGrid.PointerEntered += RootGrid_PointerEntered;
		RootGrid.PointerPressed += RootGrid_PointerPressed;
		RootGrid.PointerReleased += RootGrid_PointerReleased;
		RootGrid.PointerCaptureLost += RootGrid_PointerCaptureLost;
		RootGrid.PointerExited += RootGrid_PointerExited;
		if (!_isFocusManagerGettingFocusSubscribed)
		{
			FocusManager.GettingFocus += FocusManager_GettingFocus;
			_isFocusManagerGettingFocusSubscribed = true;
		}

		if (transition is DesktopFlyoutTransitionState.Closing)
		{
			CompleteClose();
		}
		else if (transition is DesktopFlyoutTransitionState.Open)
		{
			SetOpenTransform();
			RestartAutoCloseTimer();
		}
		else if (transition is DesktopFlyoutTransitionState.Opening && wasAnimating)
		{
			CompleteOpen();
		}
		UpdateOpenFlyoutLayout();
	}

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
			_host?.DesktopWindowXamlSource is null)
		{
			return;
		}

		_isUpdatingOpenFlyoutLayout = true;

		try
		{
			RefreshPlacement();
#if !HAS_UNO
			UpdateHostBounds(false);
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

	private void OpenCompositionAnimation_Completed(object? sender, EventArgs e)
	{
		if (sender is not CompositionAnimationOperation animation || !ReferenceEquals(_transitionAnimation, animation))
		{
			return;
		}

		animation.Completed -= OpenCompositionAnimation_Completed;
		_transitionAnimation = null;
		animation.Dispose();
		if (!_disposed)
		{
			CompleteOpen();
		}
	}

	private void CloseCompositionAnimation_Completed(object? sender, EventArgs e)
	{
		if (sender is not CompositionAnimationOperation animation || !ReferenceEquals(_transitionAnimation, animation))
		{
			return;
		}

		animation.Completed -= CloseCompositionAnimation_Completed;
		_transitionAnimation = null;
		animation.Dispose();
		if (!_disposed)
		{
			CompleteClose();
		}
	}

	private void AutoCloseTimer_Tick(object? sender, object e)
	{
		StopAutoCloseTimer();

		if (IsOpen && !_isPopupAnimationPlaying)
		{
			Hide();
		}
	}

	private void RestoreActivationTimer_Tick(object? sender, object e)
	{
		_host?.RestoreActivationState();
		_restoreActivationTickCount++;

		if (_restoreActivationTickCount >= 8)
		{
			StopRestoreActivationTimer();
		}
	}

	private void RootGrid_GettingFocus(UIElement sender, GettingFocusEventArgs args)
	{
		if (ActivationMode is not DesktopFlyoutActivationMode.NeverActivate)
		{
			return;
		}

		args.Cancel = true;
		args.Handled = true;
		_host?.RestoreActivationState();
	}

	private void FocusManager_GettingFocus(object? sender, GettingFocusEventArgs args)
	{
		if (ActivationMode is not DesktopFlyoutActivationMode.NeverActivate || args.NewFocusedElement is not DependencyObject newFocusedElement)
		{
			return;
		}

		if (!IsFlyoutElement(newFocusedElement))
		{
			return;
		}

		args.Cancel = true;
		args.Handled = true;
		_host?.RestoreActivationState();
	}

	private void RootGrid_PointerPressed(object sender, PointerRoutedEventArgs e)
	{
		if (RootGrid is not null && !_isPopupAnimationPlaying && IsPressedScaleEnabled() && RootGrid.CapturePointer(e.Pointer))
		{
			_isPressAnimationActive = true;
			AnimatePressedScale(GetResolvedPressedScale(), TimeSpan.FromMilliseconds(110));
		}
	}

	private void RootGrid_PointerReleased(object sender, PointerRoutedEventArgs e)
	{
		RootGrid?.ReleasePointerCapture(e.Pointer);
		RestorePressedScale();
	}

#if !HAS_UNO
	private void HostContainer_PointerPressed(object sender, PointerRoutedEventArgs e)
	{
		// Keep receiving mouse input across the native window region while preserving its source.
		if (e.Pointer.PointerDeviceType == PointerDeviceType.Mouse && CanStartSwipeDismiss() &&
			e.OriginalSource is UIElement element && IsSwipeDismissSource(element) &&
			e.GetCurrentPoint(_hostContainer).Properties.IsLeftButtonPressed && element.CapturePointer(e.Pointer))
		{
			_swipeDismissMouseCapture = (element, e.Pointer);
		}
	}

	private void HostContainer_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
	{
		if (_swipeDismissMouseCapture is { } capture && e.Pointer.PointerId == capture.Pointer.PointerId &&
			ReferenceEquals(e.OriginalSource, capture.Element))
		{
			_swipeDismissMouseCapture = null;
			if (e.GetCurrentPoint(_hostContainer).Properties.IsLeftButtonPressed)
			{
				CancelSwipeDismiss();
			}
		}
	}
#endif

	private void HostContainer_PointerCanceled(object sender, PointerRoutedEventArgs e)
	{
		if (e.Pointer.PointerDeviceType == PointerDeviceType.Mouse)
		{
			ReleaseSwipeDismissMouseCapture();
			_isPointerOverFlyout = false;
			if (IsSwipeToDismissEnabled)
			{
				RestartAutoCloseTimer();
			}
		}
		CancelSwipeDismiss();
		RestorePressedScale();
	}

	private void RootGrid_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
	{
		RestorePressedScale();
	}

	private void RootGrid_PointerEntered(object sender, PointerRoutedEventArgs e)
	{
		if (e.Pointer.PointerDeviceType == PointerDeviceType.Mouse)
		{
			_isPointerOverFlyout = true;
			if (IsSwipeToDismissEnabled)
			{
				StopAutoCloseTimer();
			}
		}
	}

	private void RootGrid_PointerExited(object sender, PointerRoutedEventArgs e)
	{
		if (e.Pointer.PointerDeviceType == PointerDeviceType.Mouse)
		{
			_isPointerOverFlyout = false;
			if (IsSwipeToDismissEnabled)
			{
				RestartAutoCloseTimer();
			}
		}
		RestorePressedScale();
	}

	private void RootGrid_FocusChanged(object sender, RoutedEventArgs e)
	{
		var hasKeyboardFocus = RootGrid?.XamlRoot is { } xamlRoot &&
			FocusManager.GetFocusedElement(xamlRoot) is Control { FocusState: FocusState.Keyboard } focusedControl &&
			IsFlyoutElement(focusedControl);
		if (_hasFlyoutKeyboardFocus == hasKeyboardFocus)
		{
			return;
		}

		_hasFlyoutKeyboardFocus = hasKeyboardFocus;
		if (IsSwipeToDismissEnabled)
		{
			RestartAutoCloseTimer();
		}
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
		RestorePressedScale();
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
		void FinishSwipeDismiss()
		{
			if (!_isSwipeDismissDragging || _swipeDismissGesture != gesture)
			{
				return;
			}

			_isSwipeDismissDragging = false;
			if (GetSwipeDismissDistance() >= GetResolvedSwipeDismissThreshold())
			{
				Hide(closeFromCurrentTransform: true);
			}
			else
			{
				AnimateSwipeDismissRestore();
			}
		}
#if UWP
		_ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, FinishSwipeDismiss);
#elif WASDK
		DispatcherQueue.TryEnqueue(FinishSwipeDismiss);
#endif
	}

	private void SwipeDismissRestoreAnimation_Completed(object? sender, EventArgs e)
	{
		if (sender is not CompositionAnimationOperation animation || !ReferenceEquals(_swipeDismissRestoreAnimation, animation))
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

	private void PressScaleAnimation_Completed(object? sender, EventArgs e)
	{
		if (sender is not CompositionAnimationOperation animation || !ReferenceEquals(_pressScaleAnimation, animation))
		{
			return;
		}

		animation.Completed -= PressScaleAnimation_Completed;
		_pressScaleAnimation = null;
		animation.Dispose();
		if (!_disposed)
		{
			SetRootScale(_pressScaleTargetScale, _pressScaleTargetScale);
		}
	}

	private void RootGrid_SizeChanged(object sender, SizeChangedEventArgs e)
	{
		UpdateRootScaleCenterPoint();
	}

	private void EnvironmentTimer_Tick(object? sender, object e)
	{
		if (!_disposed && RefreshPlacement(apply: false))
		{
			InvalidatePlacement();
		}
	}

	private void HostWindow_Inactivated(object? sender, EventArgs e)
	{
		if (IsLightDismissEnabled)
		{
			Hide();
		}
		else if (_hasFlyoutKeyboardFocus)
		{
			_hasFlyoutKeyboardFocus = false;
			if (IsSwipeToDismissEnabled)
			{
				RestartAutoCloseTimer();
			}
		}
	}

	private void HostWindow_SystemSettingsChanged(object? sender, EventArgs e)
	{
		if (_disposed)
		{
			return;
		}

#if (UWP || WASDK) && !HAS_UNO
		_systemAnimationsEnabled = _uiSettings.AnimationsEnabled;
#endif
		Presenter.UpdateFlyoutTheme(forceBackdropUpdate: true);
	}

#if !HAS_UNO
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

#if (UWP || WASDK) && !HAS_UNO
	private void UISettings_AnimationsEnabledChanged(UISettings sender, UISettingsAnimationsEnabledChangedEventArgs args)
	{
		void UpdateSystemAnimationsEnabled()
		{
			if (!_disposed)
			{
				_systemAnimationsEnabled = sender.AnimationsEnabled;
			}
		}

#if UWP
		_ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, UpdateSystemAnimationsEnabled);
#elif WASDK
		DispatcherQueue.TryEnqueue(UpdateSystemAnimationsEnabled);
#endif
	}
#endif
}

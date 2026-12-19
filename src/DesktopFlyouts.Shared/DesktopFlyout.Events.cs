// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Diagnostics;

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
		_isSwipeDismissDragging = false;
		_pressPointerId = null;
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

		RootGrid.GettingFocus += RootGrid_GettingFocus;
		RootGrid.GotFocus += RootGrid_FocusChanged;
		RootGrid.LostFocus += RootGrid_FocusChanged;
		RootGrid.PointerEntered += RootGrid_PointerEntered;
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

		var version = _transitionVersion;
		animation.Completed -= OpenCompositionAnimation_Completed;
		_transitionAnimation = null;
		try
		{
			animation.Dispose();
			if (!_disposed && version == _transitionVersion)
			{
				CompleteOpen();
			}
		}
		catch (Exception error)
		{
			AbortTransition(version);
			Trace.TraceError(error.ToString());
		}
	}

	private void CloseCompositionAnimation_Completed(object? sender, EventArgs e)
	{
		if (sender is not CompositionAnimationOperation animation || !ReferenceEquals(_transitionAnimation, animation))
		{
			return;
		}

		var version = _transitionVersion;
		animation.Completed -= CloseCompositionAnimation_Completed;
		_transitionAnimation = null;
		try
		{
			animation.Dispose();
			if (!_disposed && version == _transitionVersion)
			{
				CompleteClose();
			}
		}
		catch (Exception error)
		{
			AbortTransition(version);
			Trace.TraceError(error.ToString());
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
		if (isMouse && element.CapturePointer(e.Pointer))
		{
			_swipeDismissMouseCapture = (element, e.Pointer);
		}
#endif
	}

	private void HostContainer_PointerReleased(object sender, PointerRoutedEventArgs e)
	{
		EndFlyoutPress(e.Pointer.PointerId);
	}

	private void HostContainer_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
	{
#if !HAS_UNO
		if (_swipeDismissMouseCapture is { } capture && e.Pointer.PointerId == capture.Pointer.PointerId &&
			ReferenceEquals(e.OriginalSource, capture.Element))
		{
			_swipeDismissMouseCapture = null;
			if (e.GetCurrentPoint(_hostContainer).Properties.IsLeftButtonPressed)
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
			ReleaseSwipeDismissMouseCapture();
			_isPointerOverFlyout = false;
			if (IsSwipeToDismissEnabled)
			{
				RestartAutoCloseTimer();
			}
		}
		CancelSwipeDismiss();
		EndFlyoutPress(e.Pointer.PointerId);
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
		EndFlyoutPress(e.Pointer.PointerId);
		if (e.Pointer.PointerDeviceType == PointerDeviceType.Mouse)
		{
			_isPointerOverFlyout = false;
			if (IsSwipeToDismissEnabled)
			{
				RestartAutoCloseTimer();
			}
		}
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
				Hide(CloseTransition.Swipe);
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

	private void ActivationCloseStoryboard_Completed(object? sender, object e)
	{
		if (!_disposed && _activationCloseStoryboard is not null && ReferenceEquals(sender, _activationCloseStoryboard))
		{
			var version = _transitionVersion;
			try
			{
				CompleteClose();
			}
			catch (Exception error)
			{
				AbortTransition(version);
				Trace.TraceError(error.ToString());
			}
		}
	}

	private void EnvironmentTimer_Tick(object? sender, object e)
	{
#if !HAS_UNO
		// An owned popup can lose activation without another WM_ACTIVATE on the host.
		if (IsLightDismissEnabled && TransitionState is DesktopFlyoutTransitionState.Open &&
			_host is { TrackingOwnedPopup: true, HasForeground: false })
		{
			Hide();
			return;
		}
#endif
		if (!_disposed && RefreshPlacement(apply: false))
		{
			InvalidatePlacement();
		}
	}

	private void Presenter_KeyDown(object sender, KeyRoutedEventArgs e)
	{
		if (ShouldDismissOnKey(e.Key, e.Handled))
		{
			e.Handled = true;
			Hide();
		}
	}

	internal bool ShouldDismissOnKey(Windows.System.VirtualKey key, bool handled)
	{
		if (handled || key != Windows.System.VirtualKey.Escape || !IsLightDismissEnabled ||
			TransitionState is not (DesktopFlyoutTransitionState.Opening or DesktopFlyoutTransitionState.Open))
		{
			return false;
		}

#if !HAS_UNO
		if (Presenter.XamlRoot is { } root)
		{
			foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(root))
			{
				if (popup.IsLightDismissEnabled)
				{
					return false;
				}
			}
		}
#endif
		return true;
	}

	private void HostWindow_Inactivated(object? sender, EventArgs e)
	{
		if (_disposed || TransitionState is not (DesktopFlyoutTransitionState.Opening or DesktopFlyoutTransitionState.Open))
		{
			return;
		}

		if (IsLightDismissEnabled)
		{
#if HAS_UNO
			Hide();
#else
			var version = _transitionVersion;
			QueueTransition(() =>
			{
				if (!_disposed && version == _transitionVersion && IsLightDismissEnabled && _host is { HasForeground: false })
				{
					Hide();
				}
			}, () => Trace.TraceWarning("Could not queue flyout dismissal."));
#endif
		}
		else if (_hasFlyoutKeyboardFocus || _pressPointerId.HasValue)
		{
			_hasFlyoutKeyboardFocus = false;
			_pressPointerId = null;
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

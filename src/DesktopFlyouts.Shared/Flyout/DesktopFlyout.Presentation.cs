// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using Windows.System;

#if UWP
using Windows.UI.Xaml.Input;
#elif WASDK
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
		ReleaseSwipeDismissPointerCapture();
		_isPointerOverFlyout = false;
		_hasFlyoutKeyboardFocus = false;
		DetachRootHandlers();
		RootGrid = Presenter.RootGrid;
		if (RootGrid is null)
		{
			RestartAutoCloseTimer();
			return;
		}

		RootGrid.KeyDown += RootGrid_KeyDown;
#if UWP
		if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 15063))
#endif
		{
			RootGrid.GettingFocus += RootGrid_GettingFocus;
		}
		RootGrid.GotFocus += RootGrid_FocusChanged;
		RootGrid.LostFocus += RootGrid_FocusChanged;
		RootGrid.PointerEntered += RootGrid_PointerEntered;
		RootGrid.PointerExited += RootGrid_PointerExited;
		AttachFocusManagerHandler();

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

	private void RootGrid_KeyDown(object sender, KeyRoutedEventArgs e)
	{
		if (e.Key == VirtualKey.Escape)
		{
			e.Handled = true;
			Hide();
		}
	}

	private void DetachRootHandlers()
	{
#if UWP
		if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 15063))
#endif
		{
			RootGrid?.GettingFocus -= RootGrid_GettingFocus;
		}
		RootGrid?.GotFocus -= RootGrid_FocusChanged;
		RootGrid?.LostFocus -= RootGrid_FocusChanged;
		RootGrid?.PointerEntered -= RootGrid_PointerEntered;
		RootGrid?.KeyDown -= RootGrid_KeyDown;
		RootGrid?.PointerExited -= RootGrid_PointerExited;
	}
}
